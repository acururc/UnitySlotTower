# tasks: 強敵・ボスのマップを広げる

正本は [`spec.md`](spec.md)、設計は [`plan.md`](plan.md)。

- [x] T001 (FR-401・FR-404) 検証器の大きさの上限を 12×6 に、カメラのテストに 12×6 を足す — 検証: EditMode `BattleCameraFitTests` — 2026-12-04 完了（下の EditMode 681/681 に含む）
- [x] T002 (FR-401〜FR-403) `elite_a`・`boss_a` のマップ・経路・`waves.csv` の出現口を作り直し、AC-402 のテストを足し、ステージ4のテストを G-05 に合わせる — 検証: EditMode 全件（実データ） — 2026-12-04 EditMode 681/681。旧来の大きさのテスト2件（`Project_Maps_Are_9_To_10_By_4_To_5`→`..._Except_Elite_And_Boss`、`Map_Outside_The_Size_Range_Is_An_Error` は7行にして範囲外にする）も直した。経路の長さ: elite g1 17・g2 18・a1 13、boss g1 15・g2 14・g3 14・a1 15 マス
- [ ] T003 (AC-403・AC-404) 2枚の Play 中の画像を撮ってユーザーに見せる。PlayMode 全件、ハーネス — 検証: 画像、テストの件数 — 2026-12-04 画像 `Artifacts/Automation/Editor/s020/elite_a.png`・`boss_a.png`（Play 中に `BattleFieldView.Show(LoadMap(id))`、Units・Enemies・Shots を隠し `timeScale=0`）で 12×6 が画面に収まり、出現口・本拠地・高台が見分けられる。配置の緑の光は撮れていない（`UnitDeployment` は実際の戦闘のマップを使うので、表示だけ差し替えたマップでは光らない）。PlayMode 成功84・スキップ1・失敗0、Console エラー0、ハーネス 8/8。残り: ユーザーがステージ4・8を遊んで、光の見え方と「1か所ふさぐだけでは勝てない」を確認
- [x] T004 文書（001 D-71・plan、spec 015 FR-030 の注記）と HANDOFF — 検証: 差分の確認
