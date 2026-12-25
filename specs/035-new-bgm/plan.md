# plan 035

- 生成: 指示文は `scripts/audio/gen_bgm.json`（5曲、案 a はピアノ中心・案 b はブラス中心）。3つ並行の Codex が `Artifacts/audio/035-new-bgm/raw/` に保存する。継ぎ目の分だけ長めに作る。
- 加工: `scripts/audio/process_gen_bgm.py`。頭の波形と最もよく合う位置を曲の終わり付近で探し（拍を合わせる）、そこを曲の頭に重ねてつなぐ。音の大きさは ffmpeg で測り、一定の倍率だけでそろえる。
- 組み込み: `BgmTrack` の末尾に `BattleLate`・`FinalBoss` を足し（保存済みの番号を変えない）、`BattleSound` がステージで選ぶ。`Audio/Bgm/gen_*.ogg` を `SoundSetup` の表で割り当て、`Sound Catalog Only (spec 033)` で更新する。
- 順番: 生成 → 測定・試聴ページ → ユーザーが案を選ぶ → 組み込み → テスト → ゲーム内で確認 → 古い3曲を消す。
