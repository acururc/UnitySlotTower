# Resume state

## 現在の作業

更新: 2026-12-26 Asia/Tokyo / 状態: **spec 029（[`specs/029-entry-exit-screens/spec.md`](../../specs/029-entry-exit-screens/spec.md)、2026-12-22 承認、タイトル・ステージ開始・リザルトの作り直し）は完了（画像 `Artifacts/design/029-screens/final/` を 2026-12-22 にユーザーが承認）。** spec 028 は完了。目的は「ゲーム全体の質を上げる」（2026-12-22 ユーザー）。**spec 030（[`specs/030-help-look/spec.md`](../../specs/030-help-look/spec.md)、2026-12-23 承認、ヘルプ画面の見た目）は完了（画像 `Artifacts/design/030-help/final/` を 2026-12-23 にユーザーが承認、[`tasks.md`](../../specs/030-help-look/tasks.md)）。spec 031（[`specs/031-early-stages/spec.md`](../../specs/031-early-stages/spec.md)、2026-12-23 承認、序盤3ステージの流れとお金の演出）は実装と検証まで完了し、ステージ3はユーザーが確認済み。ステージ2とお金の縁の伸び方は 2026-12-23 にユーザーが OK。同日の2回目の指摘（2026-12-24 にユーザーが OK。真ん中の道の敵は毒で倒す・ステージ3の最初の敵を早く・お金は賭け枚数によらず1段・縁の台をなくす）も直した（FR-001・FR-013〜FR-015、画像 `Artifacts/design/031-early-stages/final/s1-v3-sequence.png`・`gold-v7.png`）。spec 032（[`specs/032-gui-redesign/spec.md`](../../specs/032-gui-redesign/spec.md)、2026-12-24 承認、GUI とアイコンの全面作り直し）は完了（画像 `Artifacts/design/032-gui-redesign/final/` を 2026-12-24 にユーザーが承認。検証は [`tasks.md`](../../specs/032-gui-redesign/tasks.md)）。お金の結晶（`gold-v7.png`）は 2026-12-24 にユーザーが OK。** ヘルプを直すときは `Editor/Setup/HelpRebuildSetup.cs` を変えて Game シーンで Setup `Build Help Pages (spec 016)` を実行し、保存する。絵の元は `Artifacts/design/030-help/assets.js`（git 管理外）。開始の演出の進路は 2026-12-24 に白い丸をやめ、帯の後に床の矢印の短い列（`SweepTail` 4マス）が走る形にした（`BattleFieldView.SweepPaths`、spec 029 FR-003。画像 `Artifacts/design/029-screens/route-intro/sheet-v2.png` を 2026-12-24 にユーザーが承認。戦闘中の群れの合図は道全体を見せるまま。短い列にそろえるかは未決）。
- **次: spec 038（[`specs/038-play-log/spec.md`](../../specs/038-play-log/spec.md)、プレイの記録、2026-12-26 承認）は実装済み。ユーザーがいまの編成で1周遊ぶのを待っている（[`tasks.md`](../../specs/038-play-log/tasks.md) T003）。遊び終えたら `scripts/playlog/Get-PlayLogSummary.ps1` で表を出し、それを「変更前」として spec 039（[`specs/039-slot-chances/spec.md`](../../specs/039-slot-chances/spec.md)、ステージ3と硬い敵・飛行の群れ、同日承認）の plan・tasks・実装へ進む。その後もう1周して比べる。** AI が Play を動かすときは `PlayRecorder.Disabled = true` にして、ユーザーの記録（20周分だけ残る）に混ぜない。
- **spec 037（[`specs/037-unit-roles/spec.md`](../../specs/037-unit-roles/spec.md)、職ごとに違う強化、2026-12-25 承認）は実装と検証まで完了し、画像は 2026-12-25 にユーザーがOK。ユーザーの通しプレイも 2026-12-26 に完了（[`tasks.md`](../../specs/037-unit-roles/tasks.md)）。ヘルプの最終ボスの行も、枠3つをタンクと3段の剣士が止める図に変えた（`HelpRebuildSetup.FinalBossDemo`、`HelpTests` 5/5、画像 `Artifacts/design/037-unit-roles/help-boss/` も 2026-12-25 にユーザーがOK）。買う前の板は `UnitUpgradePreview`、組み立ては `GuiBattleSetup.BuildPreview`。弓の HP は減らしたまま（ユーザー決定）。** もとは [`docs/GAME_ANALYSIS.md`](../GAME_ANALYSIS.md)（2026-12-25）の所見2。同じ日に、ステージ2の開始所持金の下限 ¥300（`stages.csv`）と3択の幅 ±2（`run_rewards.csv`）を入れた。自動プレイは `.agents/skills/game-analysis/scripts/playsim/Run-PlaySim.ps1`。
- **spec 036（[`specs/036-credits/spec.md`](../../specs/036-credits/spec.md)、2026-12-25 承認、タイトルの「i」で開くクレジット画面）は完了（画像 `Artifacts/design/036-credits/final/` とビルドの `Licenses/` の4ファイルを 2026-12-25 にユーザーがOK、[`tasks.md`](../../specs/036-credits/tasks.md)）。** Setup は `Title Screen (spec 029)` のあとに `Credits Screen (spec 036)`。`Builds/` は 2026-12-25 にユーザーが AI の読み取りを許可（設定の拒否ルールも削除済み）。
- **spec 034（[`specs/034-boss-entrance/spec.md`](../../specs/034-boss-entrance/spec.md)、2026-12-25 承認、ボスの登場演出と護衛）は完了（2026-12-25 ユーザーがOK）。** 画像は `Artifacts/design/034-boss-entrance/final/`（git 管理外）。ボスのウェーブの難しさは `waves.csv` のステージ4・8、ウェーブ5で調整する。
- **spec 033（[`specs/033-new-sounds/spec.md`](../../specs/033-new-sounds/spec.md)、効果音29種）は完了（2026-12-25 ユーザーがOK、古い効果音44個は削除済み）。** 音だけ変えるときは `process_gen_sounds.py` → Setup `Sound Catalog Only (spec 033)`（シーンを作り直さないので spec 029 の再実行は不要）。
- **完了: spec 035（[`specs/035-new-bgm/spec.md`](../../specs/035-new-bgm/spec.md)、2026-12-25）は5曲ずつの5セット（A・B カジノジャズ、C 荒廃、D 機械、E チップチューン）を組み込み済み。タイトルが出るたびに `GameAudio.PlayTitleBgm` がセットを抽選する。使わない旧2曲は 2026-12-25 にユーザーの OK で削除済み。** 合わない曲の指摘があれば、その曲だけ `scripts/audio/gen_bgm.json` から作り直す。
- spec 029 の Setup は `Game Entry and Exit Screens (spec 029)` → `Title Screen (spec 029)` の順。筐体（T614）・音（spec 014）・`Battle HUD Layout (spec 021)` を再実行したら、そのあとで両方を再実行する（Title は Game の筐体の写し）。部品は plan.md。
- spec 032 の部品は `Editor/Setup/GuiKit.cs`（共通）と `GuiBattleSetup.cs`（戦闘）。Setup の順: `Metal Numbers` → `GUI Redesign Battle` → `Pause Screen (spec 026)` → `Quit Confirmation Look` → `Reward Choice Screen` → `Game Entry and Exit Screens` → `Build Help Pages` → Title シーンを開いて `Title Screen (spec 029)`。アイコンは game-icons.net（CC BY 3.0、作者名は `Art/Ui/Hud/GameIcons-CREDITS.txt`。配布時に表示が必要）。表示はクレジット画面（spec 036）。
- 抽選表の合計の決まりは 21（`SlotPatterns.PatternCount`、spec 001 D-60 の20から）。3択の札は `run_rewards.csv` の雛形1行 `shift` から `RunState.DrawRewards` が作る（id `shift:<上げ>><下げ>`、幅は ±2）。下げ側の下限は `RunState.SymbolWeight`（RunController が `SlotCabinet.DrawWeight` をつなぐ）。
- キーボードのテストは `editorInputBehaviorInPlayMode = AllDeviceInputAlwaysGoesToGameView` と `backgroundBehavior = IgnoreFocus` を SetUp で設定する（ないと Editor のフォーカスしだいで落ちる。2026-12-14 に `PauseScreenTests`・`RewardChoiceTests` に足した）。
- Editor で開いているシーンのファイルを git などで書き換えると、Editor に「Reload」の確認が出てテストが止まる。書き換える前に別のシーンを開く。
- 一時停止中の画面: `Runtime/Flow/PauseScreen.cs`（暗幕・板・再開ボタン・キーボードの選択）。帯のヘルプ・ホームのボタンと `Sound Volume` は板の子へ移した（出し分けは元の `HelpScreen`・`QuitToTitle`・`SoundVolumePanel` のまま）。`Pause Screen` は `Portrait Root` の最後の子。暗幕は見た目だけで、クリックを止める `Blocker` は帯の下まで（帯の一時停止ボタンは押せる）。
- Setup `Pause Screen (spec 026)` は、`Sound (spec 014)`・`Pause Menu (T423)`・ヘルプの Setup・`Battle HUD Layout (spec 021)` を再実行したら、そのあとで再実行する。移したボタンの `TextModeLayout` の位置も板の中へ書き換える。
- 表示: 上端の帯の `Stage Plate`、所持金のつまみの子 `Deploy Plate`（spec 025）。
- 見た目: `Runtime/Ui/NeonFrame.cs`（光る線の枠）。プロジェクトはリニア色空間なので半透明は見本より薄い色が強く・暗幕が薄く出る。見本どおりにするには `NeonFrame.LightAlpha`・`DarkAlpha` で補正する。
- 最後の検証: 2026-12-24（spec 032）EditMode 全件 729/729、PlayMode は対象クラスだけ（詳しくは spec 032 の tasks.md。`TextModeTests` の2件は文字あり版の重なりで失敗のまま）、ハーネス 8/8。PlayMode 全件は 2026-12-25（spec 037）に 116/119（`TextModeTests` の2件と、その後直した `ScreenTextTests` 1件）。Unity 自動操作は停止済み。
- 文字あり版の開発はユーザーが「開発して」と言うまで止める（2026-12-13）。文字ありの重なりは気にしない。
- 音を変えるときは Setup `Sound (spec 014)`。この Setup は Title シーンの音量も作り直すので、そのあと spec 029 の2つを再実行する。
- ブランチ: main に直接コミットして origin へ push。CSV は CRLF（run_rewards・slot_reels は LF のまま）。
- 紹介映像（PV、2026-12-22、git 管理外）: 完成品は `Artifacts/design/trailer/SlotTower_PV_1080p60.mp4`（1080p60、約50秒）。作り直しは `shots/*.txt`（撮影の台本）→ `tools/shoot.ps1`（`Editor/Automation/TrailerCapture.cs` で撮る。本番は `-Width 2400 -Out final`）→ `edit/timeline.js`（構成）→ `edit/text.js`・`edit/mix.js final`・`TAKE=final node edit/render.js final 1920 <出力>`。PV の作業は停止中（ユーザーが最後に頼むまで触らない。素材 raw・final は 2026-12-22 に削除済みなので、作り直しは撮影から）。

