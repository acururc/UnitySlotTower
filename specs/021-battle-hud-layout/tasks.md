# 021 タスク

- [x] T001 (FR-007) `PortraitLayout.BattleView` を y 0.375〜1.0 に、`BattleCameraFit` を俯角70°・縦横比1.2・上下の除外（`HudTopInset` 0.09・`HudBottomInset` 0.06）つきに。EditMode テストを更新 — 検証: EditMode 686/686（`Middle_Row_Is_Not_Narrower_Than_Before` で中央の列のマス幅が前以上、全マップの角が除外の内側）
- [x] T002 (FR-002・FR-009) `SlotSkillTray`（濃さと横の位置だけ動かす。大きさは揃いの演出の弾みと取り合うので触らない）と `OperationBarStatus` の変更 — 検証: PlayMode `Skill_Tray_Shows_Only_Active_Skills` 成功
- [x] T003 (FR-004〜FR-006) `CardDrawer` — 検証: PlayMode `Card_Drawer_Opens_Near_The_Bottom_And_Closes_While_Placing` 成功。既存の札をマウスで押すテストは、つまみへマウスを動かして開いてから押す（`UnitPlacementInputTests.OpenCards`）
- [x] T004 (FR-001〜FR-004・FR-010) Setup `Tools/UnitySlotTower/Setup/Battle HUD Layout (spec 021)` を作って実行、古い Setup（Restyle Battle HUD・Operation Bar Rebuild・Slot Effect Band・Apply Half Layout・Add Text Mode Labels）は止まる、シーン保存 — 検証: 画像 `Artifacts/Automation/Editor/s021/`（`s021-a.png` 閉じた札、`s021-b-open-card-1.png` 開いた札、`s021-k-tray.png` 4つのスキル、`s021-l-text.png` 文字あり、`s021-map-battle_a/elite_a/boss_a.png`）、Console エラー0
- [x] T005 (FR-008) コインの倍率の札（中央→左上、前後の倍率は Core の待ちから毎フレーム確かめる）、金貨5枚、`coin_delay_seconds` 2.0 — 検証: PlayMode `Aligning_Plays_The_Effect_Toward_Its_Target_While_The_Battle_Waits` に札の文字・飛ぶ・消えるを追加して成功、EditMode `Rate_Card_Shows_The_Last_Pending_Step`、画像 `s021-f-card.png`・`s021-g-card-fly.png`
- [x] T006 (AC-005) 全件 — 検証: EditMode 686/686、PlayMode 成功86・スキップ1（撮影用）・失敗0、ハーネス 8/8
- [x] T008 (変更2 D-08、FR-005・FR-006) 札の開閉をつまみのクリックに（`CardDrawer` は Button の onClick で開閉、矢印は閉じて上・開いて下、配置中も自動では閉じない）。Setup を再実行 — 検証: PlayMode `Card_Drawer_Toggles_With_The_Tab` 成功、札を押すテストはつまみをクリックして開く（`UnitPlacementInputTests.OpenCards`・`InputOnlyRunTests`）。全件 EditMode 686/686、PlayMode 成功86・スキップ1・失敗0、ハーネス 8/8。画像 `s021-m-click-closed.png`・`s021-n-click-open.png`
- [ ] T007 (AC-003・AC-004・AC-006・AC-007) ユーザーが Play で確認。2026-12-06: 札の開閉 OK、スキル欄とカメラ OK。コインの演出（「演出とは言えない」）と体の向き（「軸が違う」）は変更4へ。同日 変更4 の確認で体（「頭が見える、傾いて見えないことが大事」）とコイン（「分かりにくい、ステージ全体・ずっと金色でよい」）が変更5へ。残り: 変更5 の確認
- [x] T009 (変更3 FR-007) `BattleCameraFit` 60°・`CellDepth` 1.25（`Fit` の `cellDepth`）、`BattleFieldView` の奥行き（位置・マス・枠・格子・タイルのモデル、塔は伸ばさない）、`UnitPlacementView` の印 — 検証: EditMode `Near_Row_Is_Not_Narrower_Than_Before`・`Map_Is_Taller_On_Screen_Than_At_70_Degrees`・`Pitch_Is_60_And_Cells_Are_Deeper_Than_Wide`・`All_Corners_Are_In_View` 成功
- [x] T010 (変更3 FR-002・FR-005) `SlotSkillTray` の縦並び（文字ありの名前は右）、`CardDrawer` の `startOpen`＋`NodeBegan` で開く、Setup を再実行してシーン保存 — 検証: PlayMode `Skill_Tray_Shows_Only_Active_Skills`・`Card_Drawer_Toggles_With_The_Tab` 成功
- [x] T011 (変更3 FR-011) `BattleActorsView` の体の振り（`bodyTurnDegrees` 30） — 検証: PlayMode `UnitBodyTurnTests` 成功
- [x] T012 (変更3 AC-005・AC-006) 全件 — 検証: EditMode 691/691、PlayMode 成功87・スキップ1・失敗0、ハーネス 8/8。画像 `s021-p-change3.png`（first、スキル4つ縦・札が開いて始まる・60°）。battle_a・elite_a・boss_a の画像は撮れていない（`LoadMap` を呼んでも表示が変わらなかった）。12×6 は EditMode の式で確認
- [x] T013 (変更4 FR-011) `BattleActorsView` の体を横の軸でカメラ側へ倒す（`bodyTiltDegrees` 30、ゲージ・狙う点も合わせる、Nose は床） — 検証: PlayMode `Bodies_Tilt_Toward_The_Camera_And_Nose_Keeps_The_Facing` 成功、画像 `s021-v4-q-tilt.png`
- [x] T014 (変更4 FR-008) `CoinFountainEffect` の中央の札を金色の光（幕・帯・粒）＋敵の金色（`FlashEnemiesGold`）＋左上のスタンプに置き換え — 検証: PlayMode `SlotCabinetEffectTests` のコイン部分 成功、画像 `s021-v4-s-gold2.png`（光）・`s021-v4-t-stamp-in.png`（スタンプが降りる）・`s021-v4-u-stamp-land.png`（押された）・`s021-w-enemy-gold3.png`（敵が金色）
- [x] T015 (変更4 AC-005) 全件 — 検証: EditMode 691/691、PlayMode 成功87・スキップ1・失敗0、ハーネス 8/8
- [x] T016 (変更5 FR-011) 体を画面でまっすぐ立てる（`UprightTilt`・`Stand`、味方と地上の敵） — 検証: PlayMode `Bodies_Stand_Upright_On_Screen_And_Nose_Keeps_The_Facing` 成功、画像 `s021-v5-q-tilt.png`
- [x] T017 (変更5 FR-012) 倍率が上がっている間の戦場の金色（幕・帯・粒・敵のきらめき）と揃った瞬間の強い金色 — 検証: PlayMode `StageGoldTests` 成功、画像 `s021-v5-s-gold2.png`（揃った瞬間）・`s021-v5-z-stay.png`（続く金色）
- [x] T018 (変更5 AC-005) 全件 — 検証: EditMode 691/691、PlayMode 成功88・スキップ1・失敗0、ハーネス 8/8
