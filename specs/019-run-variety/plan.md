# 019 計画

要求は [spec.md](spec.md) の FR-301〜FR-307。

## 方針
- 報酬の状態は Core の `RunState` が持つ（`RunRewards`）。ステージ開始時の記録とやり直し（spec 010）に同じ形で載せる。
- 報酬の候補と数値は新しい CSV `run_rewards.csv`（`id,kind,target,amount,max`）。`kind` は `symbol` / `upgrade` / `cooldown` / `coins` / `money`。`GameDataValidator` で未知の kind・図柄・職、負の量をエラーにする。
- 抽選は Core の `RewardDraft.Draw(IRandom, RunState, count)`: 上限に達した候補（図柄・待ち時間は `max`、強化は最大段）を除き、重複なしで3つ。候補が3つ未満ならあるだけ。
- 効き方:
  - 図柄: `SlotEffects` の作成時に図柄ごとの倍率 `1 + amount × 段` を渡し、主な数字（`RedHpRate`・`BlueStopSeconds`・`GreenHealRate`・`YellowHpRate`・`BarAttackStep`・`CoinStep`）に掛ける。遅延・演出の秒数は変えない。
  - 待ち時間: `UnitSummoner` が職ごとの倍率 `1 - amount × 回数` を待ち時間に掛ける。
  - 強化: `UnitUpgrades` にお金を払わずに1段上げる `GrantLevel`。配置中の個体へは `Battlefield.ApplyUpgrade` と同じ道で反映（3択はステージの間なので配置はないが、同じ API を使う）。
  - コイン・所持金: `CoinWallet` に足す。
- 出現の揺れ: `waves.csv` に `pattern` 列（省略時 1）。`WaveSchedule.Load(..., pattern)` が該当パターンの行だけ読む。`WaveSchedule.PatternCount(table, stage)`。`stage_waves.csv` の始まりの時刻はパターン共通。ステージ開始時に `RunState` がパターンを乱数で選んで記録し、やり直しでは同じパターンを使う。
- 検証器: ステージごとにパターンが 1..N の連番であること、空のパターンがないこと、パターン間の「HP×数×ステージ倍率」の合計と「life_damage×数」の合計の差が 15% 以内であること（FR-306）。
- 画面: Runtime に `RewardChoiceScreen`（UGUI の3枚の札、アイコン＋日本語モードの文字、クリックと左右＋Enter）。Setup メニューで Game シーンに作る。`RunController.OnStageCompleted` で、最後のステージでなければ3択を出し、選ばれたら `RunState.ApplyReward` → `AdvanceStage` → `BeginStage`。
- 乱数: `RunState` に `IRandom` を渡す（Runtime は時刻のシード、テストは固定）。報酬の抽選とパターンの選択に使う。

## 影響するファイル
- Core: `Run/RunState.cs`、新規 `Run/RunRewards.cs`・`Run/RewardDraft.cs`・`Run/RunRewardTable.cs`、`Battle/SlotEffects.cs`、`Battle/UnitSummoner.cs`、`Battle/UnitUpgrades.cs`、`Battle/WaveSchedule.cs`、`Battle/BattleNodeRun.cs`、`Data/GameDataValidator.cs`
- Runtime: `Flow/RunController.cs`、`Battle/BattleController.cs`（パターンと報酬を戦闘に渡す）、新規 `Flow/RewardChoiceScreen.cs`
- Editor: Setup メニュー（3択の画面を作る）
- Data: 新規 `run_rewards.csv`、`waves.csv`（pattern 列と2〜3パターン）、`ui_texts.csv`（日本語モードの文字）
- Tests: EditMode（抽選・効き方・やり直し・パターン・検証器・実データ）、PlayMode（3択の流れ）

## リスク
- `waves.csv` のパターンを増やすと実データを読むテスト（`TablePaths`）の期待値が変わる。既存のパターン1は今の行のまま残す。
- 道が地上1本のマップ（battle_a・battle_c）はルートを変えられない。主役の敵（地上・空中・重装の比）で変える。
- 3択の画面の見た目は仮（デザイナーに任せる）。置き場所と動きを先に決める。

## 3択の再開（2026-12-13、G-11）
- 候補: `run_rewards.csv` を赤7・青7・緑7・黄7・白7の `*_up` の5行だけにする（FR-302）。`RunState` の他の種類の仕組みは残す（範囲外）。抽選・効き方・やり直しは既存の `DrawRewards`・`ApplyReward`・`SlotEffects` のまま。
- 画面: 保留で消した `RewardChoiceScreen`・`RewardChoiceSetup`・`RewardChoiceTests` を git（eea1d99^）から戻し、札を「図柄の絵＋段の印（いま→後）」にする（FR-304）。図柄の絵は `Art/Icons/Symbols/<id>.png`（Setup で図柄の順に割り当て）。数字・文言（`TextModeLabel`・`ui_texts.csv`）は使わない。段の印は丸の Image を「いま」2つ・三角・「後」2つ並べ、取った段を明るく、空きを暗くする。
- 流れ: `RunController` に `rewardScreen`・`SkipRewardChoice`・`RewardChoiceCount` を戻し、ステージ1〜7のクリアで3択（FR-301）。PlayMode は既定で `SkipRewardChoice = true`、`RewardChoiceTests` だけ出す。
- リスク: 実データの候補が変わるので、`RunRewardTable` の `TextId`/`DisplayValue` は戻さない。Setup はシーンを作り直す（fileID の差分）。
