# tasks 030

- [x] T001 (FR-005) 絵を書き出して取り込む
- [x] T002 (FR-002〜FR-004) 枠・タブ・下の段と `HelpScreen`
- [x] T003 (FR-006〜FR-009) 5ページの行と動く図
- [x] T004 (AC-002〜AC-004) `HelpTests` に丸と、窓からはみ出さないことを足す。対象クラスとハーネスを流す
- [x] T005 (AC-001) 5ページの Editor 画像と連続コマ、批評役の確認と直し
- [x] T006 (AC-001) 画像をユーザーが承認

## 結果（2026-12-23）

- T004: PlayMode の HelpTests・TextModeTests・PauseScreenTests・ScreenTextTests・InputOnlyRunTests が 24/24、ハーネス 8/8。EditMode・PlayMode の全件は流していない。
- T005: 批評役の指摘8件を直した（お金の支払い、コイン図柄、中ボスの枠、重装の弾き、青7・バーの印、飛行の高さ、札とコインの行き先、再配置の印）。直したあとの批評役の再確認はしていない。画像は `Artifacts/design/030-help/final/`（git 管理外）。
- T006: 2026-12-23 にユーザーが画像を承認。
