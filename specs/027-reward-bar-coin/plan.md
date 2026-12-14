# 計画: 3択の候補にバーとコイン

## 方針
- FR-001: `run_rewards.csv`（LF）の末尾に `bar_up,weight,bar,2,2` と `coin_up,weight,coin,2,2` を足すだけ。重みの報酬（`RunRewardKind.Weight`・`RunRewards.WeightBonus`・`SlotMachine`）は図柄を問わず効き、`RunRewardTable` の検査も全図柄を受け付ける。末尾に足すので、先頭固定の乱数を使う PlayMode テストの並び（赤・青・緑）は変わらない。
- FR-002: `RewardChoiceScreen` の割合は重みから計算済み、`symbolSprites` は Setup が全図柄（7つ）を入れている。コードの変更は要らない見込み。

## 影響するファイル
- `Assets/UnitySlotTower/Data/Tables/run_rewards.csv`
- `Assets/UnitySlotTower/Tests/EditMode/Run/RunRewardsTests.cs`（実データの候補・重みの期待値）
- `Assets/UnitySlotTower/Tests/PlayMode/Flow/RewardChoiceTests.cs`（バー・コインの札のテストを追加）

## リスク
- 文字あり版の札の文言（`ui_texts.csv`）にバー・コインの行がないと空になる。FR-003 で範囲外。
- コインは倍率が上限のとき抽選から外れるが、札の割合はそれを考えない（FR-002 のとおり）。

## 検証
- EditMode `RunRewardsTests`、PlayMode `RewardChoiceTests`（対象クラスだけ）、ハーネス、3択の画面の Editor 画像。
