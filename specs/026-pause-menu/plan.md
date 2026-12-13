# 計画: 一時停止中の画面（spec 026）

## 方針
- 新しい `Runtime/Flow/PauseScreen.cs` が暗幕と板を持ち、「一時停止中・ヘルプも確認も開いていない」ときだけ出す（FR-001・FR-004・FR-005）。再開ボタンは `BattleController.SetPaused(false)`（FR-003）。
- いまのヘルプの開くボタン（`HelpScreen.openButton`）・ホームボタン（`QuitToTitle.homeButton`）・音量（`Sound Volume`）は、出し分けの条件が板と同じなので、そのまま板の子へ移す。各スクリプトの振る舞いは変えない（FR-002・FR-006）。
- キーボード（FR-007）: 3択と同じく `SlotTower` マップの `Cursor` と `Confirm`。再開 → 下でヘルプ／ホームの段、左右で行き来。選んでいるボタンに黄色の枠。板が出るたびに再開を選ぶ。音量はマウスだけ（3択と同じくボタンだけを選ぶ）。
- 暗幕は画面全体に見た目だけかける（クリックを通す）。クリックを止める透明の板は上端の帯の下から下端までにして、帯の一時停止ボタンを押せるままにする（FR-003）。
- 重なり順: `Pause Screen` は `Portrait Root` の最後の子（案内の印も覆う）。一時停止は結果・3択の外でしか起きず、ヘルプと確認の間は板を隠すので、それらより上でよい。

## 影響するファイル
- 新規: `Runtime/Flow/PauseScreen.cs`、`Editor/Setup/PauseScreenSetup.cs`（Setup `Pause Screen (spec 026)`）、`Tests/PlayMode/Flow/PauseScreenTests.cs`。
- シーン: `Game.unity`（Setup で作る）。`Sound (spec 014)`・`Pause Menu (T423)`・`Help Screen` の Setup を再実行したら、そのあとで `Pause Screen (spec 026)` を再実行する。
- 文字あり版のラベル（`TextModeSetup.AddPauseLabels`）はボタンの子なので一緒に動く。位置は直さない（FR-008）。

## リスク
- 既存のテスト（`HelpTests`・`InputOnlyRunTests`・`PauseTests`）はボタンの表示を見ている。板の子でも一時停止中は出るので通る見込み。PlayMode 全件で確かめる。
- Enter が戦闘側にも届く: 一時停止中は `IsInputBlocked` で戦闘側は動かない。
