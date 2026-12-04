# plan: 強敵・ボスのマップを広げる

正本は [`spec.md`](spec.md)。

## 設計
- 検証器 `Core/Data/GameDataValidator.cs` の `MaxMapWidth`・`MaxMapHeight` を 12・6 にする（FR-401）。ほかのマップのデータは変えない。カメラ `BattleCameraFit` はマップの大きさから合わせるのでコードは変えず、テストに 12×6 を足す（FR-404）。
- マップ（S=出現口、E=本拠地、G=地上、H=高台、X=通行不可）。

`elite_a`（本拠地 (11,2)、上の道は上から、下の道は下から入る。中央の2行は高台で、上下の道を同じ弓で狙いにくい）
```
X ,H,G,G,G,G,H,G,G,G,G,G
S1,G,G,H,H,G,G,G,H,H,X,G
X ,H,H,H,X,H,H,H,H,H,X,E
X ,H,H,H,H,H,H,X,H,H,X,G
S2,G,G,H,H,G,G,G,H,H,X,G
X ,H,G,G,G,G,H,G,G,G,G,G
```
- g1: S1 (0,1)→(2,1)→(2,0)→(5,0)→(5,1)→(7,1)→(7,0)→(11,0)→(11,1)→E。g2: 上下を反転した形で S2 (0,4)→…→(11,5)→(11,3)→E。a1: S1→(1,1)→(1,2)→(11,2)。

`boss_a`（本拠地 (11,3)、上の道は上から、中の道は左から、下の道は下から入る）
```
S1,G,G,G,G,G,G,G,G,G,G,G
X ,H,H,H,H,H,H,X,H,H,X,G
X ,X,H,G,G,G,G,H,H,H,X,G
S2,G,G,G,H,H,G,G,G,G,G,E
X ,H,H,H,H,X,H,H,H,H,X,G
S3,G,G,G,G,G,G,G,G,G,G,G
```
- g1: 上の行→(11,0)→(11,2)→E。g2: S2 (0,3)→(3,3)→(3,2)→(6,2)→(6,3)→(10,3)→E。g3: 下の行→(11,5)→(11,4)→E。a1: S1→(2,0)→(2,1)→(10,1)→(10,3)→E。
- 本拠地の左上・左下（(10,1)・(10,2)・(10,4) など）は X にして、本拠地のすぐ横から全部の道の終わりを狙える高台を作らない（G-04）。
- `map_paths.csv` の `elite_a`・`boss_a` の行を作り直す（経路 id は今のまま）。`waves.csv` は `elite_a_g2` の行の出現口を S2 にするだけ（G-06）。

## 影響するファイル
- `Data/Tables/maps/elite_a.csv`・`boss_a.csv`・`map_paths.csv`・`waves.csv`
- `Core/Data/GameDataValidator.cs`（定数2つ）
- テスト: `BattleCameraFitTests`（12×6 を足す）、`BattleMapTests`（AC-402 を足す）、`StageThemeTests.Stage_4_Splits_One_Spawn_Into_Two_Roads`（spec 015 FR-030 の「出現口1つ」を G-05 で置き換え。分かれた2本の道と中ボスは残す）
- 文書: 001 spec D-71・plan 161/312/494 行の大きさの記述、spec 015 FR-030 に 020 で変更と注記

## リスク
- 道が長くなり（12→14〜17マス）、敵が同時に多く出る。難しさは通しのプレイで見る（001 T504）。
- マスが約83%の大きさになり、札・光・選択の見た目が小さくなる。画像で確かめる。
- PlayMode の撮影・流れのテストは自前の小さな表を使い、実マップの形に依らないので影響しない見込み（全件を流して確かめる）。
