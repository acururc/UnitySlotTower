# Resume state

## 現在の作業

更新: 2026-12-03 Asia/Tokyo / 状態: **spec 018 は完了（T006 ユーザー確認済み）。分析の所見2（強化とお金）は数字と費用だけ手当てして完了。次の作業はユーザーと決める。**
- 経緯: `game-analysis` スキルで分析を [`docs/GAME_ANALYSIS.md`](../GAME_ANALYSIS.md) に書き、上位3件のうち1（賭け）を spec 018、2（強化とお金）を下の手当てで対応。3（1周の変化）は未着手。
- 所見2の手当て（2026-12-03、spec なし、ユーザー承認の案）: `unit_upgrades.csv` を毎段で役目の数字が上がる形に（剣士・弓の攻撃 1,2,2,3,4、タンクの HP 30→90、防御の倍率は全段1）、費用を全職 600/1000/1500/2200 に（`econ_check.py` の累計所持金/使い道 1.28→0.94）。バッファーの倍率も強化する列 `buff_mult`（×1,1.1,1.2,1.35,1.5 → 倍率 2→3）を足した（`UnitUpgradeLevel.BuffRateOf`・`BattleUnit.BuffRate`・`GameDataValidator`）。001 plan 16.5 を書き換え。職ごとの特殊な強化はデザイナーのモデル・モーションに合わせるので、spec 012 はそれまで保留（spec 012 の状態に記録）。
- 未確認: 弓の段階2で攻撃が2倍になったので、001 plan 445 行の目安（強化2段の弓2体では群れ1つを倒しきれない）を満たすかは測っていない。通しプレイで序盤が簡単すぎないかを見る。
- 検証（2026-12-03）: EditMode 644/644、PlayMode 85件で成功84・スキップ1（撮影）・失敗0、Console エラー0、ハーネス 8/8。
- 次の操作: 分析の所見3（1周の変化、新しい仕組みなので spec から）、001 の M5（T501〜T505）、本番の3D台モデル（`Cabinet Model`）からユーザーと決める。
- 札の強化ボタン（spec なし、`Runtime/Battle/UnitUpgradeIcon.cs`・Setup `Card Upgrade Button`）はユーザー確認済み。二重・三重の演出は `Runtime/Battle/MultiHitLabel.cs`（数字なし、間は `multi_hit_pause_seconds` 0.4）。
- 配置キャンセル（2026-11-27）の × の大きさ・位置（offset 90,90）は仮。早見表（spec 016）の作り直しは Setup `Build Help Pages (spec 016)`、文言は ui_texts.csv の `help2_*`。帯のボタンの字の下限は 30、ほかは 36（`Tests/PlayMode/Flow/TextReadability.cs`）。
- PlayMode テストは `PlayModeTestSetup` が `BattleController.SkipShowcase = true` にする（見せ場を見るテストだけ false）。音はまだ誰も聞いていない。PlayerPrefs の音量が初期値より優先される。
- 撮影メニュー（Capture Screens）は PlayMode テストとして走り、シーンが dirty だと保存ダイアログで止まる。Setup を再実行すると Inspector の調整値は初期値に戻り、Game.unity の差分が大きく見える。
- 素材の方針: 個人・非商用。出典とライセンスは `docs/ASSET_LICENSES.md`。元素材は `Artifacts/audio-src/`（git 外）。
- ブランチ: main に直接コミットして origin へ push。CSV は CRLF。
- Unity 接続: 2026-12-03 の検証後に `Stop-UnityAutomation.ps1` で停止（Editor は開いたまま）。`code execute` のコードは位置引数。ラッパーはリポジトリの直下から呼ぶ（別のフォルダからだと見つからない）。メニューは `code execute 'return UnityEditor.EditorApplication.ExecuteMenuItem("<パス>");'`。Unity 操作の前に isPlaying を確認。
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
