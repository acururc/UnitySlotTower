# Resume state

## 現在の作業

更新: 2026-12-06 Asia/Tokyo / 状態: **spec 021 変更3 まで実装・検証済み。残りは T007（ユーザーの Play 確認）だけ。**
- 正本: [`specs/021-battle-hud-layout/spec.md`](../../specs/021-battle-hud-layout/spec.md)（承認済み: 初版 FR-001〜FR-010＋変更1 D-07 と plan＋変更2 D-08＋変更3 D-09〜D-12 と plan、2026-12-06）、`plan.md`、`tasks.md`（T001〜T006・T008〜T012 完了、結果つき）。
- 変更3: スキル欄は縦（文字ありの名前は右）、札は開いて始まる（`CardDrawer.startOpen`、`NodeBegan` で毎ステージ）、俯角 60°＋マスの奥行き `BattleCameraFit.CellDepth` 1.25（`BattleFieldView.CellDepth`）、味方の体はカメラ側へ 30°（`BattleActorsView.bodyTurnDegrees`、Nose は本当の向き）。検証: EditMode 691/691、PlayMode 成功87・スキップ1・失敗0、ハーネス 8/8、画像 `s021-p-change3.png`。battle_a/elite_a/boss_a の画像は未撮影（Play 中に `BattleFieldView.LoadMap` を反射で呼んでも表示が変わらない。撮るなら前の map-* 画像の撮り方を探す）。縦の空きは 70°より約1割減ったが上に空きが残る。`CellDepth` は 9×6 で約1.3、他は1.5まで上げられる（計算）。縦長のステージは別 spec（ユーザー回答）。
- 2026-12-06: ポート 8080 を別の PHP プレビュー（Temp\lecture-game-preview）が使っていて MCP がつながらなかった。ユーザーの許可で停止。
- 中身: 上中央に本拠地HP・残りの敵、左上に発動中のスロットスキルだけ（`Runtime/Battle/SlotSkillTray.cs`）、右上に倍速・一時停止、札は開閉式（`Runtime/Battle/CardDrawer.cs`、下端のつまみに所持金。変更2 D-08 でつまみのクリックで開閉、配置中も自動では閉じない）、カメラは筐体の上全部を映し俯角 70°（変更3 で 60°、`PortraitLayout.BattleView`・`BattleCameraFit`）、コインは金貨5枚＋中央の「¥×前 ▶ ×後 ▲」の札が左上へ飛んで着く瞬間に倍率が上がる（`CoinFountainEffect`、`coin_delay_seconds` 1.5→2.0）。
- シーンは Setup `Tools/UnitySlotTower/Setup/Battle HUD Layout (spec 021)`（`Editor/Setup/BattleHudLayoutSetup.cs`）で変更・保存済み。再実行しても同じ結果。古い帯・操作バーの Setup（Restyle Battle HUD・Operation Bar Rebuild・Slot Effect Band・Apply Half Layout・Add Text Mode Labels）は新しい配置があるとエラーを出して止まる。
- 検証（2026-12-06）: EditMode 686/686、PlayMode 成功86・スキップ1（撮影用）・失敗0、ハーネス 8/8、Console エラー0。画像 `Artifacts/Automation/Editor/s021/`（a 閉じた札、b-open-card-1 開いた札、f-card/g-card-fly 倍率の札、k-tray スキル4つ、l-text 文字あり、map-battle_a/elite_a/boss_a）。前の配置の比較は `Artifacts/Automation/Player/20261205-000945-519/player.png`。モックは `Artifacts/design/021-hud-layout.png`。
- 変更2 後の検証（同日）: EditMode 686/686、PlayMode 成功86・スキップ1・失敗0、ハーネス 8/8、画像 `s021-m-click-closed.png`・`s021-n-click-open.png`。開いたままだと手前の段のマスは札に隠れる（クリックで閉じてから置く、ユーザー合意）。
- 仮置きの数字（ユーザーのプレイで調整）: 札の動き 0.18秒（`CardDrawer` の Inspector）、倍率の札の大きさ・中央にいる割合 0.6（`CoinFountainEffect`）、HUD の位置（Setup の定数）。
- 分かっていること: マップは横幅いっぱいなので、マスの横幅は中央の列で約5%大きくなっただけ。上下に空きが残る（D-07 で合意済み）。コインの倍率は 0.15 刻みで、表示は小数1桁の四捨五入（1.15→×1.2、前からの仕様）。
- Unity 自動操作は停止（8080 閉、Editor は開いたまま）。
- 次の操作: ユーザーが Play で札の開閉（クリック）の感じとコインの演出（お金が増えたように見えないか）、変更3（60°・奥行き・斜めの体・縦の欄）を確認 → 指摘があれば数字を調整 → T007 を閉じる。その後は 001 T505 の再実行（T502 の残りの後）・3択の再設計（spec 019 保留）などから選ぶ。
- 続く注意: Play 中の撮影は CLI 1回に1〜2秒かかるので、短い演出は `Time.timeScale` を下げて撮る。ステージ1の見せ場では `Battlefield.Advance` が止まるので、効果の待ちは `AdvanceEffectDelays(steps)` で進める。`ApplySlot` は引数2つ（`SlotSymbol, double`）を反射で渡す。CLI の失敗時の出力は `*> file` で拾う。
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
