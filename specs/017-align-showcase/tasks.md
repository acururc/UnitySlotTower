# 017 タスク

- [x] T001 (FR-001・D-08) Core: `Battlefield` / `BattleNodeRun` の `AdvanceEffectDelays` と `HasPendingSlotEffects`、ルール表に `reel_line_seconds`・`align_turn_tail_seconds` を足し `line_gap_seconds` を 1.0 に — 検証: EditMode 638/638 成功（新規 `AlignTurnDelayTests` 5件を含む、2026-11-29）
- [x] T002 (FR-003・FR-004) `SlotCabinet` のリールの段（`LineSwept`）→ 盤面の段（`Aligned`）、`DisplayBet` — 検証: PlayMode `AlignTurnTests.Three_Lines_...`（順番 reel0→reel-1→reel1→board0→board-1→board1）
- [x] T003 (FR-001・FR-002・FR-008) `BattleController` の揃いのターン — 検証: PlayMode `AlignTurnTests`（停止・ロック・ハズレで止めない・一時停止で止まる）
- [x] T004 (FR-005・FR-007) `ReelSweepEffect`（6種）と `SlotAlignEffect` の図柄の光の整理、`Build Reel Sweep Effect (017)` で Game シーンへ — 検証: PlayMode（再生回数・賭け数・粒の片付け・図柄の大きさが戻る）。見た目はユーザー確認待ち
- [x] T005 (FR-006・FR-007) `SlotCabinetLights` の賭け数の段階と揃いの強さ（揃いの光はリールの段で光る）— 検証: PlayMode `Cabinet_Lights_Step_Up_With_The_Bet`。見た目はユーザー確認待ち
- [x] T006 (FR-009・AC-007) 既存テスト（`SlotCabinetEffectTests`・`SlotDuringBattleTests`・`SoundEventTests`）を「ターン中はレバー不可・ターン後に戦闘が進む」に合わせて修正 — 検証: PlayMode 83件中 82 成功・0 失敗・1 スキップ（撮影用）、ハーネス 8/8 成功
- [x] T007 (AC-004・AC-005) ユーザーが Editor で Play して6種の演出と賭け数の違いを確認し、秒数・強さを調整 — 2026-11-29 2回目の確認でユーザーが「ぜんぶいい感じ」（玉は右側を上がり盤面の上で 0.3 秒溜めて盤面中央へ飛び込む形、揺れ・粒の落ちる率 0.2 も含む）
  - 2026-11-29 1回目の確認: テンポは良い。演出が弱い・出目ごとのタイプ感がない・右端で画面上へ視線を誘導したい（ユーザー）。→ `ReelSweepEffect` を作り直し: 光る粒は加算（`Art/VFX/UiAdditive.shader`）、走る間はリール窓を暗くし通った跡に出目の色の帯、通ったマスが燃え続ける（赤7 炎と煙・青7 凍って雪・緑7 光の柱・黄7 毒の泡としずく・バー 闘気と集中線・コイン 金貨の噴水と光の筋）、マスを通るたびリール窓が揺れる。各ラインの終わりに右端へ玉が溜まり、最後のラインで玉が弧を描いて戦闘モニターへ飛ぶ。検証: PlayMode 83件で成功82・スキップ1・失敗0（`OrbArrivedCount` を追加確認）、ハーネス 8/8。見た目は2回目の確認待ち
