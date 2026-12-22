# plan 029

- シーンは Setup で組む: `Editor/Setup/EntryExitScreensSetup.cs` の `Game Entry and Exit Screens (spec 029)` → `Title Screen (spec 029)` の順（Title は Game の筐体・リール窓を写す）。筐体（T614）・音（spec 014）の Setup を再実行したら、そのあとで両方を再実行する。
- 部品: `Runtime/Flow/StageTrack.cs`（8つの丸）、`Runtime/Flow/TitleReels.cs`（タイトルのリール。抽選・コイン・乱数なし）、`Runtime/Ui/UiMotion.cs`（弾み・回転・脈）、`Runtime/Ui/UiConfetti.cs`（紙吹雪。乱数なし）、`SlotCabinetLights.SetMood`（筐体の光の色）。
- 開始の演出は `BattleIntroView`（長さは `intro_seconds` のまま）。リザルトは `ResultScreen`。クリアの段階演出中もボタンは初めから押せる。
- 絵は `Art/Ui/Screens/`。元は `Artifacts/design/029-screens/`（git 管理外）の `assets.js`・`art2.js`・`boss.js`、街は戦闘カメラの画像をぼかしたもの。
