# tasks 028

- [x] T001 (FR-001〜FR-003、FR-005) Core とデータ: shift 札・重みの下限・コイン 3（抽選表の合計の決まりを 20→21） — EditMode 全件 714/714（2026-12-14）。実データの期待値を直した: `RunRewardsTests`（shift の新テスト4件）・`SlotMachineTests`（負の足し分）・`SlotPatternsTests`・`SlotSimulationTests`・`TableValidationTests`・`DataDrivenBehaviorTests`
- [x] T002 (FR-004) 札の画面（上げ・下げの絵と割合）と Setup `Reward Choice Screen (spec 019)` の再実行 — PlayMode `RewardChoiceTests` 5/5、全件 成功100・スキップ1・失敗0（2026-12-14）。途中で `PauseScreenTests` 2件と `RewardChoiceTests` のキーボードの1件が落ちた。原因はこの2クラスだけが `editorInputBehaviorInPlayMode` を設定せず、Editor のフォーカスしだいでテストのキーボードが届かないこと（HANDOFF にあった原因不明の失敗も同じ）。ほかのキーボードのテストと同じ設定を足して 9/9
- [x] T004 (FR-006) 見た目を案 A（見本 `Artifacts/design/reward-choice.html`、2026-12-14 ユーザーが A を選択）に: `RewardChoiceSetup` を金の枠の板・主役と代償・▲▼の印に作り直し、選んでいる札を `selectedLift` で浮かせる。Setup を再実行 — PlayMode `RewardChoiceTests`・`PauseScreenTests` 9/9、ハーネス 8/8（2026-12-14）
- [x] T005 (FR-006、D6) 割合の中央そろえ・図柄の色の光・下げる側の並び: `RewardChoiceSetup`・`RewardChoiceScreen`、Setup の再実行、`RewardChoiceTests` — PlayMode `RewardChoiceTests`・`PauseScreenTests` 9/9、ハーネス 8/8（2026-12-22）。全件は流していない
- [x] T003 (AC-003) 3択の画面の Editor 画像をユーザーが確認 — 最初の画像 `reward-028b.png` は「6つに見える・ダサい」で差し戻し（→ T004）。案 A の画像 `Artifacts/Automation/Editor/reward-028-a2.png` から3点を直した（→ T005）。`reward-028-b5.png`・`reward-028-b6.png` をユーザーが承認（2026-12-22「完了」）
