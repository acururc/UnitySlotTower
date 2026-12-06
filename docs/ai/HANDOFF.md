# Resume state

## 現在の作業

更新: 2026-12-06 Asia/Tokyo / 状態: **spec 021 変更4 まで実装・検証済み。残りは T007（ユーザーの Play 確認）だけ。**
- 正本: [`specs/021-battle-hud-layout/spec.md`](../../specs/021-battle-hud-layout/spec.md)（承認済み: 初版〜変更3、変更4 D-13・D-14 は 2026-12-06 承認）、`plan.md`（変更4 節あり）、`tasks.md`（T001〜T006・T008〜T015 完了、結果つき）。
- ユーザーの確認（2026-12-06）: 札の開閉 OK、スキル欄（縦）とカメラ（60°）OK。コインの中央の札は「演出とは言えない」→ 変更4 で金色の光＋スタンプへ。体の縦軸の振りは「軸が違う」→ 変更4 で横の軸で倒す。
- 変更4 の中身: `BattleActorsView` の体は画面の横の軸で足元を支点にカメラ側へ 30°倒す（`bodyTiltDegrees`、旧 `bodyTurnDegrees` を FormerlySerializedAs、Nose は床で本当の向き）。`CoinFountainEffect` は金貨が戦場の上で弾け→金色の幕・帯・粒が上から降り→敵が上から順に1秒金色（HDR、`FlashEnemiesGold`）→「¥×後 ▲」のスタンプが中央から縮んで左上の倍率の表示へ押される（`CoinGained` の瞬間）。割合・大きさ・色は Inspector（仮置き、ユーザーのプレイで調整）。
- 検証（2026-12-06、変更4 後）: EditMode 691/691、PlayMode 成功87・スキップ1（撮影用）・失敗0、ハーネス 8/8。画像 `Artifacts/Automation/Editor/s021/`: `s021-v4-q-tilt.png`（4方向の倒した体）、`s021-v4-s-gold2.png`（光）、`s021-v4-t-stamp-in.png`・`s021-v4-u-stamp-land.png`（スタンプ）、`s021-w-enemy-gold3.png`（敵が金色）。撮影は timeScale を下げ、`OnAligned` と `ApplySlot` を反射で呼んだ（stage 1 は敵が出口付近に並ぶ）。
- 新しい Inspector の値はシーンに保存していない（既定値が使われる）。Editor のメモリ上のシーンに古い既定値が残ることがあるので、Play で確かめる前に保存済みの `Game.unity` を開き直す（2026-12-06 にこれで敵の光が 0.6 秒・暗い色のままに見えた）。
- 未撮影: battle_a/elite_a/boss_a の画像（変更3 から、`LoadMap` を反射で呼んでも変わらない）。縦長のステージは別 spec（ユーザー回答）。
- Unity 自動操作は停止（Editor は開いたまま、Play も停止）。
- 次の操作: ユーザーが Play でコインの演出（演出として見えるか・お金が増えたように見えないか）と倒した体を確認 → 指摘があれば数字を調整 → T007 を閉じて spec 021 を閉じる。その後は 001 T505 の再実行・3択の再設計（spec 019 保留）などから選ぶ。
- 続く注意: Play 中の撮影は CLI 1回に1〜2秒かかるので短い演出は `Time.timeScale` を下げる（0.02 程度）。高解像度は `camera screenshot --super-size 3`。`Battlefield.AddUnit` は省略可能な引数があるので反射では `GetParameters()` の既定値で埋める。ステージ1の見せ場では `Battlefield.Advance` が止まるので効果の待ちは `AdvanceEffectDelays(steps)`。CLI の失敗時の出力は `*> file` で拾う。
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