### 作業の注意
- 撮影のこつ: 3択を案内の途中で開くと、暗幕と `Slot Area/Lever Hint` の矢印が重なって写る（消してから撮る）。ステージ1は暗幕（`Shade *` の Graphic）を無効にする。別ステージは `RunController.State.AdvanceStage()`（StageIndex は1始まり）と private `BeginStage` を反射で呼び、`BattleController.SkipShowcase = true`。置く光は `State.Money.Add(500)` の後 `UnitPlacementInput.SelectSlot(2=弓/1=剣士)`。code execute は `-f ファイル` で渡す（引数の引用符が崩れるため）。
- テストの手順（ラッパーはリポジトリ直下から）: refresh → 約25秒 → code execute で `scriptCompilationFailed` と `isCompiling` を確認 → 対象クラスだけ `raw run_tests`（`groupNames`）を1回 → 同じ job_id を前景のループで poll（[`UNITY_AUTOMATION.md`](UNITY_AUTOMATION.md) の Tests 節、どのクラスかは `unity-verify`）。PlayMode 全件は約5分なので共通部分を変えたときだけ。`poll-test --wait` はすぐ返ることがあるので、ループに Start-Sleep を入れる。スクリプトは毎回 `$env:TEMP` などに作り直す。
- 入力のテストは SetUp で実機のマウス・キーボードを止める。SetUp が失敗すると TearDown が走らず Editor の Game ビューを触れなくなる（2026-11-27 に発生）。`PlayModeTestSetup` の OneTimeTearDown で戻すようにした。それでも触れなければ code execute で `InputSystem.devices` を見て `EnableDevice`・`Test Keyboard*` を `RemoveDevice`。
- PlayMode の実行中に Play を止めて打ち切ると、ジョブが `tests_running` のまま残り、Editor の再起動まで新しいテストを流せない。止めずに最後まで待つ。
- `editor refresh` はラッパーが「invalid JSON」で失敗扱いにするが、refresh 自体は効いている（CLI が JSON の前に文字を出すため）。ラッパーが失敗すると出力が捨てられる。原因を見るときは `.tools/unity-mcp/Scripts/python.exe -B scripts/unity/unity_mcp_runner.py ...` を直接呼ぶ。
- 実データを読むテスト（`TablePaths`）は数値の調整で落ちる。CSV を変えたら `Get("melee")` などの期待値を grep で探して一緒に直す。
- Bash で C# の `\n` を含む置換をするとバックスラッシュが崩れる。そういう置換は Edit ツールで行う。`node -e "..."` の中のバッククォートはシェルに展開されるので、node のコードは quoted heredoc でファイルに書いてから実行する。Git Bash の `sed -i` は CRLF を LF にするので `sed -i -b` を使う。
- Unity 操作中に PC が落ちた前例がある。操作は1回の呼び出しに詰め込まず分ける。
- Codex に任せるのは小さく閉じた作業だけ（T604・T605 の委任は失敗）。HANDOFF・tasks を触らせず、テストは数と中身を確かめる。
- Editor がユーザーの Play 中のまま残っていることがある（Setup の code execute が「during play mode」で失敗する）。止める前にユーザーに確かめる。
- シーンは Editor の Setup メニューで作り直す。Play を止めるとシーンが dirty になるので、Setup の前に保存済みシーンを開き直す。
- 撮影: `Tools/UnitySlotTower/Automation/Capture Screens (T359)` → `Artifacts/Automation/Editor/t359/<日時>/`。Game ビューは 1440×1920。

## 再開のしかた

この節の「現在の作業」だけを読み、記載されたspec・ソース・`git status`・テスト結果と照合する。段階移行・中断・AI切り替え時は `handoff` スキルで上の節を置き換える（追記しない）。
