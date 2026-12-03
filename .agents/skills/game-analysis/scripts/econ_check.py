"""UnitySlotTower の CSV から、遊びの判断に効く数字を出す（期待値の机上計算。実プレイの代わりではない）。

使い方: python .agents/skills/game-analysis/scripts/econ_check.py [Tables フォルダ]
出す数字:
  1. ステージごとの敵数・期待所持金・期待コイン（コイン倍率なし／上限）と累計
  2. 使い道の総額（全職の強化を最大まで・配置上限まで最も高い職を置く）との比
  3. 賭け枚数ごとのコイン1枚あたりの効果量の期待値・何も揃わない確率
仮定: 敵はすべて倒す。見せ場の群れ（落とさない）は waves.csv に無いので数えない。
"""
import csv
import sys
from collections import defaultdict
from pathlib import Path

DEFAULT = Path(__file__).resolve().parents[4] / "Assets/UnitySlotTower/Data/Tables"


def rows(folder, name):
    with open(folder / name, encoding="utf-8-sig", newline="") as f:
        return list(csv.DictReader(f))


def kv(folder, name):
    return {r["key"]: float(r["value"]) for r in rows(folder, name)}


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    folder = Path(sys.argv[1]) if len(sys.argv) > 1 else DEFAULT
    enemies = {r["id"]: r for r in rows(folder, "enemies.csv")}
    cfg = kv(folder, "game_config.csv")
    rules = kv(folder, "slot_rules.csv")

    count = defaultdict(int)
    money = defaultdict(float)
    coins = defaultdict(float)
    for w in rows(folder, "waves.csv"):
        e = enemies[w["enemy_id"]]
        n = int(w["count"])
        s = int(w["stage"])
        count[s] += n
        money[s] += n * float(e["money_rate"]) * (float(e["money_min"]) + float(e["money_max"])) / 2
        coins[s] += n * float(e["coin_rate"]) * (float(e["coin_min"]) + float(e["coin_max"])) / 2

    cap = rules["coin_cap"]
    print("1. ステージごとの期待収入（全滅させた場合）")
    print("stage  敵数  所持金(x1)  所持金(上限x%.1f)  コイン  累計所持金(x1)  累計コイン" % cap)
    total_m = cfg["initial_money"]
    total_c = cfg["initial_coins"]
    for s in sorted(count):
        total_m += money[s]
        total_c += coins[s]
        print(f"{s:>5}  {count[s]:>4}  {money[s]:>10.0f}  {money[s]*cap:>16.0f}  {coins[s]:>6.1f}  {total_m:>14.0f}  {total_c:>10.1f}")

    units = rows(folder, "units.csv")
    upgrades = rows(folder, "unit_upgrades.csv")
    upgrade_total = sum(float(u["cost"]) for u in upgrades)
    board = cfg["deploy_limit"] * max(float(u["cost"]) for u in units)
    sinks = upgrade_total + board
    print("\n2. 使い道")
    print(f"全職の強化を最大まで: {upgrade_total:.0f} / 配置上限 {cfg['deploy_limit']:.0f} 体を最も高い職で: {board:.0f} / 合計 {sinks:.0f}")
    print(f"累計所持金(x1) / 合計 = {total_m / sinks:.2f}（1 を超えるほど後半はお金で迷わない）")

    hit = rules["line_hit_rate"]
    print("\n3. 賭け枚数（=有効ライン数、効果も枚数倍）")
    print("枚数  揃うライン期待数  効果量の期待値  コイン1枚あたり  何も揃わない確率")
    for n in (1, 2, 3):
        lines = n * hit
        power = lines * n
        print(f"{n:>4}  {lines:>16.2f}  {power:>14.2f}  {power / n:>14.2f}  {(1 - hit) ** n:>16.1%}")
    print("（同じ図柄は2ラインに揃わない・発動中の図柄は外れる決まりで、実際の期待値は少し下がる）")


if __name__ == "__main__":
    main()
