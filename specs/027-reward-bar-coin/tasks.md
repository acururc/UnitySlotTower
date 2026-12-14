# タスク: 3択の候補にバーとコイン

- [x] T001 (FR-001) `run_rewards.csv` に `bar_up`・`coin_up` を足し、EditMode `RunRewardsTests` の実データの期待値を7図柄にする — 検証: EditMode `RunRewardsTests` 13/13、`WavePatternTests` 8/8（2026-12-14）
- [x] T002 (FR-002) PlayMode `RewardChoiceTests` に `Bar_And_Coin_Cards_Show_Art_And_Share` を足す — 検証: PlayMode `RewardChoiceTests` 5/5 を2回、ハーネス 8/8（2026-12-14）。既存の `Keyboard_Selects_And_Confirms_A_Card` は最初に3回続けて失敗した（StageIndex 1 のまま）。CSV を元に戻しても失敗したので、今回の変更が原因ではない。途中の確認を足して流し直すと、その後の3回はすべて成功。原因はまだ分かっていない（不安定なテストとして様子を見る）
- [ ] T003 (AC-002) 3択の画面にバー・コインの札が出た Editor 画像を撮り、ユーザーが確認する — 画像 `C:\Users\PC_User\Documents\UnitySlotTower\Artifacts\Automation\Editor\reward-027.png`（白7 9%▶15%、バー 16%▶21%（1段取った状態）、コイン 6%▶12%）。ユーザーの確認待ち
