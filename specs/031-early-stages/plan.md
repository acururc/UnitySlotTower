# plan 031

- マップの崩れ (FR-001〜FR-003): `stages.csv` の `collapse_map`。`Battlefield` が見せ場の赤7の爆発で崩れ始め（揃いのターンの間も進む）、96ステップ止まる（`CollapseSteps`）。42ステップ目に残りの群れを倒し、 `BattleMap.CollapseInto` で同じ実体を書き換える。やり直しは CSV から読み直すので戻る。
- 崩れの見た目: `StageCollapseEffect`（倒れる建物・土ぼこり・揺れ）、`BattleFieldView.Rebuild`（外側の列の残骸。置けるマスには何も載せない）。部品は `StageLook` の `collapseBuildings`・`collapsedBlockedPieces`。発動の順は `BattleController.ShowcaseHits` の並び（`SlotMachine` の決め打ちは渡した順に通知する）。手前の建物は高さ半分（下の道を隠さない）。
- ステージ2 (FR-004・FR-005): `waves.csv` と `map_paths.csv` の `battle_a_a1` だけ。
- ステージ3 (FR-006〜FR-009): `maps/roof_a.csv`、theme `rooftop`（`StageLook.outerDrop` で外を下げる）、`min_money`（`RunState.EnsureMoney`）、`SummonResult.NoTile`。`maps/battle_b.csv` は使わなくなったので削除。
- お金の縁 (FR-011・FR-012): `CoinFountainEffect.FrameExtent`。
- 見た目の作り直しは Setup `Assign Stage Maps` と `Stage Looks (S022)`。後者は既存プレハブも並びと丸めだけ変えて保存し直すので、中身を変えていないプレハブの差分は戻す。
