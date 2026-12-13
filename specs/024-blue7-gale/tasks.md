# 024 タスク

- [x] T001 (FR-001, FR-002, FR-004) Runtime: `Blue7GaleEffect`、`SlotBoardEffect` で青7を出さない、`ReelSweepEffect` の青7を青い風の筋に — 検証: コンパイル成功
- [x] T002 (FR-001, FR-002, FR-005, FR-007) Editor: 渦の絵（`MagicCircleTextures.Blue7Swirl`）、`Build Blue7 Gale Effect (spec 024)`、音 `digital_zapThreeToneUp` と `SoundCatalog`（Title シーンの作り直しの差分は戻した）、ライセンスの記録、Game シーンに作成 — 検証: シーンに `Blue7 Gale Effect`、カタログの青7の GUID が新しい音
- [x] T003 (AC-002, AC-003) PlayMode `Aligning_Blue7_Plays_The_Gale_And_Speeds_Up_Attacks` — 検証: EditMode 706/706、PlayMode 成功89・スキップ1（撮影用）・失敗0、ハーネス 8/8（2026-12-13）。この後に粒の大きさ・数だけを上げた（テストは再実行していない）
- [x] T004 (AC-001) 画像 `Artifacts/Automation/Editor/t359/20261213-010850/`（gale-gust: 盤面の風の筋、gale-whirl: 竜巻と渦、gale-swirl: 足元の渦、help-symbols: 区切り線が7行すべてに出る）。音と強さはユーザーが画像で確認し、このまま完了と決定（2026-12-13）
