# Resume state

## 現在の作業

更新: 2026-12-06 Asia/Tokyo / 状態: **spec 021 変更9 まで実装・検証済み。残りは T007（ユーザーの Play 確認）。**
- 正本: [`specs/021-battle-hud-layout/spec.md`](../../specs/021-battle-hud-layout/spec.md)（承認済み: 初版〜変更9、変更9 D-22 はユーザーの直接の依頼）、`plan.md`（変更4〜6 節）、`tasks.md`（T001〜T006・T008〜T026 完了）。
- 変更7（D-20）: 縁は自作の金色の結晶の帯（`Editor/Setup/GoldFrameTextures.cs` → `Art/VFX/GoldFrame/`）、きらめき（段×4）と流れる光の筋。
- 変更8（D-21、ユーザーのスケッチ）: 縁が発動中スキル・札・つまみに重なって見にくい → `CoinFountainEffect` の縁の道は片側4本（つまみの上辺、つまみの横、札の列の上端〈閉じればモニター下端〉、左右の辺を上の端まで）を毎フレーム `CardDrawer.CardsRect`・`TabRect` から作る。縁は Setup が作る `Gold Frame Layer`（Portrait Root の先頭＝HUD の後ろ）に描く。宝石飾りは「意味が分からない」のでなくした。
- 変更9（D-22）: 角のつなぎ目 → 帯は角で止め、継ぎ目（片側3つ）に角の絵（`Gold Crystal Corner Inner/Outer.png`、`GoldFrameTextures.InnerCorner/OuterCorner`）。つまみの横の線は最低でも縁の太さ。左上の `Skill Tray` は `CoinFountainEffect.KeepTrayInsideFrame` が毎フレーム左の縁の内側（太さ×1.15）へ寄せる（縁が無いときも）。右上のボタンは縁に重ねたまま（依頼外）。
- 検証（2026-12-06、変更9 後）: PlayMode 成功88・スキップ1（撮影用）・失敗0、ハーネス 8/8。EditMode は未実行（Core 変更なし、変更8 後は 691/691）。画像 `Artifacts/Automation/Editor/s021/s021-v9-frame4-open.png`・`s021-v9-frame4-closed.png`（1316 幅、`--super-size 2` は効かなかった）。Setup（Build Coin Fountain Effect）実行済み、`Game.unity` 保存済み。
- 未撮影: battle_a/elite_a/boss_a の画像（変更3 から）。縦長のステージは別 spec（ユーザー回答）。
- Unity 自動操作は停止済み（8080 閉、Editor は開いたまま、Play も停止）。
- 次の操作: ユーザーが Play で縁の角・スキルの欄の位置を確認 → 調整 → T007 を閉じて spec 021 を閉じる。- 続く注意: Play 中の撮影は CLI 1回に1〜2秒かかるので短い演出は `Time.timeScale` を下げる（0.02 程度）。高解像度は `camera screenshot --super-size 3`。`Battlefield.AddUnit` は省略可能な引数があるので反射では `GetParameters()` の既定値で埋める。ステージ1の見せ場では `Battlefield.Advance` が止まるので効果の待ちは `AdvanceEffectDelays(steps)`。CLI の失敗時の出力は `*> file` で拾う。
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
