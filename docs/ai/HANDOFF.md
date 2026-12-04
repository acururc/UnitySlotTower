# Resume state

## 現在の作業

更新: 2026-12-05 Asia/Tokyo / 状態: **001 T505 を T504 後の時点で確認（2026-12-05）: EditMode 681/681、PlayMode 成功84・スキップ1・失敗0、ハーネス 8/8、ビルド成功（エラー0・警告1、183 MB）、起動画像 `Artifacts/Automation/Player/20261205-000930-991/`（タイトル）・`20261205-000945-519/`（Game）で正常。T505 は T502 の残りの後にもう一度行って閉じるため未完了のまま。Unity 自動操作は停止（8080 閉）。次の操作: ユーザーが選ぶ（3択の再設計 spec 019 の再開、キャラモデル到着後の T502 残り、など）。以下は直前の状態。**
- **spec 020（[`specs/020-wide-boss-maps/`](../../specs/020-wide-boss-maps/spec.md)、承認済み）を実装。ステージ8を遊んだユーザーの指摘「道が最後に1本にまとまり、弓を集めれば簡単」を受け、`elite_a`・`boss_a` を 12×6 にし、出現口ごとの道を本拠地のマスまで合流させない形にした（elite は出現口2つ）。EditMode 681/681、PlayMode 成功84・スキップ1・失敗0、ハーネス 8/8、画像 `Artifacts/Automation/Editor/s020/`。その前の 001 T504 でステージ8の hp 倍率 3.5→3.8・最終ボス max_hp 300→380 にした。お金・コインの流れと抽選表は「特にない」で現状のまま。ユーザーがステージ4・8を遊んで確認済み（2026-12-04「いいかんじ」）→ spec 020 完了、001 T504 完了。次の操作: 001 T505（Windows 開発ビルド・起動画像・EditMode/PlayMode 全件）。T502 の残り（記号・背景・パネル・ロゴ）はキャラモデル待ち、3択の再設計は保留中（spec 019）。Unity 自動操作は停止（8080 閉）。目標は「初見でも大半クリア、負けやすいのはボス戦だけ」。ほかの段の山谷の数字は、敵の総HPを `waves.csv`×`enemies.csv`×`stages.csv` から awk で集計して比べた（ボットで通しで遊ぶシミュレーションはまだ作っていない）。Unity 自動操作は停止（8080 閉）。**
- 以前の状態: **001 T502 の1段目（戦闘マップのマスを Kenney のモデル＋格子線に）と矢・弾のモデルを実装。モデル・背景は仮（キャラの世界観が決まったら AI が素材を探し直す）。**
- 直前の通しテストの指摘5件（強化ボタンの値段・強化音・3:4 ウィンドウ・撤退ボタン・揃いの音）はユーザー確認済み。019 T008 を閉じた。
- T502 の1段目: `BattleFieldView` にモデル欄（ground=`tile-dirt`、high=`tile` を縦 2.5 倍、spawn=`tile-spawn`、goal=`tile-end`＋塔3段を 0.6 倍、blocked=岩・木2種・水晶をマスの位置で選ぶ）。モデルは `Tile Models` の下、立方体は `Tiles` の下に描画だけ切って残す（クリック判定の Raycast と、テストのマス数の検査のため）。欄が空なら従来の立方体。本拠地の光りは塔ごと赤。Setup `Tools/UnitySlotTower/Setup/Stage Models (T502)`（`Editor/Setup/StageModelSetup.cs`）を実行してシーン保存済み。シーンの差分には TMP の自動縮小・カメラの viewport の値の揺れも入った（無害）。
- 格子線: モデルを使うときだけ、地上・高台のマスの縁に1枚のメッシュで細い線（`gridColor`・`gridLineWidth`、`Tile Models/Grid`）。ユーザーが案 (a) を選んだ。見やすさの基準と背景の扱いは `docs/DESIGN_ASSETS.md`「戦闘ステージを見やすくする基準」（AI 用。デザイナー向けの資料は作らない＝ユーザー指示）。
- 画像: `Artifacts/Automation/Editor/t502/map-*.png`（first・battle_a・battle_c・elite_a・boss_a、Play 中に `BattleActorsView` の Units・Enemies・Shots を非表示、`Time.timeScale = 0`、`Show(LoadMap(id))` して `camera screenshot`。隠さないとステージ1の見せ場の敵が写り込む）。見た目の確認は今後も画像で見せる（ユーザー指示 2026-12-04）。
- 検証: マスの差し替え時に EditMode 678/678、PlayMode 成功84・スキップ1・失敗0、ハーネス 8/8。格子線の後の画像で区切りが見えること、Console エラー0を確認。格子線の後も EditMode 678/678、PlayMode 成功84・スキップ1・失敗0。Unity 自動操作は停止（8080 閉、Editor は開いたまま）。
- 矢・弾（同日、ユーザーが選択）: `BattleActorsView` に `arrowModel`・`enemyShotModel`（大きさ 0.55・0.8、前後逆なら `shotModelYaw`=180）。空なら従来の箱・球。尾は向きのない親、モデルは子。Setup `Stage Models (T502)` がつなぐ（再実行・シーン保存済み）。敵の弾は桃色をやめモデルの色（敵の印は赤い尾）。画像 `Artifacts/Automation/Editor/t502/shots-1.png`・`shots-zoom.png`（Play 中に反射で `TakeShot`・`Fire` を呼び、`Elapsed` を半分にして `timeScale=0`、カメラを寄せて撮影）で矢じり・弾頭が進む向きを確認。EditMode 678/678、PlayMode 成功84・スキップ1・失敗0、Console エラー0、ハーネス 8/8。Unity 自動操作は停止（8080 閉）。`Time.timeScale` を Edit 中に書くと `TimeManager.asset` が新しい書式で書き換わるので戻した。
- **マスのモデルは外した（2026-12-04、ユーザー指示）**: 高台の緑のモデルで置けるマスの緑の光が見えず、光を水色にしても「まだ見にくい」。光は緑に戻し、`BattleFieldView` のモデル欄を空にして元の立方体に戻した（コード・格子線・Setup `Stage Models (T502)` は残す）。素材を当て直すときの注意は `docs/DESIGN_ASSETS.md`「戦闘ステージを見やすくする基準」。上の T502 1段目の記述はモデル適用時のもの。矢・弾のモデルはそのまま。画像 `Artifacts/Automation/Editor/t502/revert-high.png`（弓を選んだ所、立方体＋緑の光）。撮り方: Play 中に `SkipShowcase = true` → `ResultScreen.Retry`（非アクティブも探す）→ 約5秒後に `Time.timeScale = 0` → `Deployment.Select("archer")`。ハーネス 8/8。テストは色を見ないので未実行。
- 共通の記号の UI への差し替えは世界観が決まるまで待つ（2026-12-04 ユーザー回答、`docs/DESIGN_ASSETS.md`）。札の強化ボタンの三角は替えない。
- 矢・敵の弾のモデルはユーザー確認済み（2026-12-04）。
- T503 完了（2026-12-04、詳細は tasks.md）。CSV を一時的に書き換えて Play で確認し、元に戻した。Console エラー0、Unity 自動操作は停止（8080 閉）。Play で戦闘を進めるときの注意: `SkipShowcase = true` だと見せ場のウェーブ1（24体）が止まらず流れ込み、味方なしではすぐ負ける。スロットを試すなら見せ場ありで始め、`SlotCabinet` の `leverButton`（非公開）を反射で `onClick.Invoke()`。CLI の結果は約120字で折り返すので `Out-String` してから拾う。`code execute` ではローカル関数が使えない（`System.Func` を使う）。
- 次の操作: T502 の残り（記号・背景・パネル・ロゴ）はキャラモデルの到着待ち。それまでは T504 の調整・3択の再設計などから選ぶ。
- 以下は直前（T501）の状態。
- T501（2026-12-04）: kenney.nl は自動取得を 403 で拒むので、OpenGameArt の Kenney 本人の投稿から Tower Defense Kit（`Art/Stage/Kenney/`、FBX 18個）と Game Icons（`Art/Icons/Kenney/`、白 PNG 25枚）を取り込んだ。元の zip は `Artifacts/asset-src/`。ライセンスは `docs/ASSET_LICENSES.md`、マップの記号・ボタンへの当て方は `docs/DESIGN_ASSETS.md` の「企画側の素材の選定」。ゲームへの差し替えはまだ（T502）。味方・敵の代用は選ばない（ユーザー回答）。ライセンス文の行末の空白はハーネスが落とすので取り除いてある。
- ビルド（2026-12-04）: 成功（エラー0・警告1、48秒、183 MB）。起動画像 `Artifacts/Automation/Player/20261204-170114-057/`（タイトル、正常）。Unity 自動操作は停止（8080 閉）。ハーネス 8/8。素材は差し替えていないので、テストは EditMode・PlayMode とも流していない（コードの変更なし）。
- 次の操作: ユーザーのビルド版の感想を受けて `unit_upgrades.csv`・`waves.csv` を調整し T008 を閉じる。その後は T502（素材の差し替え）か3択の再設計。
- 以下は 2026-12-03 時点の spec 019 の状態。
- 正本: [`specs/019-run-variety/spec.md`](../../specs/019-run-variety/spec.md)（状態: 一部保留）、`plan.md`、`tasks.md`。
- 出現の揺れ: `waves.csv` の `pattern` 列でステージ2〜8に3パターン、`RunState.ChoosePattern` が毎周ランダムに選び、やり直しでは同じ。検証器が連番・空・強さの差 15% 以内・ステージ1は1つを検査。spec 013・015 の特色はパターンごとにテスト（`StageThemeTests`）。
- 3択の保留: 画面（`RewardChoiceScreen`）・Setup・PlayMode テスト・`reward_*` の文言・シーンの画面は削除し、`RunController` はクリア後すぐ次のステージへ。`RunState` の報酬（`DrawRewards`・`ApplyReward`・やり直し）、`Core/Run/RunRewards.cs`・`RunRewardTable.cs`、`run_rewards.csv`（コイン図柄の報酬はまだ入っている。G-09 で外す予定だった）、`SlotEffects`・`UnitSummoner` の倍率の口は残してある。再開するときは G-08（ゲームの絵＋前→後の数＋日本語モードの一文）を土台に spec を見直して承認を取り直す。
- 検証（3択の保留後、2026-12-03）: EditMode 674/674、PlayMode 成功84・スキップ1・失敗0、Console エラー0、ハーネス 8/8。Unity 自動操作は停止（8080 閉、Editor は開いたまま）。
- 2026-12-03 に直した不具合: 文字ありモードで札の強化ボタンの「強化」と値段が横に並んで値段が折り返していた（札の強化ボタン案Aの時から）。`CardUpgradeButtonSetup` で縦に積む形にし、Setup `Card Upgrade Button` を再実行、Editor の撮影で確認。
- 弓の強化後の強さは表からの見積もりだけ（段階2で雑魚を倒す時間 3秒→1.5秒、001 plan 445 行の目安はステージ2〜3で満たさない見込み）。
- T008 で聞くこと: (1) 弓の段階2で序盤が簡単すぎないか、(2) 周ごとに敵の出方が変わって置き方が変わるか。
- 札の強化ボタン（`Runtime/Battle/UnitUpgradeIcon.cs`）・二重三重の演出（`MultiHitLabel.cs`）はユーザー確認済み。配置キャンセルの × の大きさ・位置（offset 90,90）は仮。早見表の作り直しは Setup `Build Help Pages (spec 016)`。帯のボタンの字の下限は 30、ほかは 36（`TextReadability.cs`）。
- PlayMode テストは `PlayModeTestSetup` が `BattleController.SkipShowcase = true`・`RunController.RandomOverride = FirstChoiceRandom`（出現はパターン1）にする。音はまだ誰も聞いていない。PlayerPrefs の音量が初期値より優先される。
- 撮影メニュー（Capture Screens）は PlayMode テストとして走り、シーンが dirty だと保存ダイアログで止まる。Setup を再実行すると Inspector の調整値は初期値に戻る。ui_texts.csv に字を足したら `Create Text Mode Font (T352)` を再実行する（`TextModeAssetTests`）。文字ありの見た目は Play 中に code execute で `GameSession.SetTextMode(true)` にして撮る。
- 素材の方針: 個人・非商用。出典とライセンスは `docs/ASSET_LICENSES.md`。元素材は `Artifacts/audio-src/`（git 外）。
- ブランチ: main に直接コミットして origin へ push。CSV は CRLF（作業コピーは LF のものもある、autocrlf）。
- Unity 接続: `code execute` のコードは位置引数。ラッパーはリポジトリの直下から呼ぶ。メニューは `code execute 'return UnityEditor.EditorApplication.ExecuteMenuItem("<パス>");'`。Unity 操作の前に isPlaying を確認。`editor console` の種類は `--type error`。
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
