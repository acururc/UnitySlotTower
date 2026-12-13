# タスク: 一時停止中の画面（spec 026）

- [x] T001 (FR-001〜FR-005・FR-007) `PauseScreen`（出し分け・再開・キーボード）と Setup `Pause Screen (spec 026)`（暗幕・板・再開ボタン・ヘルプ／ホーム／音量の移動）— 検証: コンパイル・Setup 実行・ハーネス — 結果: 2026-12-13 コンパイルエラー0、Setup で帯のホーム・ヘルプと音量を板へ移動（帯に残らない）、ハーネス 8/8
- [x] T002 (AC-001〜AC-003) `PauseScreenTests`（出る・再開・ヘルプから戻る・確認のいいえで戻る・帯にボタンがない・キーボード）と既存テスト — 検証: PlayMode 全件・EditMode — 結果: 2026-12-13 PlayMode 成功99・スキップ1（撮影）・失敗0（`PauseScreenTests` 4件、`HelpTests.Pause_Band_And_Quit_Confirmation` を板の中を見るよう変更）、EditMode 711/711
- [x] T004 (FR-009・D4) 見た目を案 C ネオンに（`Runtime/Ui/NeonFrame.cs`、Setup の見た目、半透明はリニア色空間の補正 `NeonFrame.LightAlpha`・`DarkAlpha`）— 検証: コンパイル・Setup・画像・関係テスト — 結果: 2026-12-13 コンパイルエラー0、`PauseScreenTests`・`HelpTests` 8/8、ハーネス 8/8
- [x] T003 (AC-004) 一時停止中の画面の Editor 画像をユーザーが確認 — 検証: Editor 画像 — 1回目（仮の見た目 `pause-026c.png`）は「ださい」で案 C に。結果: `Artifacts/Automation/Editor/pause/pause-026e.png` を 2026-12-13 ユーザー承認（「よい」）
