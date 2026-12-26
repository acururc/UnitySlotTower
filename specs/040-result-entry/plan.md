# 計画（spec 040）

- **画面の外からの入り（FR-005）**: Core の出現の時刻と道は変えない。`WaveProgress.CollectUpcoming` がこれから出る敵と残り秒を読むだけで返し、`BattleActorsView` が出現までの間、見た目だけの敵を外から出口のマスへ歩かせる。Core にまだいないので攻撃も効果も受けない。残り時間が足りないとき（全滅で次のウェーブが早まるなど）は早足で入る。ボスは対象外（FR-007）。
- **道（FR-004・FR-006）**: `BattleFieldView.BuildRoads` が、地上の道（なければ飛行の道）の最初の向きの反対へ、カメラに映らなくなるまで床を並べる。飾りはその列に置かない。出口のモデルは進む向きに合わせて回し、閉じた扉の板を外す（`StageLookSetup`）。外の地面はマスの上面のすぐ下まで上げて床を続いて見せる。屋上（`outerDrop`）は高さの差が舞台の意味なので地面を上げず、出口の先だけ渡り板を伸ばす。
- **目印（FR-003）**: `Blue7GaleEffect` が、味方の体の形（`BattleActorsView.TryGetBody`）を青い材質で描き足す（縁＝少し大きい裏面、残像＝向きの反対へ流れて薄れる写し）。物は作らない。
- **リザルト（FR-001）**: `StageSummaryView` を Setup `Stage Summary (spec 040)` で Game シーンに作る。`BattleIntroView` の帯の部分は消す。
- **ステージ6（FR-008・FR-009）**: `maps/battle_d.csv`・`map_paths.csv`・`waves.csv`。比較は `Run-PlaySim.ps1 -Filter stage6`（変更前: 弓 1500/3000/5000 でライフの減り 6.63/2.27/0.60）。
- リスク: 出口の先の床が HUD や奥の建物に隠れる、狭い画面の端で外の敵が見えない → 全8ステージの画像で確かめる。
