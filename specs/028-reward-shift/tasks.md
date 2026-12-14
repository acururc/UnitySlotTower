# tasks 028

- [x] T001 (FR-001〜FR-003、FR-005) Core とデータ: shift 札・重みの下限・コイン 3（抽選表の合計の決まりを 20→21） — EditMode 全件 714/714（2026-12-14）。実データの期待値を直した: `RunRewardsTests`（shift の新テスト4件）・`SlotMachineTests`（負の足し分）・`SlotPatternsTests`・`SlotSimulationTests`・`TableValidationTests`・`DataDrivenBehaviorTests`
- [x] T002 (FR-004) 札の画面（上げ・下げの絵と割合）と Setup `Reward Choice Screen (spec 019)` の再実行 — PlayMode `RewardChoiceTests` 5/5、全件 成功100・スキップ1・失敗0（2026-12-14）。途中で `PauseScreenTests` 2件と `RewardChoiceTests` のキーボードの1件が落ちた。原因はこの2クラスだけが `editorInputBehaviorInPlayMode` を設定せず、Editor のフォーカスしだいでテストのキーボードが届かないこと（HANDOFF にあった原因不明の失敗も同じ）。ほかのキーボードのテストと同じ設定を足して 9/9
- [ ] T003 (AC-003) 3択の画面の Editor 画像をユーザーが確認 — `Artifacts/Automation/Editor/reward-028b.png`（コイン 10%▶14% / 黄7 14%▶10%、バー 14%▶19% / コイン 10%▶5%、黄7 14%▶19% / 青7 19%▶14%。撮影のためステージ1の案内の矢印を隠した）承認待ち
