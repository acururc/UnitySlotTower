# タスク（spec 033）

- [x] T001 (FR-001〜FR-003) 35個を生成して raw に保存 — 検証: 個数と測定 → 35/35個を保存（6組、全組成功）
- [x] T002 (FR-004) 加工スクリプトと `gen_*.wav` 37個 — 検証: `process_gen_sounds.py --check`（AC-002） → `--check` は37個すべて合格。リール回転だけは元の音が細かい刻みで、いちばん大きい所でも今までより約7dB小さい（音量は上限の1）
- [x] T003 (FR-005・FR-006) SoundSetup の表・カタログだけのメニュー・割り当てテスト — 検証: EditMode の音のテスト、PlayMode `SoundEventTests`、ハーネス → EditMode 44/44、PlayMode `SoundEventTests` 3/3、ハーネス 8/8（2026-12-24）。シーンの変更なし
- [x] T004 (FR-007) `docs/ASSET_LICENSES.md` — 検証: 内容確認 → 1行追加
- [x] T005 (AC-004) 新旧の聴き比べページ、ユーザーの確認 → ページは `Artifacts/audio/033-new-sounds/index.html`（git 管理外）。2026-12-25 ユーザーがOK
- [x] T006 (FR-008) OK のあとで古い効果音を消す → 44個とKenneyの本文を削除、参照なしを確認（2026-12-25）
- [x] T007 (AC-004、2026-12-25 ユーザー「敵の撃破のぐちゃって音は好ましくない。毒はOK」) 撃破音3個を、湿った音のない乾いた音に作り直す → 測定合格、`SoundCatalogAssetTests` 29/29。2026-12-25 ユーザーがOK
