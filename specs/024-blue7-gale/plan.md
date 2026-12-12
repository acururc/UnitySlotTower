# 024 計画

## 方針
- 新しい `Runtime/Battle/Blue7GaleEffect.cs` をバーの `BarPowerEffect`（spec 007）と同じ作りにする: 3D のフィールドの上のパーティクルを戦闘カメラで写す。時間は戦闘の時間（Time.deltaTime）。
  - 溜め（FR-001）: `cabinet.Aligned`（青7）から `BlueSped` まで（`BlueDelaySteps`、来なければ待ち＋0.5秒で止める）。盤面の左から右へ青い風の筋（伸ばした粒）を流し、味方の足元へ小さな風の粒が渦を巻いて集まる。
  - 竜巻（FR-001）: `BlueSped` で味方ごとに、渦を巻いて昇る風の筋、縦長の風の柱、足元に広がる輪。揺れは入れない（範囲外）。
  - 効果中（FR-002）: `Effects.IsSpeedUp` の間、生きている味方の足元に平らな渦（自作の絵、回る）を毎フレーム置き、ときどき風の筋が昇る。`UnitAttacked` で味方から攻撃した敵の向きへ残像の筋を出す。切れたら渦を消す。
- 渦の絵は `MagicCircleTextures` に螺旋（`Spiral`）を足して描く（`Blue7 Swirl`、自作）。ほかは Kenney の既存の絵（circle_05・spark_04・smoke_04）を流用。
- `Editor/Setup/Blue7GaleEffectSetup.cs`（`Build Blue7 Gale Effect (spec 024)`）が Game シーンに作る（バーの Setup にならう、何度でも同じ）。
- FR-004: `SlotBoardEffect.Play` で青7も返す（矢印を出さない）。`ReelSweepEffect` の青7の筋の色を青〜水色にする。
- FR-005: Kenney Digital Audio の `zapThreeToneUp.ogg` を `Audio/Se/digital_zapThreeToneUp.ogg` に置き、`SoundSetup` の表を差し替えて `SoundCatalog` を作り直す。
- 区切り線（HANDOFF の残りの気づき）は `HelpRebuildSetup` の線を 3px にした（spec 外の小修正）。

## 影響
Runtime: Blue7GaleEffect（新規）、SlotBoardEffect、ReelSweepEffect。Editor: Blue7GaleEffectSetup（新規）、MagicCircleTextures、SoundSetup、HelpRebuildSetup。シーン Game（Setup で）。テスト: PlayMode `SlotCabinetEffectTests` に青7のテスト、`ScreenCaptureTests` に青7の3枚。

## リスク
- 揃いのターン（spec 017）中は戦闘が止まるが Time.deltaTime は進む: 溜めは実時間で進めてよい（バーと同じ）。
- 盤面の端の計算は `fieldView.PositionToWorld` とマップの幅・高さで行う。
