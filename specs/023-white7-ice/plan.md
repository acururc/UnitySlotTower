# 023 計画

要求は [`spec.md`](spec.md) の FR を参照する。

## 方針
- `SlotSymbol` に `White7` を**末尾（Coin の後、値 6）**に足す。既存の値（シーンの子の番号・シリアライズ済みの値）を変えないため。`SlotSymbols.Ids` も末尾に `white7`。表示の並び（早見表など）は必要なら別に持つ。
- 停止の効果は中身を変えず、図柄の割り当てだけ `Blue7` → `White7` に移す（FR-003）。名前も合わせる: `slot_rules.csv` の `blue_stop_seconds`/`blue_delay_seconds` → `white_stop_seconds`/`white_delay_seconds`、`SlotRules.BlueStop*` → `WhiteStop*`、`SlotEffects.BlueDelaySteps` → `WhiteDelaySteps`、イベント `BlueFroze` → `WhiteFroze`、`Blue7FreezeEffect` → `White7FreezeEffect`（.cs と .meta を git mv、GUID はそのまま）、`SoundId.Blue7` の音は `White7` へ（`SoundId` は末尾に足し、青7には仮の音）。
- 青7の攻撃速度（FR-004）は、バーの攻撃力と同じ形の時間の効果を `SlotEffects` に足す: `SpeedSteps`/`SpeedStepsLeft`/`SpeedDelayStepsLeft`/`QueueSpeed`/`StepSpeedDelay`/`IsSpeedUp`/`SpeedRate`（= 1 + `blue_speed_step` × 図柄の倍率、発動中でなければ 1）。`slot_rules.csv` に `blue_speed_step,0.5`・`blue_speed_seconds,15`・`blue_delay_seconds,1`。`Battlefield.Act` の攻撃後の待ちを `AttackInterval × StepsPerSecond / SpeedRate` にする。イベント `BlueSped`。
- 報酬（FR-005）: `run_rewards.csv` に `white_up,symbol,white7,0.25,2` を足す。`blue_up` は行をそのまま使う（倍率は青7の攻撃速度に掛かる）。
- リール（FR-001・FR-002）: `SlotReels.ReelLength` 7、`slot_reels.csv` の各リールに `white7` を1コマ足し、並びの決まりを満たす並びにする。`slot_patterns.csv` は 7 種とバー 3・コイン 2。
- 表示（FR-006〜FR-008）: `SlotSkillTray.Speed = 4`・`Count = 5`、`OperationBarStatus` に `speedEffectGroup`/`speedEffectRing`。シーンの変更は新しい Setup メニュー `Apply White7 And Icons (spec 023)` にまとめる（何度実行しても同じ）: 各リールのマスに白7の子を足す、欄の停止の部品を複製して稲妻の人の速度の部品を作る、停止の部品の絵を白7に、ライフの印をハート、攻撃力の印を拳に。白7のリール・台・揃いの色は白〜水色。青7の揃いの演出は仮（バーの演出を青で流用するなど、軽いもの）。
- 早見表（FR-009）: `ui_texts.csv` の `help2_blue7` を変え `help2_white7` を足す。`HelpRebuildSetup` の図柄の札と回る図を 7 種にして再実行。

## 影響するファイル
- Core: `Slot/SlotSymbol.cs`、`SlotReels.cs`、`SlotRules.cs`、`Battle/SlotEffects.cs`、`Battlefield.cs`、`Audio/SoundId.cs`、`Data/GameDataValidator.cs`。
- Data: `slot_reels.csv`、`slot_patterns.csv`、`slot_rules.csv`、`run_rewards.csv`、`ui_texts.csv`。
- Runtime: `BattleController`、`Blue7FreezeEffect`→`White7FreezeEffect`、`ReelSweepEffect`、`SlotAlignEffect`、`SlotBoardEffect`、`SlotCabinetLights`、`OperationBarStatus`、`SlotSkillTray`、`BattleSound`、`HelpScreen`。
- Editor: `SlotSymbolArt`、新しい Setup、`HelpRebuildSetup`、`SoundSetup`、`Blue7FreezeEffectSetup`（名前）。
- Tests: EditMode・PlayMode の青7の停止を白7へ、速度のテストを足す。
- Scene: `Game.unity`（Setup 経由のみ）。

## リスク
- 列挙の値の並びを前提にしたコード（`<= Coin` のループ、色の配列の添字）。grep で全部確かめる。
- シリアライズ済みの配列（`HelpScreen.secondsTexts`、`SlotSkillTray.items`）の長さ。Setup で直す。
- 7 コマで並びの決まり（どの図柄を中段に揃えても上下が揃わない）を満たす並びが要る。テストで確かめる。

## 検証
- EditMode（テーブル検証・効果・報酬・リール）、PlayMode 全件、ハーネス、Editor の画像（リール・アイコン・欄・早見表・白7と青7の揃い）。
