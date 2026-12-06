# Resume state

## 現在の作業

更新: 2026-12-06 Asia/Tokyo / 状態: **spec 021 変更7 まで実装・検証済み。残りは T007（ユーザーの Play 確認）。**
- 正本: [`specs/021-battle-hud-layout/spec.md`](../../specs/021-battle-hud-layout/spec.md)（承認済み: 初版〜変更7、変更7 D-20・FR-012 は 2026-12-06 承認）、`plan.md`（変更4〜6 節）、`tasks.md`（T001〜T006・T008〜T023 完了）。
- ユーザーの確認（2026-12-06、4回目）: キャラの黒い向きの印は OK。敵が斜めに見えるのは四角い体を遠近で見ているだけなので直さない（ユーザー回答）。金貨を並べた仮の縁は「ダサい」→ 参考画像（パチスロ液晶の周りの結晶の縁と、角・下の中央の金の台座の宝石）のように黄金でキラキラにする（変更7）。
- 変更7 の中身: `Editor/Setup/GoldFrameTextures.cs` が自作の絵を `Art/VFX/GoldFrame/` に作る（結晶の帯 512×160・ルビー/エメラルドの宝石飾り・8本光のきらめき）。`CoinFountainEffectSetup` がそれを `frameSprite`・`frameCenterSprite`・`frameCornerSprite`・`frameGlintSprite` に入れる（Setup 実行済み、`Game.unity` 保存済み）。`CoinFountainEffect`: 帯は結晶の先を内側へ（左 -90°・右 90°）、太さ 0.06、宝石飾りは下の中央（1段目〜）と下の両角（2段目〜）、きらめきは段×4、光の筋が下の中央から左右へ流れる。部品は `EnsureFrameParts` で初回にまとめて作る。
- 検証（2026-12-06、変更7 後）: EditMode 691/691、PlayMode 成功88・スキップ1（撮影用）・失敗0、ハーネス 8/8。画像 `Artifacts/Automation/Editor/s021/s021-v7b-frame1.png`・`frame3.png`・`frame4.png`（段ごとの縁）。
- 未撮影: battle_a/elite_a/boss_a の画像（変更3 から）。縦長のステージは別 spec（ユーザー回答）。
- Unity 自動操作は停止済み（8080 閉、Editor は開いたまま、Play も停止）。
- 次の操作: ユーザーが Play で縁の見た目（結晶の大きさ・太さ・きらめきの量）を確認 → 調整があれば Inspector 既定値か `GoldFrameTextures` を直して Setup（`Tools/UnitySlotTower/Setup/Build Coin Fountain Effect (spec 009)`）を再実行 → T007 を閉じて spec 021 を閉じる。- 続く注意: Play 中の撮影は CLI 1回に1〜2秒かかるので短い演出は `Time.timeScale` を下げる（0.02 程度）。高解像度は `camera screenshot --super-size 3`。`Battlefield.AddUnit` は省略可能な引数があるので反射では `GetParameters()` の既定値で埋める。ステージ1の見せ場では `Battlefield.Advance` が止まるので効果の待ちは `AdvanceEffectDelays(steps)`。CLI の失敗時の出力は `*> file` で拾う。
- ブランチ: main に直接コミットして origin へ push。CSV は CRLF。PlayMode テストは `PlayModeTestSetup` が見せ場を飛ばす。ui_texts.csv に字を足したら `Create Text Mode Font (T352)` を再実行。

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
