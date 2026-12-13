# 019 タスク

- [x] T001 (FR-302・FR-303) `run_rewards.csv` と `RunRewardTable`、検証器の行の検査 — 検証: EditMode（`RunRewardsTests`・`WavePatternTests.Broken_Reward_Row_Fails`）
- [x] T002 (FR-302) `RunRewards`（回数・上限）と `RunState.DrawRewards`（重複なし・上限除外・乱数固定） — 検証: EditMode
- [x] T003 (FR-303) 効き方: 図柄の倍率を `SlotEffects` へ、待ち時間の倍率を `UnitSummoner`（札のゲージも短縮後の長さ）へ、`UnitUpgrades.GrantLevel`、コイン・所持金 — 検証: EditMode
- [x] T004 (FR-307) `RunState` の記録とやり直しに報酬を載せる。パターンはステージごとに `ChoosePattern` が覚える — 検証: EditMode
- [x] T005 (FR-305・FR-306) `waves.csv` の `pattern` 列、`WaveSchedule.Load` のパターン指定、検証器のパターン検査（連番・空・15%・ステージ1は1つ） — 検証: EditMode
- [x] T006 (FR-305) ステージ2〜8に3パターン。2: 遠距離→空中と地上の道の入れ替え、3: 空中→地上の遠距離。spec 013・015 の特色を守るため、ステージ5は 2: 遠距離→近距離、3: 近距離→遠距離（空中は同じ）、ステージ7の 2 は近距離→空中と道の入れ替え。特色のテストはパターンごと — 検証: EditMode
- [x] T007 (FR-301・FR-304) `RewardChoiceScreen` と `RunController` の流れ、Setup `Reward Choice Screen (spec 019)`、`ui_texts.csv`（`Create Text Mode Font (T352)` で字を足した）。PlayMode は既定で3択を出さず乱数を先頭固定（`PlayModeTestSetup`）、`RewardChoiceTests` だけ3択を出す — 検証: PlayMode・ハーネス
- [x] T009 (G-10) 3択を保留: `RewardChoiceScreen`・Setup・`RewardChoiceTests`・`reward_*` の文言・シーンの画面を取り除き、`RunController` をすぐ次のステージへ進む形に戻す（Core の報酬は残す） — 検証: EditMode・PlayMode・ハーネス（2026-12-03: EditMode 674/674、PlayMode 成功84・スキップ1・失敗0、Console エラー0、ハーネス 8/8）
- [x] T008 (AC-307 の出現の揺れの部分) ユーザーが Editor で通しプレイして、出現のパターンで置き方が変わったかを確認 — 検証: ユーザー確認 — 結果: 2026-12-04 ビルド版の通しテストの指摘5件を直した版をユーザーが確認して了承（弓の序盤の易しさは「別に良い」）

検証の記録（2026-12-03）: T001〜T006 の後に EditMode 674/674 成功。T007 の後に EditMode 675/675、PlayMode 87件で成功86・スキップ1（撮影）・失敗0（札のラベルの既定 id を直す前の版。直した後は EditMode だけ再実行）、Console エラー0、ハーネス 8/8。

## 3択の再開（G-11、2026-12-13 承認）
- [x] T010 (FR-302・AC-302) `run_rewards.csv` を5種類の7の+1段だけにし、実データで「候補は5種類の7だけ・3つ未満ならその数」を EditMode で確かめる — 検証: EditMode — 結果: 2026-12-13 EditMode 709/709（`RunRewardsTests.Project_*` 3件を追加）
- [x] T011 (FR-301・FR-304) `RewardChoiceScreen`（図柄の絵と段の印）、`RunController` の流れ、Setup `Reward Choice Screen (spec 019)` を戻して作り直す — 検証: コンパイル・Setup 実行・ハーネス — 結果: 2026-12-13 コンパイルエラー0、Setup でシーンへ追加のみ（削除なし）、ハーネス 8/8
- [x] T012 (AC-301・AC-304) `RewardChoiceTests`（クリック・キーボード・段の印・ステージ8で出ない）と `PlayModeTestSetup` の既定 — 検証: PlayMode — 結果: 2026-12-13 PlayMode 成功93・スキップ1（撮影）・失敗0（`RewardChoiceTests` 4件）
- [ ] T013 (AC-304) 3択の画面の画像をユーザーが確認 — 検証: Editor 画像 — 撮影済み `Artifacts/Automation/Editor/reward/reward-choice.png`、ユーザーの確認待ち
- [ ] T014 (AC-307) 通しプレイ2周で選んだ図柄で賭け方が変わったかをユーザーが確認 — 検証: ユーザー確認
