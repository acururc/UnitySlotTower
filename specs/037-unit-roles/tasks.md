# タスク（spec 037）

- [x] T001 (FR-001〜FR-005、AC-001・AC-002) 表・Core・検証器とテスト — 検証: EditMode 全件 773/773（2026-12-25）
- [x] T002 (AC-003) 自動プレイで強化の順を比べる — 100周ずつ: 弓最大→支援→剣士 15%、弓2段→剣士3段→弓 17%（差2ポイント）、弓3段→剣士3段→弓 20%。弓の HP の伸びを変更前のままにすると 32%・25%・29%（変更前の表では弓最大の順が 28%）。どちらでも AC-003 を満たす
- [x] T003 (FR-006) 見本 A〜C — `Artifacts/design/037-unit-roles/mock.png`
- [x] T004 (FR-006) 見本は B、弓の HP は今の実装のまま（2026-12-25 ユーザー、spec D4）
- [x] T005 (FR-006、AC-004) B を実装 — PlayMode `UnitPlacementInputTests` 19/19（2026-12-25）。Editor 画像 `Artifacts/design/037-unit-roles/final/`（git 管理外）は 2026-12-25 にユーザーがOK
- [ ] T006 PlayMode 全件は 2026-12-25 に 116/119。失敗は既知の `TextModeTests` 2件と、クレジットの作者名（spec 036）を知らなかった `ScreenTextTests` 1件（テストに例外を足して 3/3）。残りはユーザーの通しプレイ
