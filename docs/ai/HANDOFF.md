# Resume state

## 現在の作業

更新: 2026-12-13 Asia/Tokyo / 状態: **spec 025（[`specs/025-readable-info/spec.md`](../../specs/025-readable-info/spec.md)、2026-12-13 承認）を実装・テスト済み。残りはユーザー確認 T005（画像 `Artifacts/Automation/Editor/s025/s025-reward.png`・`s025-hud.png`）。spec 019 の T013（旧3択の画像）は 025 で置き換え、T014（通しプレイ2周）と通しプレイの手応えは未確認。**
- ユーザー判断（2026-12-13）: 敵の強さはいまのまま。3択は効果の強化ではなく「揃いやすさ」（1段で抽選の重み +2、最大2段、3→5→7）。札に数字と記号は出してよい（文は出さない）。
- 3択: `run_rewards.csv` は `weight,2,2` の5つの7。重みは `RunRewards.WeightBonus` → `SlotCabinet.WeightBonus` → `SlotMachine.WeightBonus`（`RunController` がつなぐ）。札の % は `SlotMachine.HitShare`（ラインが揃ったときの割合、発動中で外れる図柄は考えない）。旧 `symbol` 種類（効果 +25%）は仕組みだけ残る。
- 表示: 上端の帯の `Stage Plate`（旗 + n/8）、所持金のつまみの子 `Deploy Plate`（白丸 + 配置数/上限、上限で赤）。`OperationBarStatus` の `stageText`・`deployText`。Setup `Stage And Deploy Count (spec 025)` は `Battle HUD Layout (spec 021)` を再実行したら後に再実行する。
- 最後の検証: EditMode 711/711、PlayMode 成功95・スキップ1・失敗0、ハーネス 8/8（2026-12-13）。Unity 自動操作は停止済み（8080 閉）。
- 文字あり版の開発はユーザーが「開発して」と言うまで止める（2026-12-13）。文字ありの重なりは気にしない。
- 音を変えるときは Setup `Sound (spec 014)`。この Setup は Title シーンも作り直して fileID だけの差分が出るので、Title は git で戻す。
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
- Editor がユーザーの Play 中のまま残っていることがある（Setup の code execute が「during play mode」で失敗する）。止める前にユーザーに確かめる。
- シーンは Editor の Setup メニューで作り直す。Play を止めるとシーンが dirty になるので、Setup の前に保存済みシーンを開き直す。
- 撮影: `Tools/UnitySlotTower/Automation/Capture Screens (T359)` → `Artifacts/Automation/Editor/t359/<日時>/`。Game ビューは 1440×1920。

## 再開のしかた

この節の「現在の作業」だけを読み、記載されたspec・ソース・`git status`・テスト結果と照合する。段階移行・中断・AI切り替え時は `handoff` スキルで上の節を置き換える（追記しない）。
