# 017 計画

## 流れ（1回のスピン）
1. リールが止まる（`SlotCabinet.Settled`、揃いあり）→ **揃いのターン開始**（`BattleController`）。戦闘を止め、レバー・BET をロック。
2. **リールの段**: 揃ったラインごとに `reel_line_seconds` ずつ、`SlotCabinet.LineSwept(hit, index, power)` を通知 → `ReelSweepEffect` がそのラインの3マスを左→右へ出目の演出で走る。台の光（`SlotCabinetLights.Flash`）もここで光らせる。
3. **盤面の段**: リールの段が終わってから、今までどおり `Aligned` を `line_gap_seconds` ずつ通知（中段→上段→下段）→ 効果を Core へ渡し、盤面の演出（spec 003〜009）と光の玉（`SlotAlignEffect`）が始まる。
4. 戦闘を止めているあいだは Core の **出目の効果の待ちだけ** を進める（`BattleNodeRun.AdvanceEffectDelays`）。赤7の爆発・緑7の回復・凍結・毒・闘気・コインがこの時間で入る（D-08）。移動・攻撃・出現・効果の残り時間は進まない。
5. 揃いを全部通知し、Core の待ちが無くなってから `align_turn_tail_seconds`（爆発などの余韻）経ったらターン終了 → 戦闘再開・ロック解除。

「盤面の演出が終わったら」は、各演出の `IsPlaying` がバーの闘気のオーラのように効果中ずっと true のものがあるため使わず、「効果が入りきってから余韻の秒数」で判定する。

## 時間
- 筐体の段の時刻は今どおり `Time.timeAsDouble`（一時停止で止まり、倍速で速い）。ターンの余韻と Core の待ちも `Time.deltaTime` で進む（FR-008）。
- ヒットストップ中も、ターン中は待ちを進める（次のラインの爆発が遅れないように）。
- ターン中に戦闘が終わった（クリア・ゲームオーバー）・次のステージが始まったらターンを解く。

## 変更するファイル
- Core: `Battlefield.cs`（`AdvanceEffectDelays`、`HasPendingSlotEffects`）、`BattleNodeRun.cs`（同名、ドロップ回収とクリア判定）、`SlotRules.cs` と `slot_rules.csv`（`reel_line_seconds` 0.5・`align_turn_tail_seconds` 0.6、`line_gap_seconds` を 0.4→1.0 にして盤面の演出が順に見えるように）、テスト用の `SlotTestRules`。
- Runtime: `SlotCabinet.cs`（リールの段・`LineSwept`・`DisplayBet`）、`BattleController.cs`（ターン）、新規 `ReelSweepEffect.cs`（6種の演出、RawImage の粒を使い回す）、`SlotAlignEffect.cs`（図柄の光はリールの演出に任せ、玉だけ）、`SlotCabinetLights.cs`（賭け数の段階と揃いの強さ）。
- Editor: `SlotAlignEffectSetup.cs` に `ReelSweepEffect` を同じ層に足して素材（Kenney・Coin の png）をつなぐ処理を足し、Game シーンで実行する。
- テスト: EditMode（Core の待ちだけ進む）、PlayMode（ターン・ロック・順番・一時停止・賭け数の段階）。既存の揃い演出テストは順番の変更に合わせて直す。

## 演出（FR-005、仮の数値は Inspector で調整）
1ラインの演出は `reel_line_seconds` で左のマス→右のマスへ進む「先頭」を持ち、先頭が通ったマスの図柄を一瞬大きくする。粒の量・大きさ・明るさは賭け数で 1 / 1.5 / 2.2 倍。
- 赤7: 先頭から炎（flame/fire）が立ち上り、火の粉（spark）が舞い、通った跡が焦げ色（scorch）に残って消える。
- 青7: 先頭から氷の結晶（star）がマスを覆い、白い冷気（smoke）が流れ、最後に3マス全体が光って割れる粒が散る。
- 緑7: 先頭から光の粒（circle/star）が下から芽吹くように上がり、通ったマスに小さな魔法陣（Green7 Circle）が回る。
- 黄7: 先頭から毒の泡（circle）がぽこぽこ湧き、黄緑の霧（smoke）が漂う。
- バー: 先頭に沿って白い闘気（flame）が燃え上がり、魔法陣（Bar Circle）が光る。
- コイン: 先頭からコイン（Coin）が跳ね上がって回り、きらめき（Sparkle）が散る。
賭け数の段階（FR-006）: 普段の台の光の明るさ・揺れの速さを段階で上げ、賭け数3では窓の LED を光が流れる（追いかけ）。揃いの波の数と明るさも賭け数で増やす（FR-007）。

## リスク
- 既存の PlayMode テストの多くが「揃い→すぐ効果」「演出中も戦闘が進む」を前提にしている可能性 → 失敗を見て期待値を新しい流れに直す（仕様が変わったため）。
- 盤面の演出が戦闘の時間ではなく `Time.deltaTime` で動くことを前提にしている（ターン中も動く）。
- 1回の揃いで戦闘が止まる時間: 1ライン ≈ 0.5 + 1.0（待ち）+ 0.6 ≈ 2.1 秒、3ライン ≈ 1.5 + 2.0 + 1.0 + 0.6 ≈ 5 秒。遊んで秒数を詰める。

## 検証
spec の AC-001〜007 のとおり。EditMode/PlayMode テストは Unity の CLI ラッパーで実行し、件数と失敗を確かめる。見た目はユーザーが Editor で Play して確認する。
