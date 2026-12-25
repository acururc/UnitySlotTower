# tasks 036

- [x] T001 (FR-002・FR-005) `CreditsScreen` と `TitleScreen` の選び直し — 検証: AC-003 → PlayMode `TitleFlowTests` 7/7（うち新規3、2026-12-25）
- [x] T002 (FR-001〜FR-004) フォント・印の絵・Setup・Title シーン — 検証: AC-001・AC-002 → AC-002 は `TitleFlowTests` で成功。AC-001 の画像は `Artifacts/design/036-credits/final/`（2026-12-25 ユーザーがOK）
- [x] T003 (D-01) 文字の検査の例外 — 検証: AC-004 → EditMode `TextAuditTests` 11/11（うち新規1）
- [x] T004 (FR-006) ライセンス本文の同梱 — 検証: AC-005 → 写す処理を入れた Windows ビルドは成功（errors 0、2026-12-25）。`Licenses/` の4ファイルは 2026-12-25 にユーザーが目視で確認
- [x] T005 素材の一覧・HANDOFF の更新、ハーネス → 8/8

着手前の PlayMode 全件（2026-12-25）: 113/115。失敗は `TextModeTests` の2件（文字あり版の重なり、既知）だけ。
