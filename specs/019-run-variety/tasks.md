# 019 タスク

- [x] T001 (FR-302・FR-303) `run_rewards.csv` と `RunRewardTable`、検証器の行の検査 — 検証: EditMode（`RunRewardsTests`・`WavePatternTests.Broken_Reward_Row_Fails`）
- [x] T002 (FR-302) `RunRewards`（回数・上限）と `RunState.DrawRewards`（重複なし・上限除外・乱数固定） — 検証: EditMode
- [x] T003 (FR-303) 効き方: 図柄の倍率を `SlotEffects` へ、待ち時間の倍率を `UnitSummoner`（札のゲージも短縮後の長さ）へ、`UnitUpgrades.GrantLevel`、コイン・所持金 — 検証: EditMode
- [x] T004 (FR-307) `RunState` の記録とやり直しに報酬を載せる。パターンはステージごとに `ChoosePattern` が覚える — 検証: EditMode
- [x] T005 (FR-305・FR-306) `waves.csv` の `pattern` 列、`WaveSchedule.Load` のパターン指定、検証器のパターン検査（連番・空・15%・ステージ1は1つ） — 検証: EditMode
- [x] T006 (FR-305) ステージ2〜8に3パターン。2: 遠距離→空中と地上の道の入れ替え、3: 空中→地上の遠距離。spec 013・015 の特色を守るため、ステージ5は 2: 遠距離→近距離、3: 近距離→遠距離（空中は同じ）、ステージ7の 2 は近距離→空中と道の入れ替え。特色のテストはパターンごと — 検証: EditMode
- [x] T007 (FR-301・FR-304) `RewardChoiceScreen` と `RunController` の流れ、Setup `Reward Choice Screen (spec 019)`、`ui_texts.csv`（`Create Text Mode Font (T352)` で字を足した）。PlayMode は既定で3択を出さず乱数を先頭固定（`PlayModeTestSetup`）、`RewardChoiceTests` だけ3択を出す — 検証: PlayMode・ハーネス
- [ ] T008 (AC-304・AC-307) ユーザーが Editor で3択の画面と通しプレイ2周を確認 — 検証: ユーザー確認

検証の記録（2026-12-03）: T001〜T006 の後に EditMode 674/674 成功。T007 の後に EditMode 675/675、PlayMode 87件で成功86・スキップ1（撮影）・失敗0（札のラベルの既定 id を直す前の版。直した後は EditMode だけ再実行）、Console エラー0、ハーネス 8/8。
