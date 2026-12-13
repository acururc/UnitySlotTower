# Resume state

## 現在の作業

更新: 2026-12-13 Asia/Tokyo / 状態: **ゲーム分析（[`docs/GAME_ANALYSIS.md`](../GAME_ANALYSIS.md)）の上位1〜3を対応済み。上位3は spec 019 G-11（図柄の強化だけの3択、2026-12-13 承認）で実装・テスト済み。残りはユーザー確認: T013（3択の画像 `Artifacts/Automation/Editor/reward/reward-choice.png`）と T014（通しプレイ2周）。通しプレイの手応え（上位1・2の調整を含む）も未確認。**
- 3択（[`specs/019-run-variety/tasks.md`](../../specs/019-run-variety/tasks.md) T010〜T014）: 候補は `run_rewards.csv` の5種類の7の `*_up` だけ。画面は `RewardChoiceScreen`（図柄の絵＋段の印 いま▶後）、Setup `Reward Choice Screen (spec 019)`。PlayMode は既定で `RunController.SkipRewardChoice = true`、`RewardChoiceTests` だけ出す。枠の見た目は仮。
- 単純な配置の Bot（4職1体ずつ、スロット・強化なし）ではステージ2〜4で大きくライフを失った（参考程度。画像 `Artifacts/Automation/Editor/balance/`）。難しさの判断はユーザーの通しプレイで。
- 対応した値: `stages.csv` の HP 倍率 ステージ2 1→1.6・3 1.3→2。`unit_upgrades.csv` の剣士・弓の攻撃倍率 1/2/3/4/5、バッファーの buff_mult 1/1.25/1.5/1.75/2（倍率 2/2.5/3/3.5/4）。数字は `.agents/skills/game-analysis/scripts/econ_check.py` で見る。
- 直近の spec: [`specs/024-blue7-gale/spec.md`](../../specs/024-blue7-gale/spec.md)（完了）。最終画像 `Artifacts/Automation/Editor/t359/20261213-143247/`（notext-gale-*）。強さを後で上げるなら `Blue7GaleEffectSetup` の startSize と `Blue7GaleEffect` の数を上げて Setup `Build Blue7 Gale Effect (spec 024)` を再実行する。
- 音を変えるときは Setup `Sound (spec 014)` を使う。この Setup は Title シーンも作り直して fileID だけの差分が出るので、Title は git で戻す。
- 文字あり版の開発はユーザーが「開発して」と言うまで止める（2026-12-13）。文字ありの重なりは気にしない。
- 最後の検証: 3択の実装後に EditMode 709/709、PlayMode 成功93・スキップ1・失敗0、ハーネス 8/8（2026-12-13）。Unity 自動操作は停止済み。
- ブランチ: main に直接コミットして origin へ push。CSV は CRLF（run_rewards・slot_reels は LF のまま）。

### 作業の注意
- 撮影のこつ: ステージ1は暗幕（`Shade *` の Graphic）を無効にする。別ステージは `RunController.State.AdvanceStage()`（StageIndex は1始まり）と private `BeginStage` を反射で呼び、`BattleController.SkipShowcase = true`。置く光は `State.Money.Add(500)` の後 `UnitPlacementInput.SelectSlot(2=弓/1=剣士)`。code execute は `-f ファイル` で渡す（引数の引用符が崩れるため）。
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
