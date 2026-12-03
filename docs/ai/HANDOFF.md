# Resume state

## 現在の作業

更新: 2026-12-03 Asia/Tokyo / 状態: **spec 018 賭け枚数の迷い（[`spec.md`](../../specs/018-bet-choice/spec.md)・[`plan.md`](../../specs/018-bet-choice/plan.md)・[`tasks.md`](../../specs/018-bet-choice/tasks.md)）は T001〜T005 完了、T006（ユーザーが Editor で確認）待ち。**
- 経緯: 2026-12-03 に `game-analysis` スキル（`.agents/skills/game-analysis/`、計算は `scripts/econ_check.py`、実行は `.tools/unity-mcp/Scripts/python.exe -B`）を足し、分析を [`docs/GAME_ANALYSIS.md`](../GAME_ANALYSIS.md) に書いた。上位3件のうちユーザーが1（賭けは3枚が常に最善）を選び、聞き取り D1〜D7 → 2026-12-03 承認（FR-001〜008・AC-001〜006）→ 実装。残りの2（強化とお金、spec 012 再開）・3（1周の変化）は未着手。
- spec 018 の中身: 効果は賭け枚数倍をやめ、同じ回に揃った数の倍率（1本×1・2本×1.2・3本×1.5、`slot_rules.csv` の `multi_hit_rate_2/3`）。基本値は約2倍（赤 0.4・青 6秒・緑 0.6・黄 0.08・バー ×2 を15秒・コイン +0.15）。三重は旧3枚賭けと同じ強さなので、ステージ1の見せ場の群れは変えていない。二重・三重の倍率の数字 `Runtime/Battle/MultiHitLabel.cs` は、ユーザーの「演出がダサい（雑・うるさい・溜めがない）」を受けて見本（`Artifacts/design/multihit.html`）の案 A2 に作り直し、さらにユーザー判断で数字をなくした（リールの段で縁が熱くなる→止め→明暗のフラッシュ・揺れ・台の光の波。盤面の段と玉は `multi_hit_pause_seconds` 0.4 秒遅れる。tasks の T004c・T004d。字体 Lilita One は削除）。Setup `Multi Hit Label (018)` は適用済み。早見表の回し方の文（`help2_bet_spin`）を直し、`Create Text Mode Font (T352)` を再実行済み。spec 011 D6 に置き換えの注記。
- 検証（2026-12-03）: EditMode 644/644、PlayMode 84件で成功83・スキップ1（撮影）・失敗0、Console エラー0、ハーネス 8/8、`econ_check.py` で AC-002（3枚/1枚 1.33、3枚1回は旧の 0.89 倍）。見た目と遊び心地は未確認。
- 札の強化ボタン（2026-12-03、spec なしの小さい変更、見本 `Artifacts/design/card-upgrade.html` の案 A）: 札のブロック数を外し、右の列を強化ボタンに（強化できる＝金色で矢印が揺れ光が横切る、お金不足＝灰色で値段が赤、最大＝星で値段なし）。`Runtime/Battle/UnitUpgradeIcon.cs`・`StarGraphic.cs`、Setup `Card Upgrade Button`（`BattleHudRestyleSetup`・`TextModeLayoutSetup` の後に実行。両方の版の配置を置く）。ユーザーの Editor 確認待ち。
- 次の操作: ユーザーに Editor で T006（ステージ1の見せ場、案 A2 から数字を除いた二重・三重の演出（間 0.4 秒・止め・揺れの強さが合うか）、早見表の回し方のページ）を確かめてもらい、結果を tasks.md に記録。その後は分析の所見2・3、または 001 の M5（T501〜T505）・本番の3D台モデル（`Cabinet Model`）からユーザーと決める。spec 012 はユーザー指示で保留のまま。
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
