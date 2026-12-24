# 計画（spec 033）

- 正本の表: `scripts/audio/gen_sounds.json`（名前・方向・生成の長さ・仕上がりの長さ・指示文）。生成と加工の両方が読む。
- 生成: Codex CLI。1組5〜6個、同時に3組まで。保存は Codex のシェル側から行う（`node_repl` 側は通信できない）。生の音は `Artifacts/audio/033-new-sounds/raw/<組>/`。
- 加工: `scripts/audio/process_gen_sounds.py`（標準ライブラリだけ）。モノラル化 → 頭の切り詰め → 長さ → 末尾のフェード → 大きさ合わせ。リール回転は終わりと始まりを重ねて継ぎ目を消す。出力は `Audio/Se/gen_*.wav`。同じスクリプトの `--check` が AC-002。
- 組み込み: `Editor/Setup/SoundSetup.cs` の表と、カタログだけを更新するメニュー。`gen_reel_spin` は継ぎ目を守るため PCM。Runtime は変えない。
- テスト: EditMode に、カタログの割り当て（AC-001）を足す。
- リスク: 生成音の大きさと頭の遅れのばらつき → 加工でそろえる。音の良し悪しは測れない → ユーザーが聴く（AC-004）。Setup の再実行でシーンが変わる → カタログだけのメニューで避ける。
