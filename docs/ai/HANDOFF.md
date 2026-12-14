# Resume state

## 現在の作業

更新: 2026-12-14 Asia/Tokyo / 状態: **spec 027（[`specs/027-reward-bar-coin/spec.md`](../../specs/027-reward-bar-coin/spec.md)、2026-12-14 承認、3択の候補にバー・コインを追加）は T001・T002 完了、T003 は画像 `Artifacts/Automation/Editor/reward-027.png` のユーザー確認待ち。** 分析は `docs/GAME_ANALYSIS.md`（2026-12-14）。所見1（コインの倍率）と所見3（効き先のない当たり）はユーザーの判断で扱わない。spec 026・025 は完了。spec 019 の T014（通しプレイ2周）と通しプレイの手応えは未確認。
- `RewardChoiceTests.Keyboard_Selects_And_Confirms_A_Card` は 2026-12-14 に3回続けて失敗し、その後3回成功した（CSV を元に戻しても失敗したので spec 027 の変更が原因ではない。原因は未調査）。また落ちたら `diagnosing-bugs` で調べる。
- 一時停止中の画面: `Runtime/Flow/PauseScreen.cs`（暗幕・板・再開ボタン・キーボードの選択）。帯のヘルプ・ホームのボタンと `Sound Volume` は板の子へ移した（出し分けは元の `HelpScreen`・`QuitToTitle`・`SoundVolumePanel` のまま）。`Pause Screen` は `Portrait Root` の最後の子。暗幕は見た目だけで、クリックを止める `Blocker` は帯の下まで（帯の一時停止ボタンは押せる）。
- Setup `Pause Screen (spec 026)` は、`Sound (spec 014)`・`Pause Menu (T423)`・ヘルプの Setup・`Battle HUD Layout (spec 021)` を再実行したら、そのあとで再実行する。移したボタンの `TextModeLayout` の位置も板の中へ書き換える。
- 3択: `run_rewards.csv` は `weight,2,2` の5つの7とバー・コイン（spec 025・027）。表示: 上端の帯の `Stage Plate`、所持金のつまみの子 `Deploy Plate`。
- 見た目: `Runtime/Ui/NeonFrame.cs`（光る線の枠）。プロジェクトはリニア色空間なので半透明は見本より薄い色が強く・暗幕が薄く出る。見本どおりにするには `NeonFrame.LightAlpha`・`DarkAlpha` で補正する。
- 最後の検証: EditMode `RunRewardsTests` 13/13・`WavePatternTests` 8/8、PlayMode `RewardChoiceTests` 5/5（2回）、ハーネス 8/8（2026-12-14）。全件は 2026-12-13 の EditMode 711/711・PlayMode 成功99・スキップ1。Unity 自動操作は停止済み（8080 閉）。
- 文字あり版の開発はユーザーが「開発して」と言うまで止める（2026-12-13）。文字ありの重なりは気にしない。
- 音を変えるときは Setup `Sound (spec 014)`。この Setup は Title シーンも作り直して fileID だけの差分が出るので、Title は git で戻す。
- ブランチ: main に直接コミットして origin へ push。CSV は CRLF（run_rewards・slot_reels は LF のまま）。

### 作業の注意
- 撮影のこつ: ステージ1は暗幕（`Shade *` の Graphic）を無効にする。別ステージは `RunController.State.AdvanceStage()`（StageIndex は1始まり）と private `BeginStage` を反射で呼び、`BattleController.SkipShowcase = true`。置く光は `State.Money.Add(500)` の後 `UnitPlacementInput.SelectSlot(2=弓/1=剣士)`。code execute は `-f ファイル` で渡す（引数の引用符が崩れるため）。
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
