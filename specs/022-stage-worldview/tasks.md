# tasks: spec 022

- [x] T001 (FR-006) `stages.csv` に `theme` 列（1〜3 city、4〜7 facility、8 core）、`StageDefinition.ThemeId`、不正値は検証で弾く。テスト先行 — 検証: EditMode 697/697 成功（新規3件を含む、2026-12-07）
- [x] T002 (FR-006) `StageLook` と `BattleFieldView.Show(map, theme)`、`BattleController` から theme を渡す。ルックがなければ今の立方体。マップの外の飾り（D-06）と、マスの立方体のマテリアル — 結果: PlayMode 成功88・スキップ1・失敗0（2026-12-07）、ハーネス 8/8。舞台の切り替えの PlayMode テストは T012 で足す
- [x] T003 (FR-001・FR-007) 崩れた都市の素材を探して取り込み、ライセンスを記録 — 結果: ambientCG のテクスチャ4種（自動取得）と Quaternius の Zombie Apocalypse Kit（ユーザーが入手）の FBX 20個。Downtown City MegaKit・Modular SciFi MegaKit もユーザーが入手済み（`Documents/UnitySlotTowerDownloads/`、都市では未使用）。kit の色は彩度を落とした派生アトラス。`docs/ASSET_LICENSES.md` に2行
- [x] T004 (FR-001・FR-002・FR-005) 崩れた都市のマス（地上・高台・通れない）と飾り — 結果: 道は暗いアスファルト、高台は明るいコンクリート板、通れないマスはがれき・装甲車・タイヤ・バリケード。画像 `Artifacts/Automation/Editor/s022/s022-city-v4-s2-archer-1.png`・`-sword-1.png` で緑の光と黄のカーソルがどちらのマスでも見える
- [x] T005 (FR-003) 崩れた都市の出現地点（機械側のゲート）と本拠地（革命軍の拠点） — 結果: ゲートは鋼の柱と赤い光の帯、本拠地はがれきの囲いとシアンの光の見張り台（光る演出中だけ色を上書き）。画像同上
- [x] T006 (FR-004) 崩れた都市の背景（マップの外・遠景） — 結果: D-06 の 3D の外周（縁と手前は低い物、奥2マス目から崩れたビル・給水塔・街灯）。画像 `s022-city-v4-s1.png`。ゆっくり動く物（P-02）はまだない
- [ ] T007 (AC-001・AC-002) 崩れた都市（first・battle_a・battle_b）をユーザーが画像で確認。2026-12-07 初版は「雰囲気はいいが、とりあえずたくさん置いただけ感」「外周が明るく中が暗くて見にくい」→ D-07 で作り直し（つながった障害物を 2×1・1×2・3×1・1×3・2×2 の飾りでまとめる `PiecePacker`、外周は暗い地面1枚＋奥2マス目から崩れたビルの並び＋まばらな低い物 12%、マップの中を明るく）。EditMode 701/701。画像 `Artifacts/Automation/Editor/s022/s022-city-v6-summary.png`（first・battle_a・battle_b）。再確認待ち
- [ ] T008 (FR-001〜FR-005・FR-007) 機械の施設のマス・飾り・出現地点・本拠地・背景 — 検証: 画像
- [ ] T009 (AC-001・AC-002) 機械の施設（elite_a・battle_c〜e）をユーザーが画像で確認
- [ ] T010 (FR-001〜FR-005・FR-007) AI の中枢のマス・飾り・出現地点・本拠地・背景 — 検証: 画像
- [ ] T011 (AC-001・AC-002) AI の中枢（boss_a）をユーザーが画像で確認
- [ ] T012 (AC-003・AC-004) EditMode・PlayMode 全件、全マップの画像、ライセンス一覧、ハーネス
