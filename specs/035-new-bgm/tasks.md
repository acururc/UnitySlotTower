# tasks 035

- [x] T001 (FR-001・FR-005) 5曲×2案の生成 — 検証: 個数と長さ → 10/10曲（2026-12-25、作り直しなし）
- [x] T002 (FR-002・FR-003) 加工スクリプト — 検証: `process_gen_bgm.py --check`（AC-002） → 10曲すべて合格。どの曲も4小節単位で繰り返す。長さは62〜95秒、-18.9 LUFS
- [x] T006 (D-03) 案C（荒廃）・案D（機械）を5曲ずつ追加 — 検証: 個数、`--check`、試聴ページ → 10曲追加、計20曲が合格（-19.7 LUFS）。途中で静かになる・止まるため `mid_boss_d` と `battle_late_d` を1回ずつ作り直し。作り直した `battle_late_d` に残った60秒の無音（約0.5秒）は4小節飛ばしてつないだ（元は raw の `*.first.wav`・`*.second.wav`）
- [x] T003 (FR-005・AC-003) 試聴ページ → `Artifacts/audio/035-new-bgm/index.html`（git 管理外）。ユーザーは選ばず全セットを使うと決めた（D-04）
- [x] T007 (D-05) セット E（チップチューン）の戦闘・ボス4曲 — 検証: `--check` → 計24曲が合格。作り直しなし
- [x] T004 (FR-004・FR-006・FR-008) 5セット×5曲の抽選と組み込み — 検証: AC-001 → EditMode 36/36、PlayMode `SoundEventTests` 4/4（2026-12-25）。ゲーム内での聞こえ方はユーザー未確認
- [x] T005 (FR-007) `junkala_stage_1`・`junkala_boss_fight` を削除し、ライセンス表を直した（2026-12-25 ユーザーの OK。GUID の参照なし）。`junkala_stage_select` と `Junkala-INFO.txt` はセット E で使うので残す
