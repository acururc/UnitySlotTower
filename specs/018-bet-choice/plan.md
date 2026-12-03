# 018 計画

要求は [`spec.md`](spec.md) の FR-001〜FR-008。

## 方針

- 効果に渡す値を「賭け枚数（int 1〜3）」から「揃った数の倍率（double、1 / 1.2 / 1.5）」に置き換える。賭け枚数はラインの数（`SlotMachine`）にだけ使う。
- 倍率は `SlotRules.MultiHitRate(hits)`: 1本＝1、2本＝`multi_hit_rate_2`、3本＝`multi_hit_rate_3`。
- 倍率の掛け先（FR-003）:
  - 赤7: `RedHpRate(rate) = red_hp_rate × rate`
  - 青7: `StopSteps = round(停止の基本ステップ × rate)`
  - 緑7: 回復 `最大HP × green_heal_rate × rate`
  - 黄7: `PoisonHpRate = yellow_hp_rate × rate`
  - バー: 倍率は `1 + bar_attack_step` で固定、`AttackSteps = round(基本ステップ × rate)`（`StopSteps` と同じく直近の長さ、帯の円ゲージの分母）
  - コイン: `Coins`（倍率に入った段数）を double にし、揃うたびに rate を足す。`MoneyRate = min(1 + coin_step × Coins, coin_cap)`

## 値（FR-004、`slot_rules.csv`）

| キー | 今 | 新 | 三重（×1.5） | 今の3枚 |
|---|---|---|---|---|
| red_hp_rate | 0.2 | 0.4 | 0.6 | 0.6 |
| blue_stop_seconds | 3 | 6 | 9 | 9 |
| green_heal_rate | 0.5 | 0.6 | 0.9 | 1.5（上限1） |
| yellow_hp_rate | 0.04 | 0.08 | 0.12 | 0.12 |
| bar_attack_step / bar_seconds | 1 / 10 | 1 / 15 | ×2・22.5秒 | ×4・10秒 |
| coin_step | 0.1 | 0.15 | +0.225 | +0.3 |
| multi_hit_rate_2 / _3 | — | 1.2 / 1.5 | | |

- 赤・青・黄は基本値を2倍にしたので、三重は今の3枚賭けとちょうど同じ。ステージ1の見せ場（赤7・青7・黄7の決め打ち三重）は今と同じ強さになり、群れは変えずに済む（FR-005）。
- 緑7は2倍だと一重で全回復になり倍率が効かないので 0.6。
- バーは攻撃力が ×2 固定になる分を時間で補う（15秒）。
- コインは分析の所見2（後半にお金が余る）を悪くしないよう 1.5 倍に留める。上限 ×1.5 には一重4回・三重3回で届く。

## 影響するファイル

- Core: `Slot/SlotRules.cs`（2キー追加と `MultiHitRate`）、`Battle/SlotEffects.cs`、`Battle/Battlefield.cs`（`ApplySlot(symbol, double rate)`、赤・緑の待ちのリストを double に）、`Battle/BattleNodeRun.cs`。データの検証で slot_rules のキーを見ているなら `Data/GameDataValidator.cs`。
- Runtime: `Slot/SlotCabinet.cs`（`LastAlignedPower` → `LastAlignedRate`、その回の揃った数から）、`Battle/BattleController.cs`、`Battle/OperationBarStatus.cs`（分母は `AttackSteps` のまま、型だけ確認）。新規 `Battle/MultiHitLabel.cs`（FR-006）。
- Editor: 倍率の数字を Game シーンに置く Setup `Multi Hit Label (018)`。
- Data: `slot_rules.csv`、`ui_texts.csv` の `help2_bet_spin`（文字あり版の文。新しい字が入るので `Create Text Mode Font (T352)` を再実行）。
- Tests: `SlotPowerTests`（倍率の表に書き直し）、`SlotEffectsTests`・`AlignTurnDelayTests`・`BattleNodeRunTests`・`BoostedAttackTests`・`SmallStatsBattleTests`（int の枚数を渡している所と、値の変わった期待値）、PlayMode `ResultFlowTests` ほか実データの値を見るもの（`TablePaths` の期待値を grep）。
- `.agents/skills/game-analysis/scripts/econ_check.py`（FR-008）。

## 倍率の数字（FR-006）

- `MultiHitLabel`: `SlotCabinet.Settled(count)` で count ≥ 2 なら `NumericOnly SDF` で「×1.2」「×1.5」を出す。揃いのターンが終わる（`BattleController.IsAlignTurn` が false に戻る）まで出し、終わったら消す。出だしに少し拡大して戻る動き（仮）。
- 置き場所は盤面の中央の上寄り（仮）。文字なし版でも出す（数字なので `TextAudit` の対象外にはしない）。

## リスク

- `Coins` が double になると、`IsActive(Coin)` の上限判定と表示で誤差が出る。今の `CapEpsilon` と `Tidy` で揃える。
- 揃いの通知は1本ずつ出るので、倍率は「その回の揃った数」を最初の通知の前に確定させる（`Settled` の時点の `Hits.Count`）。
- 実データの値を見るテストが落ちる（HANDOFF の注意）。CSV を変えたら期待値を grep して直す。

## 検証

`tasks.md` の各タスクに書く。最後に EditMode・PlayMode 全件、ハーネス、ユーザーの Editor 確認（見せ場・倍率の数字・早見表）。
