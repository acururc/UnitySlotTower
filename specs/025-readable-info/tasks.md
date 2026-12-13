# 025 tasks

方針: 報酬の種類に `weight`（図柄の抽選の重み +量）を足し、`run_rewards.csv` の5つの7を `weight,2,2` にする。`SlotMachine.WeightBonus` に `RunRewards.WeightBonus` をつなぎ（`SlotCabinet.WeightBonus`、`RunController` が設定）、割合は `SlotMachine.HitShare` で同じ重みから出す。表示は `RewardChoiceScreen`（% の前→後）と `OperationBarStatus`（`stageText`・`deployText`）。Setup は `Reward Choice Screen (spec 019)` と `Stage And Deploy Count (spec 025)`（spec 021 の配置の後に実行）。

- [x] T001 (FR-001) `RunRewardKind.Weight`・`RunRewards.WeightBonus`・`SlotMachine` の重みの足し分と `HitShare`、`run_rewards.csv` — 検証: EditMode — 結果: 2026-12-13 EditMode 711/711
- [x] T002 (FR-002) 札に % の前→後 — 検証: PlayMode・画像 — 結果: `RewardChoiceTests`（赤7 1段で 23%→29%、青7 14%→21%）成功
- [x] T003 (FR-003) 上端の帯にステージ `n/8` — 検証: PlayMode・画像 — 結果: `StageDeployCountTests` 成功
- [x] T004 (FR-004) 所持金のつまみの右に配置数 `n/8`、上限で赤 — 検証: PlayMode・画像 — 結果: `StageDeployCountTests` 成功。PlayMode 全体 成功95・スキップ1・失敗0、ハーネス 8/8
- [x] T005 (AC-004) 画像をユーザーが確認（2026-12-13 承認） — 撮影済み `Artifacts/Automation/Editor/s025/s025-reward.png`・`s025-hud.png`
