# plan 030

- 組み立て: `Editor/Setup/HelpRebuildSetup.cs` を見本の座標（1枚 528×704 の見本px = Portrait Root 1440×1920）で書き直す。メニューは `Build Help Pages (spec 016)` のまま。`Build Help Screen (T404)` を再実行したときも中身はここが作る。
- 絵: `Art/Ui/Help/`。元は `Artifacts/design/030-help/assets.js`（git 管理外。`build.js` の絵の関数を使い、キャラクター・背景・印を PNG にする）。図柄・札束・コイン・ハートはいまの絵を使う。
- 動く図: `HelpDemo`（変えない）。敵や弾は窓の中で現れて消える（端から滑り込まない）。
- `HelpScreen`: タブの明るい枠と下の丸をページに合わせる。ブロック 0 は「−」と薄い印。
- 文字あり版（開発停止中）: いまの文は残す。行の絵全体を上へ縮め、下に文を出す。画面名の文「ヘルプ」は見出しと一緒になくす。
- リスク: Game シーンだけを Setup で書き換える。PauseScreen・音・筐体には触らない。
