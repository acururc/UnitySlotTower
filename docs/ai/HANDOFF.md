# Resume state

## 現在の作業

更新: 2026-12-13 Asia/Tokyo / 状態: **spec 023（白7＝氷、青7＝攻撃速度、残りのアイコン）は T001〜T004 すべて完了。次の作業は未定（ユーザーに聞く）。**
- 正本: [`specs/023-white7-ice/spec.md`](../../specs/023-white7-ice/spec.md)（2026-12-12 承認、FR-001〜FR-009）、`plan.md`、`tasks.md`（結果と画像のパス）。画像 `Artifacts/Automation/Editor/t359/20261213-001702/`。
- 仕組み: `SlotSymbol.White7` は値を変えないよう末尾（7種、リール 7 コマ）。停止は白7（`white_stop_seconds`・`White7FreezeEffect`・`WhiteFroze`・`SoundId.White7`）、青7は攻撃速度（`blue_speed_*`、`SlotEffects.SpeedRate`、`BlueSped`、欄 `SlotSkillTray.Speed`、仮の演出はリールの粒がバーと同じ・盤面は青い矢印、仮の音 `digital_powerUp2`）。ハート＝ライフの印、拳＝攻撃力の印、稲妻の人＝欄の攻撃速度。シーンへは Setup `Apply White7 And Icons (spec 023)`（何度でも同じ）→ `Build Help Pages (spec 016)`。文言を足したら `Create Text Mode Font (T352)`。
- 残りの気づき（未対応）: 早見表の図柄のページで青7と緑7の間だけ区切り線が見えない（見た目のみ）。青7の演出と音は仮で、本番は後で決める。
- 前の spec 022（ステージ・背景）と 2026-12-11 の図柄の仮アイコン差し替えは完了済み。
- 検証（最終）: EditMode 706/706、PlayMode 成功88・スキップ1・失敗0、ハーネス 8/8（2026-12-13）。Unity 自動操作は停止済み（Editor は開いたまま）。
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
