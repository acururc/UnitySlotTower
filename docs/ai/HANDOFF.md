# Resume state

## 現在の作業

更新: 2026-12-06 Asia/Tokyo / 状態: **spec 021 変更6 まで実装・検証済み（縁は仮の絵）。残りは T007（ユーザーの Play 確認）と縁の素材選び。**
- 正本: [`specs/021-battle-hud-layout/spec.md`](../../specs/021-battle-hud-layout/spec.md)（承認済み: 初版〜変更6、変更6 D-17〜D-19 は 2026-12-06 承認「先に仮の絵で作って」）、`plan.md`（変更4〜6 節）、`tasks.md`（T001〜T006・T008〜T021 完了）。
- ユーザーの確認（2026-12-06、3回目）: 体の角度は OK（もう少し斜めでも可）。床の黒い箱（向きの印）が靴に見える → 体の前面に戻した。コインの金色の幕・帯・粒・スタンプは「プログラム感でダサい・見づらい」→ 戦闘モニターの下・左・右を黄金の縁で囲い、倍率の段で広げる（変更6）。
- 変更6 の中身: `CoinFountainEffect.UpdateFrame` が Core の倍率から段（0〜4、coin_step 0.15・cap 1.5）を決め、下の中央（`frameFirstHalfWidth` 0.2）→下の辺→左右の下半分→左右の上まで伸ばす。噴水の金貨は縁の次に伸びる先（左右交互）へ吸い込まれ、`CoinGained` で敵が金色に1回光る。縁は `NodeBegan` で消え、クリックを通す。絵は `frameSprite`（空なら金貨の絵を Tiled で並べる仮の絵）。
- 縁の素材候補（CC0、opengameart は自動取得 403 のためライセンス未確認、ユーザーにブラウザで見てもらう）: Golden and Emerald Border / Ruby Gold UI Pack / Golden Border / RPG Frames Window Border Tiling-Textures / Card template 0。決まったら Sprite を取り込み `frameSprite` に入れ、太さ・色を調整。
- 検証（2026-12-06、変更6 後）: EditMode 691/691、PlayMode 成功88・スキップ1（撮影用）・失敗0、ハーネス 8/8。画像 `Artifacts/Automation/Editor/s021/`: `s021-v6-frame1.png`〜`frame4.png`（段ごとの縁）、`s021-v6-q-body.png`。
- 新しい Inspector の値はシーンに保存していない（既定値が使われる）。Play で確かめる前に保存済みの `Game.unity` を開き直す。
- 未撮影: battle_a/elite_a/boss_a の画像（変更3 から）。縦長のステージは別 spec（ユーザー回答）。
- Unity 自動操作は停止（Editor は開いたまま、Play も停止）。
- 次の操作: ユーザーが縁の素材を選ぶ・Play で縁の広がりと向きの印を確認 → 素材の取り込み・調整 → T007 を閉じて spec 021 を閉じる。
- 続く注意: Play 中の撮影は CLI 1回に1〜2秒かかるので短い演出は `Time.timeScale` を下げる（0.02 程度）。高解像度は `camera screenshot --super-size 3`。`Battlefield.AddUnit` は省略可能な引数があるので反射では `GetParameters()` の既定値で埋める。ステージ1の見せ場では `Battlefield.Advance` が止まるので効果の待ちは `AdvanceEffectDelays(steps)`。CLI の失敗時の出力は `*> file` で拾う。
- ブランチ: main に直接コミットして origin へ push。CSV は CRLF。PlayMode テストは `PlayModeTestSetup` が見せ場を飛ばす。ui_texts.csv に字を足したら `Create Text Mode Font (T352)` を再実行。

### 作業の注意
- テストの手順（ラッパーはリポジトリ直下から）: refresh → 約25秒 → code execute で `scriptCompilationFailed` と `isCompiling` を確認 → `tests --async` を1回 → 同じ job_id を前景のループで poll（[`UNITY_AUTOMATION.md`](UNITY_AUTOMATION.md) の Tests 節）。PlayMode 全件は約5分。`poll-test --wait` はすぐ返ることがあるので、ループに Start-Sleep を入れる。スクリプトは毎回 `$env:TEMP` などに作り直す。
- 入力のテストは SetUp で実機のマウス・キーボードを止める。SetUp が失敗すると TearDown が走らず Editor の Game ビューを触れなくなる（2026-11-27 に発生）。`PlayModeTestSetup` の OneTimeTearDown で戻すようにした。それでも触れなければ code execute で `InputSystem.devices` を見て `EnableDevice`・`Test Keyboard*` を `RemoveDevice`。
- PlayMode の実行中に Play を止めて打ち切ると、ジョブが `tests_running` のまま残り、Editor の再起動まで新しいテストを流せない。止めずに最後まで待つ。
- `editor refresh` はラッパーが「invalid JSON」で失敗扱いにするが、refresh 自体は効いている（CLI が JSON の前に文字を出すため）。ラッパーが失敗すると出力が捨てられる。原因を見るときは `.tools/unity-mcp/Scripts/python.exe -B scripts/unity/unity_mcp_runner.py ...` を直接呼ぶ。
- 実データを読むテスト（`TablePaths`）は数値の調整で落ちる。CSV を変えたら `Get("melee")` などの期待値を grep で探して一緒に直す。
- Bash で C# の `\n` を含む置換をするとバックスラッシュが崩れる。そういう置換は Edit ツールで行う。`node -e "..."` の中のバッククォートはシェルに展開されるので、node のコードは quoted heredoc でファイルに書いてから実行する。Git Bash の `sed -i` は CRLF を LF にするので `sed -i -b` を使う。
- Unity 操作中に PC が落ちた前例がある。操作は1回の呼び出しに詰め込まず分ける。
- Codex に任せるのは小さく閉じた作業だけ（T604・T605 の委任は失敗）。HANDOFF・tasks を触らせず、テストは数と中身を確かめる。
- シーンは Editor の Setup メニューで作り直す。Play を止めるとシーンが dirty になるので、Setup の前に保存済みシーンを開き直す。
- 撮影: `Tools/UnitySlotTower/Automation/Capture Screens (T359)` → `Artifacts/Automation/Editor/t359/<日時>/`。Game ビューは 1440×1920。

## 再開のしかた

この節の「現在の作業」だけを読み、記載されたspec・ソース・`git status`・テスト結果と照合する。段階移行・中断・AI切り替え時は `handoff` スキルで上の節を置き換える（追記しない）。
