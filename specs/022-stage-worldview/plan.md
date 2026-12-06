# plan: 戦闘ステージと背景を世界観に合わせる（spec 022）

## 方針
- 舞台（見た目のひとそろい）を「ルック」と呼び、`stages.csv` の新しい列 `theme`（`city`・`facility`・`core`）でステージごとに選ぶ（FR-006）。
- ルックは ScriptableObject `StageLook`（Runtime/Battle）。中身: マスの色（地上・高台・通れない・格子線）、マスのモデル（地上・高台・出現地点・本拠地・通れないマスの飾りの配列・本拠地の上の物）、背景のプレハブ（マップの外の地面・遠景・ゆっくり動く物）、カメラの背景色。
- `BattleFieldView.Show(map, look)`: マップかルックが変わったら作り直す。ルックがない時は今のシリアライズ値（立方体）で描く（既存テストとの互換）。背景は "Backdrop" の下に置き、マップの中心に合わせる。
- 光（ライト）は変えない。HUD・スロット台の 3D も同じライトで照らすため。暗さはマテリアルの色、差し色のシアンは発光（emission）で出す。
- 素材（D-03）: マスの表面は ambientCG（CC0）の写真のテクスチャ（コンクリート・アスファルト・鉄板）を暗く色づけ。飾り・本拠地・出現地点は Kenney（CC0）の街・工業・宇宙のキットを暗い鋼の色に塗り替えて使い、足りない物（崩れたビルの遠景、シアンの光の帯、ゲート）は Editor のメニューで自作する。合う物がなければユーザーにログインが必要なサイトや Blender を相談する。
- 作り方は Setup メニュー `Tools/UnitySlotTower/Setup/Stage Looks (S022)`: マテリアル・プレハブ・`StageLook` アセットを作り、`BattleFieldView` につなぐ。何度実行しても同じ結果。
- 舞台ごとに作る（P-03）: 崩れた都市 → 画像でユーザー確認 → 機械の施設 → AI の中枢。

## 影響するファイル
- Core: `Core/Run/StageTable.cs`（`ThemeId`、`ThemeIds`）、`Core/Data/GameDataValidator.cs`（必要なら）、`Data/Tables/stages.csv`。
- Runtime: 新規 `Runtime/Battle/StageLook.cs`、`BattleFieldView.cs`（ルック・背景）、`BattleController.cs`（`Show(map, look)` に theme を渡す）。
- Editor: 新規 `Editor/Setup/StageLookSetup.cs`。`Game.unity`（Setup で保存）。
- アセット: `Art/Stage/<出所>/`、`Art/Stage/Looks/`（マテリアル・プレハブ・`StageLook`）。
- テスト: EditMode `StageTableTests`・`TableValidationTests`、PlayMode（ルックの切り替え）。
- 文書: `docs/ASSET_LICENSES.md`、`docs/DESIGN_ASSETS.md`（基準の更新があれば）。

## リスク
- Kenney の素材は明るいトゥーン調。暗い色に塗り替えても形が可愛すぎる時は、自作の箱組みに寄せる。
- 置くときの光が埋もれる（2026-12-04 の前例）。舞台ごとに弓（高台）・剣士（地上）の置く画面を撮って確かめる。
- 背景の物が多いと描画が重くなる。マップの外は少数の大きな物と1枚の地面にする。
- 金色の縁（spec 021）が暗い鋼の舞台と合わない可能性がある。範囲外なので気づいたらユーザーに伝えるだけ。

## 検証
- EditMode: `theme` 列の読み込みと不正値の拒否。
- PlayMode: 既存の全件、ルックの切り替えで例外がない。
- Editor 画像: 舞台ごとに first/battle_a、elite_a/battle_c〜e、boss_a と置く画面。
- ハーネス。

## マップの外（D-06）
- `FitCamera` の後に、ビューポートの四隅から地面（y=0）への光線で映る範囲を求め、その範囲のマップの外のマスに `StageLook` の外周の飾り（`outerModels`）を置く。マップの縁から1〜2マスは低い物（マスの幅の1倍まで）、奥（画面の上）だけ背の高い物も許す。手前（画面の下）は低い物だけ。
- 位置で選ぶので同じマップは毎回同じ見た目。映る範囲の先は、カメラの背景色（暗色）に溶ける地面の板で隠す。
