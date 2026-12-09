# Resume state

## 現在の作業

更新: 2026-12-09 Asia/Tokyo / 状態: **spec 022（ステージ・背景を世界観に合わせる）は T001〜T012 すべて完了。次の作業は未定（ユーザーに聞く）。**
- 正本: [`specs/022-stage-worldview/spec.md`](../../specs/022-stage-worldview/spec.md)（承認済み）、`plan.md`、`tasks.md`（各タスクの結果と画像のパス）。全マップの画像 `Artifacts/Automation/Editor/s022/s022-all-summary.png`。
- 仕組み: `stages.csv` の `theme`（1〜3 city、4〜7 facility、8 core）→ `BattleFieldView.Show(map, theme)` が `looks`（`StageLook`）から選ぶ。マップの外: 暗い地面、すぐ周りに `outerNearPieces`、囲む道路、奥は通りで区切った街区に `outerFarPieces`、道路に `streetProps`。並びは `MapSeed` で変わり、`cityIrregular`（0〜1、中枢だけ 0.8）で奥の通りをずらし・途切れさせ、建物の向き・高さ・位置を揺らす。通れないマスは `blockedPieces` を `PiecePacker` で埋める。
- 見た目は Setup `Tools/UnitySlotTower/Setup/Stage Looks (S022)`（`Editor/Setup/StageLookSetup.cs` の `BuildCity`・`BuildFacility`・`BuildCore`）で作る。Play 中は失敗する（先に `editor stop`）。再実行で City・Facility のプレハブに fileID だけの差分が出るので、6桁以上の数字を伏せて sort して diff し、同じなら `git checkout` で戻す。マスの色は `StageLook.groundColor`/`highGroundColor` が掛かる。
- 舞台ごとのユーザーの好み: 中枢は「近未来感が強すぎ」→荒廃（錆の鈍い鋼、光はまばらで暗め、白い光なし、壊れた・倒れたサーバー）。奥の背景は規則的すぎない。台の上の端末・明るい格子の柱は人影や目立ちすぎになるので避けた。
- 素材: `Art/Stage/AmbientCG/`（4種）、`Art/Stage/Quaternius/ZombieKit/`・`SciFiKit/`（すべて `docs/ASSET_LICENSES.md` に記録）。未展開の入手済み素材 `C:\Users\PC_User\Documents\UnitySlotTowerDownloads\`（Downtown City MegaKit など）。方針「合わなかったら違う素材に変える」。
- 撮影のこつ: ステージ1は暗幕（`Shade *` の Graphic）を無効にする。別ステージは `RunController.State.AdvanceStage()`（StageIndex は1始まり）と private `BeginStage` を反射で呼び、`BattleController.SkipShowcase = true`。置く光は `State.Money.Add(500)` の後 `UnitPlacementInput.SelectSlot(2=弓/1=剣士)`。code execute は `-f ファイル` で渡す（引数の引用符が崩れるため）。
- 2026-12-09 の spec 外の小修正: 勝利の帯の簡易リザルトとタップで次へ（`BattleController.ContinueFromVictory`、表示 `BattleIntroView`、集計 `BattleNodeRun.Summary`）、敵が出尽くした後の撤退は返金なし（`UnitDeployment.RetreatRefund`）。
- 検証（最終）: EditMode 703/703、PlayMode 成功88・スキップ1・失敗0、ハーネス 8/8（2026-12-09）。Unity 自動操作は停止済み（Editor は開いたまま）。
- ブランチ: main に直接コミットして origin へ push。CSV は CRLF。

### 作業の注意
- テストの手順（ラッパーはリポジトリ直下から）: refresh → 約25秒 → code execute で `scriptCompilationFailed` と `isCompiling` を確認 → `tests --async` を1回 → 同じ job_id を前景のループで poll（[`UNITY_AUTOMATION.md`](UNITY_AUTOMATION.md) の Tests 節）。PlayMode 全件は約5分。`poll-test --wait` はすぐ返ることがあるので、ループに Start-Sleep を入れる。スクリプトは毎回 `$env:TEMP` などに作り直す。
- 入力のテストは SetUp で実機のマウス・キーボードを止める。SetUp が失敗すると TearDown が走らず Editor の Game ビューを触れなくなる（2026-11-27 に発生）。`PlayModeTestSetup` の OneTimeTearDown で戻すようにした。それでも触れなければ code execute で `InputSystem.devices` を見て `EnableDevice`・`Test Keyboard*` を `RemoveDevice`。
- PlayMode の実行中に Play を止めて打ち切ると、ジョブが `tests_running` のまま残り、Editor の再起動まで新しいテストを流せない。止めずに最後まで待つ。
- `editor refresh` はラッパーが「invalid JSON」で失敗扱いにするが、refresh 自体は効いている（CLI が JSON の前に文字を出すため）。ラッパーが失敗すると出力が捨てられる。原因を見るときは `.tools/unity-mcp/Scripts/python.exe -B scripts/unity/unity_mcp_runner.py ...` を直接呼ぶ。
- 実データを読むテスト（`TablePaths`）は数値の調整で落ちる。CSV を変えたら `Get("melee")` などの期待値を grep で探して一緒に直す。
- Bash で C# の `\n` を含む置換をするとバックスラッシュが崩れる。そういう置換は Edit ツールで行う。`node -e "..."` の中のバッククォートはシェルに展開されるので、node のコードは quoted heredoc でファイルに書いてから実行する。Git Bash の `sed -i` は CRLF を LF にするので `sed -i -b` を使う。
- Unity 操作中に PC が落ちた前例がある。操作は1回の呼び出しに詰め込まず分ける。
- Codex に任せるのは小さく閉じた作業だけ（T604・T605 の委任は失敗）。HANDOFF・tasks を触らせず、テストは数と中身を確かめる。
- シーンは Editor の Setup メニューで作り直す。Play を止めるとシーンが dirty になるので、Setup の前に保存済みシーンを開き直す。
- 撮影: `Tools/UnitySlotTower/Automation/Capture Screens (T359)` → `Artifacts/Automation/Editor/t359/<日時>/`。Game ビューは 1440×1920。

## 再開のしかた

この節の「現在の作業」だけを読み、記載されたspec・ソース・`git status`・テスト結果と照合する。段階移行・中断・AI切り替え時は `handoff` スキルで上の節を置き換える（追記しない）。
