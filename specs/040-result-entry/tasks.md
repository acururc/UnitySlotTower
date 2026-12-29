# タスク（spec 040）

- [x] T001 (FR-005) `WaveProgress.CollectUpcoming` — 検証: `WaveProgressTests`（結果 2026-12-26: EditMode 108件のうちに含めて合格）
- [x] T002 (FR-008) ステージ6の地図と道 — 検証: `BattleMapTests`・`StageDataTests`（結果 2026-12-26: 同上）
- [x] T003 (FR-009) ステージ6の難しさ合わせ — 検証: `Run-PlaySim.ps1 -Filter stage6`（結果 2026-12-26: 弓の突破率（所持金1500/3000/5000）: 変更前 60/96/100%、変更後 70/94/100%）
- [x] T004 (FR-004・FR-006) 外へ伸びる道・出口・外の地面 — 検証: 全8ステージの Editor 画像（結果 2026-12-26: Editor の画像で8ステージ確認）
- [x] T005 (FR-005・FR-007) 外から歩いてくる敵 — 検証: PlayMode テストと連続コマ（結果 2026-12-26: `EnemyEntranceTests` 合格、連続コマ確認）
- [x] T006 (FR-003) 攻撃速度の青い残像 — 検証: `SlotCabinetEffectTests` と Editor 画像（結果 2026-12-26: テスト合格。体に残像がかぶる指摘を受け、体の形をステンシルで抜いた）
- [x] T007 (FR-001・FR-002) 札3枚のリザルト — 検証: `StageTransitionTests` と Editor 画像（結果 2026-12-26: テスト合格。通常・全部0・5桁とマイナスの画像を確認（数値は Play 中に渡した。文字あり版のテストは流していない））
- [x] T008 批評役の確認（2回まで）、ハーネス、ユーザーの画像確認（批評1回、必須1件を直した。直した後の画像は自分で確認。ハーネス8件合格。ユーザーの画像確認 OK）（リザルトと敵の入り方は 2026-12-26 ユーザー OK）
- [x] T009 (FR-003・D6) 目印を案 F（稲妻）へ作り直し — 検証: `SlotCabinetEffectTests`・`EnemyEntranceTests` 8件合格、Editor の画像（2026-12-27）。ユーザーの画像確認 OK
- [x] T010 Windows ビルドでの表示 — 検証: `Test-UnityPlayer.ps1 -Tour Battle`・`-Tour Entrances` とタイトルの撮影（結果 2026-12-29: ビルド errors 0、3本とも終了コード 0。画像で全8ステージの敵の入場・稲妻・リザルトを確認。お金は撮影のために ¥3000 足した。ユーザーの通しプレイは未実施）
