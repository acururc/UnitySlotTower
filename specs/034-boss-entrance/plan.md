# plan 034

- 停止と時間: `BattleController.EnteringBoss`・`BossEntranceTime`。戦闘を進めた直後にボスを見つけたら始め、実時間で進める（倍速・配置中のスローに左右されない）。演出中に揃ったら揃いの効果は並んで進み、戦闘は両方が終わってから動く。
- 画面: `Runtime/Battle/BossEntranceView.cs`。`BattleIntroView` が実行時に作る（絵・光・重ね場所を渡すだけなので、シーンと Setup は変わらない）。時刻は `BattlePresentationTiming` の `Boss*`。
- 盤面: 道は `BattleFieldView.LightBossPath`・`EndBossPath`、体の大きさは `BattleActorsView.ShowEntrance`、縁は `ScreenEdgeFlash.SetWarning`。
- 護衛（FR-008）: `waves.csv` だけ。
- 検証: PlayMode `BossEntranceTests`、EditMode の `BossTests`・ウェーブ・データのクラス、ステージ4・8の連続画像。
