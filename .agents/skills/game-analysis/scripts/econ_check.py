"""UnitySlotTower の CSV から、遊びの判断に効く数字を出す（期待値の机上計算。実プレイの代わりではない）。

使い方: python .agents/skills/game-analysis/scripts/econ_check.py [Tables フォルダ]
出す数字:
  1. ステージごとの敵数・期待所持金・期待コイン（コイン倍率なし／上限）と累計
  2. 使い道の総額（全職の強化を最大まで・配置上限まで最も高い職を置く）との比
  3. 賭け枚数ごとのコイン1枚あたりの効果量の期待値（揃った数の倍率込み、spec 018）・何も揃わない確率
  4. 配置し直しの費用（配置はステージをまたがない E-16）を含めた使い道と、全部買える時期
  5. コインの入りと回せる回数（賭け枚数ごと）、回せる間隔の目安
  6. ステージごとの敵の総HP（stages.csv の HP 倍率込み）と、ステージの長さあたりの圧
仮定: 敵はすべて倒す。見せ場の群れ（stage_waves.csv の slot_showcase=1）はお金もコインも落とさないので数えない。
出現のパターン（spec 019）が複数あるステージは、1回に出るのは1つなのでパターンの平均で数える。
"""
import csv
import sys
from math import comb
from collections import defaultdict
from pathlib import Path

DEFAULT = Path(__file__).resolve().parents[4] / "Assets/UnitySlotTower/Data/Tables"


def rows(folder, name):
    with open(folder / name, encoding="utf-8-sig", newline="") as f:
        return list(csv.DictReader(f))


