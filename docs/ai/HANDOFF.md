# Resume state

## 現在の作業

更新: 2026-12-13 Asia/Tokyo / 状態: **spec 024（青7の疾風の演出と音）は T001〜T004 完了。ユーザーが画像と音を見て強さ・音を決める待ち。**
- 正本: [`specs/024-blue7-gale/spec.md`](../../specs/024-blue7-gale/spec.md)（2026-12-13 承認、FR-001〜FR-007）、`plan.md`、`tasks.md`。画像 `Artifacts/Automation/Editor/t359/20261213-010850/`（gale-gust・gale-whirl・gale-swirl）。
- 仕組み: `Blue7GaleEffect`（`Aligned` の青7で風の筋と集まる粒 → `BlueSped` で竜巻 → `IsSpeedUp` の間は足元の渦と攻撃ごとの残像）。Setup `Build Blue7 Gale Effect (spec 024)`（何度でも同じ、渦の絵は `MagicCircleTextures.Blue7Swirl`）。`SlotBoardEffect` は青7を出さない。リールの光の青7は青い風の筋。音は `digital_zapThreeToneUp`（Setup `Sound (spec 014)`。この Setup は Title シーンも作り直して fileID だけの差分が出るので、音だけ変えるときは Title を git で戻す）。
- 風は自陣側（出現口と反対の端、最初のマップでは右の E 側）から敵側へ吹く（`WindFromHighX`、ユーザー指摘で修正）。太い風の帯（`Gust Wisps`）を足し、筋・竜巻を大きく・多くした（ユーザー: もう少し派手に）。画像 `Artifacts/Automation/Editor/t359/20261213-143247/`（notext-gale-*）。さらに強めるなら `Blue7GaleEffectSetup` の startSize と `Blue7GaleEffect` の数を上げて Setup を再実行する。
- 早見表の区切り線: 撮影は約 0.46 倍に縮むので、2px の線が行の位置によって消えていた（青7/緑7・緑7/黄7の間）。3px にして直した（`HelpRebuildSetup.Row`）。画像で7行すべてに出ることを確認済み。
- 左上の効果の欄（Skill Tray）は 1.5 倍、間隔 -20（ユーザー: アイコンをもっと大きく、縦の間隔が多い）。欄の pivot を左上にして localScale を掛ける（`BattleHudLayoutSetup.TrayScale`・spacing、シーンにも同じ値を直接入れた）。画像 `Artifacts/Automation/Editor/t359/20261213-134743/notext-effects.png`。
- 文字あり版の開発はユーザーが「開発して」と言うまで止める（2026-12-13）。文字ありの重なりは気にしない。
- 前の spec 023（白7＝氷、青7＝攻撃速度）は完了済み。
- 検証（風の向きと派手さの後）: EditMode 706/706、PlayMode 成功89・スキップ1・失敗0（2026-12-13）。Unity 自動操作は停止済み（8080 閉、Editor は開いたまま）。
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
