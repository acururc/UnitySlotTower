# Resume state

## 現在の作業

更新: 2026-11-29 Asia/Tokyo / 状態: **spec 017 揃いの見せ場（[`spec.md`](../../specs/017-align-showcase/spec.md)・[`plan.md`](../../specs/017-align-showcase/plan.md)・[`tasks.md`](../../specs/017-align-showcase/tasks.md)）は T001〜T006 完了。残りは T007（ユーザーが Editor で Play して6種の演出と賭け数の違いを確認し、秒数・強さを調整）。1回目の指摘（弱い・タイプ感なし・右端から上へ視線誘導）を受けて `ReelSweepEffect` を作り直し済み（tasks.md の T007 参照）、2回目の確認待ち。テンポ（0.5/1.0/0.6 秒）はユーザーが良いと言っている。
- 2026-11-29 の小さな指示（完了・見た目は未確認）: 全出目の発動の揺れを同じ強さに揃え、さらに 0.5 秒・幅 0.45 へ強化、リール窓の揺れも 12px・0.25 秒に（緑7にも揺れを追加、spec 005 FR-003 に注記）。雑魚のスロット用コインの落ちる率 0.15→0.2（enemies.csv）。毒の印をモデルに重ねず、足元の平らな輪＋頭上の印に分けた（`Yellow7PoisonEffect`、印は実行時に複製）。検証: EditMode 638/638、PlayMode 82 成功・1 スキップ・0 失敗、ハーネス 8/8。承認は 2026-11-29 の FR-001〜009・AC-001〜007 の範囲。spec 012 はユーザー指示で保留。**
- spec 017 の中身: 揃うと戦闘を止める揃いのターン（`BattleController.IsAlignTurn`、レバー・BET はロック）。リールの段（`SlotCabinet.LineSwept`、1本 `reel_line_seconds` 0.5）→ 盤面の段（`Aligned`、`line_gap_seconds` 1.0）。ターン中は Core の効果の待ちだけ進める（`BattleNodeRun/Battlefield.AdvanceEffectDelays`）。効果が入りきって `align_turn_tail_seconds` 0.6 で再開。リールの上の演出は `Runtime/Battle/ReelSweepEffect.cs`（RawImage の粒、6種、賭け数で量・大きさ）で、Setup は `Build Reel Sweep Effect (017)`（Game シーンに適用済み）。`SlotAlignEffect` は光の玉だけ残した。台の光 `SlotCabinetLights` は賭け数で色・明るさ・揺れ・追いかけが段階的に上がり、揃いの波はリールの段で賭け数ぶん強くなる。
- 検証（2026-11-29）: EditMode 638/638、PlayMode 83件で成功82・スキップ1（撮影）・失敗0（新規 `AlignTurnTests` 4件、旧仕様前提の4テストを修正）、ハーネス 8/8。見た目は未確認。
- 配置キャンセル（2026-11-27 完了・ユーザー確認済み）: マスの右上の × で配置をやめる。`Runtime/Battle/PlacementCancelButton.cs`、Setup `Placement Cancel Button`。× の大きさ・位置（offset 90,90）は仮。
- spec 016 の中身: 早見表は5ページ（遊び方・回し方・図柄・味方・敵）。各行に動く図（`Runtime/Flow/HelpDemo.cs`、実時間で動くキー補間、舞台は RectMask2D で切り抜く）。数値は 青7・黄7・バーの秒数と味方のブロック・コスト・待ち秒数だけ。文字ありは右の列を上に縮めて下に文（6行のページは1行24字まで、ほかは2行）。作るのは Setup `Build Help Pages (spec 016)`（`Editor/Setup/HelpRebuildSetup.cs`、何度でも可、外枠は残す）。文言は ui_texts.csv の `help2_*`、変えたら `Create Text Mode Font (T352)` も。動く図の絵は仮（盤面の見た目に合わせた図形、味方は青・敵は赤の台）。
- 帯のボタン（`bar_pause`・`help_open`・`pause_home`）の字の下限は 30（2026-11-27 ユーザー承認、`Tests/PlayMode/Flow/TextReadability.cs`）。ほかは 36。
- Setup（何度でも可）: `Build Help Pages (spec 016)`・`Showcase Guide (spec 015)`・`HP Gauge Material (spec 015)`・`Build Text Mode Layout (T359)`（早見表には触れなくなった）・`Create Text Mode Font (T352)`（ui_texts.csv に字を足したら必要）。
- PlayMode テストは `PlayModeTestSetup`（SetUpFixture）が `BattleController.SkipShowcase = true` にして見せ場を飛ばす。見せ場を見るテスト（`SlotBetShowcaseTests` の Showcase、`ScreenCaptureTests`）だけ false。早送りでステージを終わらせるテストは `StageTestUtil.SkipShowcase` も使える。
- ユーザーが前に音量スライダーを動かしていれば PlayerPrefs の値が優先され、初期値 0.5 は効かない（伝え済み）。音はまだ誰も聞いていない。
- 次の候補: 001 の M5（T501〜T505）、本番の 3D 台モデルの差し替え（`Cabinet Model`）。
- 撮影メニュー（Capture Screens）は PlayMode テストとして走り、シーンが dirty だと保存ダイアログで止まる（「Don't Save」で続行）。撮影の前に保存済みシーンを開き直す。
- Setup をかけると Game.unity・Title.unity の差分が大きく見える（行の並べ替え）。`PortraitScreenLayout`（ExecuteAlways）がカメラの表示範囲を書き換えるのは無害。Setup を再実行すると Inspector の調整値は初期値に戻る。
- 素材の方針: AI が取るログイン不要の無料素材だけ（有料は使わない）。Kenney などの元素材は `Artifacts/audio-src/`（git 外）。
- ブランチ: main に直接コミットして origin へ push。main は core.autocrlf で CSV が CRLF になる。
- Unity 接続: 2026-11-29 spec 017 の検証後に停止を確認済み（8080 閉、Editor は開いたまま）。`code execute` のコードは位置引数（`--code` は無い）。`editor tests` に絞り込みの指定は無い。ユーザーが Play 中のことがあるので、Unity 操作の前に isPlaying を確認する。Editor が重いのは PC のメモリ不足（16GB）。
### 作業の注意
- テストの手順: refresh → 約25秒 → code execute で `scriptCompilationFailed` と `isCompiling` を確認 → `tests --async` を1回 → 同じ job_id を前景のループで poll（[`UNITY_AUTOMATION.md`](UNITY_AUTOMATION.md) の Tests 節）。PlayMode 全件は約5分。`poll-test --wait` はすぐ返ることがあるので、ループに Start-Sleep を入れる。スクリプトは毎回 `$env:TEMP` などに作り直す。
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