def kv(folder, name):
    out = {}
    for r in rows(folder, name):
        parts = r["value"].split()
        out[r["key"]] = float(parts[0]) if len(parts) == 1 else [float(v) for v in parts]
    return out


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    folder = Path(sys.argv[1]) if len(sys.argv) > 1 else DEFAULT
    enemies = {r["id"]: r for r in rows(folder, "enemies.csv")}
    cfg = kv(folder, "game_config.csv")
    rules = kv(folder, "slot_rules.csv")

    count = defaultdict(float)
    money = defaultdict(float)
    coins = defaultdict(float)
    hp = defaultdict(float)
    patterns = defaultdict(set)
    end = defaultdict(float)  # (stage, wave) ごとの最後の出現時刻（ウェーブ開始から）
    waves = rows(folder, "waves.csv")
    for w in waves:
        patterns[int(w["stage"])].add(w.get("pattern") or "1")
    hp_rate = {int(r["stage"]): float(r["enemy_hp_rate"]) for r in rows(folder, "stages.csv")}
    showcase = {(r["stage"], r["wave"]) for r in rows(folder, "stage_waves.csv") if r.get("slot_showcase") == "1"}
    for w in waves:
        if (w["stage"], w["wave"]) in showcase:
            continue
        e = enemies[w["enemy_id"]]
        s = int(w["stage"])
        n = int(w["count"]) / len(patterns[s])
        count[s] += n
        money[s] += n * float(e["money_rate"]) * (float(e["money_min"]) + float(e["money_max"])) / 2
        coins[s] += n * float(e["coin_rate"]) * (float(e["coin_min"]) + float(e["coin_max"])) / 2
        hp[s] += n * float(e["max_hp"]) * hp_rate[s]
        key = (s, int(w["wave"]))
        end[key] = max(end[key], float(w["time"]) + (int(w["count"]) - 1) * float(w["interval"]))
    length = defaultdict(float)  # 最後の敵が出るまでの秒数（全滅を待たない場合）
    start = defaultdict(float)
    for r in rows(folder, "stage_waves.csv"):
        s, wv = int(r["stage"]), int(r["wave"])
        start[s] += float(r["start_after"])
        length[s] = max(length[s], start[s] + end.get((s, wv), 0))

    cap = max(rules["coin_rates"])  # コイン図柄の倍率段階（spec 009/011）の最大
    print("1. ステージごとの期待収入（全滅させた場合）")
    print("stage  敵数  所持金(x1)  所持金(上限x%.1f)  コイン  累計所持金(x1)  累計コイン" % cap)
    total_m = cfg["initial_money"]
    total_c = cfg["initial_coins"]
    for s in sorted(count):
        total_m += money[s]
        total_c += coins[s]
        print(f"{s:>5}  {count[s]:>4.0f}  {money[s]:>10.0f}  {money[s]*cap:>16.0f}  {coins[s]:>6.1f}  {total_m:>14.0f}  {total_c:>10.1f}")

    units = rows(folder, "units.csv")
    upgrades = rows(folder, "unit_upgrades.csv")
    upgrade_total = sum(float(u["cost"]) for u in upgrades)
    board = cfg["deploy_limit"] * max(float(u["cost"]) for u in units)
    sinks = upgrade_total + board
    print("\n2. 使い道")
    print(f"全職の強化を最大まで: {upgrade_total:.0f} / 配置上限 {cfg['deploy_limit']:.0f} 体を最も高い職で: {board:.0f} / 合計 {sinks:.0f}")
    print(f"累計所持金(x1) / 合計 = {total_m / sinks:.2f}（1 を超えるほど後半はお金で迷わない）")

    avg_cost = sum(float(u["cost"]) for u in units) / len(units)
    per_stage = cfg["deploy_limit"] * avg_cost
    stages = sorted(count)
    recurring = upgrade_total + per_stage * len(stages)
    print("\n4. 配置し直しを含む使い道（毎ステージ配置上限まで平均費用 %.0f で置く: %.0f/ステージ）" % (avg_cost, per_stage))
    print(f"全強化 {upgrade_total:.0f} ＋ 配置 {per_stage * len(stages):.0f} ＝ {recurring:.0f}。累計所持金(x1) / これ = {total_m / recurring:.2f}")
    left = cfg["initial_money"]
    bought = 0.0
    print("stage  入り(x1)  配置後の残り  強化に回せる累計  全強化に対する割合")
    for s in stages:
        left += money[s] - per_stage
        print(f"{s:>5}  {money[s]:>8.0f}  {money[s] - per_stage:>12.0f}  {left:>16.0f}  {min(left / upgrade_total, 9.99):>16.0%}")

    print("\n5. コインの入りと回せる回数（コイン図柄・クリア報酬は含めない）")
    print("stage  長さ(秒)  コイン  1枚賭けの回数  3枚賭けの回数  3枚賭けの間隔(秒)")
    for s in stages:
        c = coins[s]
        print(f"{s:>5}  {length[s]:>8.0f}  {c:>6.1f}  {c:>13.1f}  {c / 3:>13.1f}  {length[s] / max(c / 3, 1e-9):>17.1f}")

    print("\n6. 敵の総HP（HP倍率込み）と圧")
    print("stage  HP倍率  総HP  総HP/秒（最後の出現まで）")
    for s in stages:
        print(f"{s:>5}  {hp_rate[s]:>6.1f}  {hp[s]:>5.0f}  {hp[s] / max(length[s], 1):>10.1f}")


    hit = rules["line_hit_rate"]
    mult = {0: 0.0, 1: 1.0, 2: rules["multi_hit_rate_2"], 3: rules["multi_hit_rate_3"]}
    print("\n3. 賭け枚数（=有効ライン数）。効果は同じ回に揃った数の倍率（1本×1・2本×%.2g・3本×%.2g）" % (mult[2], mult[3]))
    print("枚数  揃うライン期待数  効果量の期待値  コイン1枚あたり  何も揃わない確率  赤7の期待値(最大HP比)")
    per_coin = {}
    for n in (1, 2, 3):
        power = 0.0
        for k in range(n + 1):
            p = comb(n, k) * hit ** k * (1 - hit) ** (n - k)
            power += p * k * mult[k]
        per_coin[n] = power / n
        print(f"{n:>4}  {n * hit:>16.2f}  {power:>14.2f}  {power / n:>14.2f}  {(1 - hit) ** n:>16.1%}  {power * rules['red_hp_rate']:>20.2f}")
    print(f"3枚/1枚（コイン1枚あたり）= {per_coin[3] / per_coin[1]:.2f}")
    print("（効果量は一重1本を1とした量。同じ図柄は2ラインに揃わない・発動中の図柄は外れる決まりで、実際は少し下がる）")

    # 7. 3択の報酬（spec 025: weight 型。ステージ1〜7のクリアごとに1つ、候補は7だけ）
    weights = {r["outcome"]: int(r["count"]) for r in rows(folder, "slot_patterns.csv")}
    rewards = [r for r in rows(folder, "run_rewards.csv") if r["kind"] == "weight"]
    if rewards:
        step = int(float(rewards[0]["amount"]))
        top = int(float(rewards[0]["max"]))
        base_total = sum(weights.values())
        print("\n7. 3択の報酬（重み +%d/段、最大 %d 段）。ステージ s の開始時に s-1 個取った場合" % (step, top))
        print("（3枚賭けで全部回した場合。発動中の除外・同じ回の重複除外は無視）")
        print("stage  全体の重み  コインの割合  バーの割合  7の割合(0段/2段)  3枚賭けで揃う回数/ステージ: 0段の7 / 2段の7 / コイン")
        for s in stages:
            k = min(s - 1, len(rewards) * top)
            total = base_total + step * k
            red0 = weights["red7"] / total
            red2 = (weights["red7"] + step * top) / total if k >= top else float("nan")
            lines = coins[s] / 3 * 3 * hit
            print(f"{s:>5}  {total:>10}  {weights['coin'] / total:>12.1%}  {weights['bar'] / total:>10.1%}  "
                  f"{red0:>7.1%} / {red2:>6.1%}  {lines * red0:>14.2f} / {lines * red2:>5.2f} / {lines * weights['coin'] / total:>5.2f}")


if __name__ == "__main__":
    main()
