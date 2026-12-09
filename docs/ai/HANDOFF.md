# Resume state

## 現在の作業

更新: 2026-12-09 Asia/Tokyo / 状態: **spec 022（ステージ・背景を世界観に合わせる）実装中。都市（T007）・施設（T009）はユーザー確認済み。AI の中枢（T010）を作り、ユーザーの「近未来感が強い、もう少し荒廃した世界に」で作り直し、「奥の背景が規則的に並びすぎ」で奥の並びを崩した（v9、`StageLook.cityIrregular`）。次はユーザーの画像確認（T011、`Artifacts/Automation/Editor/s022/s022-core-v9-summary.png`）→ T012（全テスト・全マップの画像・ライセンス）。**
- 中枢: `StageLookSetup.BuildCore`（`Art/Stage/Looks/Core.asset`・`Looks/Core/`）。壊れたサーバー `Rack`（lit＝光る割合、lean＝傾き）・倒れたサーバー `Toppled`・操作卓 `Console`・がれき `Debris`・折れた演算塔 `BrokenSpire` は立方体の自作、遠景の塔は都市の `Ruin` を流用。荒廃感の方針: 光はまばらで暗め、白い光なし、錆の見える鈍い鋼。マスの色は `StageLook.groundColor`/`highGroundColor` が掛かる（マテリアルの _BaseColor ではない）。撮影手順は scratchpad の `rebuild.ps1`（stop→refresh→Setup→Play→ステージ8→撮影×3）を作り直して使う。
- 施設: `StageLookSetup.BuildFacility`（`Art/Stage/Looks/Facility.asset`・`Looks/Facility/`）。素材 `Art/Stage/Quaternius/SciFiKit/`（Modular SciFi MegaKit の FBX (Unity) 30個とテクスチャ。取り込みで付く `_Red` 版テクスチャは `SciFiMaterial` で灰色版に戻し、光る部分はシアン）。配置の仕組みは都市と同じ（通り＝通路、街区＝機械の区画）。
- 撮影: `RunState.StageIndex` は1始まり（ステージ4＝ 4 まで `AdvanceStage`）。弓の置く光は所持金 120 が要るので `State.Money.Add(500)` してから `SelectSlot(2)`。

### 2026-12-09 の小修正（spec 外、ユーザー決定）
- 勝利の帯は簡易リザルト（コイン −使った/+得た、所持金 −/+、ライフ −減った/残り）を出し、**タップで次へ**（1.2 秒たってから。下向きの矢印が点滅、文字あり版は「タップで次へ」）。`BattleController.ContinueFromVictory`・`AutoContinueVictory`（PlayMode テストは既定 true）、表示は `BattleIntroView`（アイコンは HUD から写す）、集計は `BattleNodeRun.Summary`（`CoinWallet.TotalSpent/TotalAdded` の差分）。
- 敵がすべて出た後（`Waves.IsFinished`）の撤退はお金が戻らない（`UnitDeployment.Retreat`/`RetreatRefund`）。
- 検証: EditMode 703/703、PlayMode 成功88・スキップ1・失敗0（1回目に `SoundEventTests.Bgm_Switches...` がシーン読み込みで落ち、再実行で成功）、ハーネス 8/8。画像 `Artifacts/Automation/Editor/victory/victory-summary3.png`（最後の配置の調整後は PlayMode 未再実行）。文言を足したので `Create Text Mode Font (T352)` を再実行済み。
- 正本: [`specs/022-stage-worldview/spec.md`](../../specs/022-stage-worldview/spec.md)（承認済み D-01〜D-06・P-01〜P-03）、`plan.md`、`tasks.md`。
- 仕組み: `stages.csv` の `theme` 列（1〜3 city、4〜7 facility、8 core）→ `StageDefinition.ThemeId` → `BattleFieldView.Show(map, theme)` が `looks`（`StageLook` アセット）から選ぶ。ない舞台は今の立方体。マップの外は暗い地面1枚、すぐ周り1マスに低い塊 `outerNearPieces`（35%）、横と手前は囲む道路、奥は近くから通りで区切った街区に `outerFarPieces`（ビル）、道路に `streetProps`。並びは `MapSeed`（マップ id）で変わる（D-06・D-07）。高台の段差の縁にシアンの線（`highEdgeMaterial`）、マスごとの色の揺らぎ（`tileTintVariation`）。通れないマスは `blockedPieces` を `PiecePacker` でつながったエリアごとに 2×1〜2×2 の飾りで埋める（D-07）。
- 見た目は Setup `Tools/UnitySlotTower/Setup/Stage Looks (S022)`（`Editor/Setup/StageLookSetup.cs`）で作る。city・facility・core。Setup を再実行すると City・Facility のプレハブに fileID だけ変わる差分が出るので、中身が同じなら `git checkout` で戻す（確かめ方: 6桁以上の数字を伏せて sort して diff）。素材: `Art/Stage/AmbientCG/`（テクスチャ4種、施設用の鋼板2種も入れ済み）、`Art/Stage/Quaternius/ZombieKit/`（FBX 20個、彩度を落とした `Zombie_Atlas_Muted.png`）。
- ユーザーが入手した未展開の素材: `C:\Users\PC_User\Documents\UnitySlotTowerDownloads\`（Modular SciFi MegaKit[Standard]・Downtown City MegaKit[Standard]・Zombie Apocalypse Kit）。施設・中枢は Modular SciFi を使う予定。ユーザー方針「ゲームに当ててみて合わなかったら違う素材に変える」。
- 検証（D-07 後）: EditMode 701/701、PlayMode 成功88・スキップ1・失敗0、ハーネス 8/8（2026-12-07）。画像 `Artifacts/Automation/Editor/s022/s022-city-v10-summary.png`（first・battle_a・battle_b）、置く光 `s022-city-v7-place.png`（マスの見た目は v7 から同じ）。Setup は Play 中に実行すると失敗する（先に `editor stop`）。
- 次: T011（中枢のユーザー確認）、その後 T012。
- 撮影のこつ: ステージ1は見せ場の暗幕（`Shade *` の Graphic、不透明度0.72）が出るので撮るときは無効にする。別ステージは `RunController.State.AdvanceStage()` と private `BeginStage` を反射で呼び、`BattleController.SkipShowcase = true`。配置の光は演出が終わってから `UnitPlacementInput.SelectSlot(2=弓/1=剣士)`。screenshot は同名だと `-1` 付きで保存される。
- Unity 自動操作は停止済み（8080 閉、Editor は開いたまま）。
- ブランチ: main に直接コミットして origin へ push。CSV は CRLF。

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
