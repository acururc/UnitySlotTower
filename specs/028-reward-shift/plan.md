# plan 028

## 方針
- `run_rewards.csv` は1行 `shift,shift,,1,0`（種類 `shift` の雛形、量 = 上げ下げの幅）。具体的な札は3択を出すときに作る（id `shift:<上げ>><下げ>`、`RunReward.DownTarget`）。
- `RunRewards` は取った shift 札を id→札で覚え（やり直しの snapshot は id と回数のまま）、`WeightBonus` で上げ +量・下げ -量を足す。
- `RunState.DrawRewards`: 雛形を引いたら、上げる図柄を7から均等、下げる図柄を「上げ以外で、いまの重み − 量 ≥ 1」から均等に選ぶ。同じ3択に同じ組は並べない（引き直し、上限回数で打ち切り）。いまの重みは `RunState.SymbolWeight`（RunController が `SlotCabinet.DrawWeight` をつなぐ）。`CanTake` も下げ側の下限を見る。
- 抽選表の合計の決まり（spec 001 D-60 の「20パターン」、`SlotPatterns.PatternCount`）は D3 の結果として 21 にする。重みは個数から作るのでほかの挙動は変わらない。
- `SlotMachine.WeightOf`: 抽選表にある図柄は `max(1, 個数 + 足し分)`（負の足し分を通す）。
- 札の割合は、取った後の足し分の関数を作って `HitShare` を2回呼ぶ（上げ・下げ）。
- 画面: `RewardChoiceScreen.Card` の段の印を外し、下げ側の絵・いま・後を足す。`RewardChoiceSetup` を作り直して Setup を再実行。

## 影響
- Core: `RunRewardTable.cs`・`RunRewards.cs`・`RunState.cs`・`SlotMachine.cs`。Runtime: `RewardChoiceScreen.cs`・`RunController.cs`。Editor: `RewardChoiceSetup.cs`。Data: `run_rewards.csv`・`slot_patterns.csv`。Game シーン（Setup）。
- Tests: `RunRewardsTests`・`SlotMachineTests`・PlayMode `RewardChoiceTests`、コインの重み2を前提にした実データの期待値。

## リスク
- 実データの重み（合計 20）を前提にしたテスト。grep と全件で確かめる。
- Setup の再実行で Game シーンの別の物が動く。差分を見る。
