using System;
using UnitySlotTower.Core.Data;
using UnitySlotTower.Core.Economy;
using UnitySlotTower.Core.Run;
using UnitySlotTower.Core.Simulation;
using UnitySlotTower.Core.Slot;

namespace UnitySlotTower.Core.Battle
{
    public enum WavePhase
    {
        /// <summary>開始の演出（FR-019、plan 17.2）。戦闘の時間は進まない（操作の拒否は Runtime）。</summary>
        Intro,
        Fighting,
        /// <summary>このステージを終えた。</summary>
        Completed,
        GameOver,
    }

    /// <summary>
    /// 1つのステージの戦闘の進行（FR-010, FR-013〜016, FR-019、plan 17.2、spec 002 FR-101）。開始の演出 → 戦闘（1ウェーブ）→ 終了。
    /// ライフ・お金・強化は <see cref="RunState"/> を直接書き換え、戦闘（バー・コインの倍率を含む）・召喚・配置操作は
    /// このステージだけのもの（spec 002 FR-105・FR-106: 配置と効果は持ち越さない）。ステージ1では最初の1体が無料（FR-108）。
    /// 報酬はなく、最後のステージの終了でクリア。
    /// </summary>
    public sealed class BattleNodeRun
    {
        private int _collectedCoins;
        private int _collectedMoney;
        private int _fieldLife;
        private readonly int _introSteps;
        private int _introStepsLeft;
        private readonly bool _isFinal;

        /// <summary>見せ場の後に建物が崩れる演出の長さと、建物が道に落ちてマップが変わるまでの長さ（秒、spec 031 FR-002）。</summary>
        public const double CollapseSeconds = 1.6;
        public const double CollapseImpactSeconds = 0.7;

        /// <summary>
        /// ステージの戦闘（spec 002 FR-101、T607）。報酬はなく、<paramref name="isFinal"/>（最後のステージ）を終えたときだけクリア。
        /// </summary>
        /// <param name="map">このステージのマップ（<see cref="StageDefinition.MapId"/>）。</param>
        /// <param name="waves">このステージのウェーブの進行（FR-102）。</param>
        /// <param name="collapsedMap">見せ場の後に変わるマップ（spec 031 FR-001）。変わらないなら null。</param>
        public BattleNodeRun(GameConfig config, UnitTable units, UnitRanges ranges, RunState state, StageDefinition stage,
            bool isFinal, BattleMap map, WaveProgress waves, IRandom random, BattleMap collapsedMap = null)
        {
            State = state ?? throw new ArgumentNullException(nameof(state));
            Stage = stage ?? throw new ArgumentNullException(nameof(stage));
            _isFinal = isFinal;
            Map = map ?? throw new ArgumentNullException(nameof(map));
            _introSteps = Math.Max(0, (int)Math.Round(config.IntroSeconds * SimulationClock.StepsPerSecond));
            _introStepsLeft = _introSteps;
            Phase = _introSteps > 0 ? WavePhase.Intro : WavePhase.Fighting;
            _fieldLife = state.Life;
            Field = new Battlefield(waves, ranges, _fieldLife, random,
                new SlotEffects(state.SlotRules, state.Rewards.SymbolRate))
            {
                EnemyHpRate = stage.EnemyHpRate,
                AirHpRate = stage.AirHpRate,
            };
            if (collapsedMap != null)
            {
                Field.CollapseSteps = (int)Math.Round(CollapseSeconds * SimulationClock.StepsPerSecond);
                Field.CollapseImpactSteps = (int)Math.Round(CollapseImpactSeconds * SimulationClock.StepsPerSecond);
                // 表示より先にマップを変える（戦闘と同じ寿命なので解除しない）。
                Field.MapCollapsed += () => Map.CollapseInto(collapsedMap);
                Field.SurvivesCollapse = path => collapsedMap.FindPath(path.Id) != null;
            }

            Summoner = new UnitSummoner(units, Wallet, config.DeployLimit, config.RetreatRefundRate,
                state.FreeSummons)
            {
                // ステージ1の見せ場が終わるまでキャラを置けない（spec 015 FR-006）。
                Lock = () => Field.IsShowcasePending,
                HasTile = unit => UnitPlacement.HasTile(Map, unit),
                // 報酬の待ち時間短縮（spec 019 FR-303）。
                CooldownRate = state.Rewards.CooldownRate,
            };
            Deployment = new UnitDeployment(Map, units, ranges, Summoner, Field, Upgrades);
            _startLife = state.Life;
            _startCoinsSpent = state.Coins.TotalSpent;
            _startCoinsAdded = state.Coins.TotalAdded;
            _startMoneySpent = state.Money.TotalSpent;
            _startMoneyAdded = state.Money.TotalAdded;
        }

        private readonly int _startLife;
        private readonly int _startCoinsSpent;
        private readonly int _startCoinsAdded;
        private readonly int _startMoneySpent;
        private readonly int _startMoneyAdded;

        /// <summary>このステージの出入り（勝利の帯の簡易リザルト、2026-12-09）。</summary>
        public StageSummary Summary => new StageSummary(
            State.Coins.TotalSpent - _startCoinsSpent, State.Coins.TotalAdded - _startCoinsAdded,
            State.Money.TotalSpent - _startMoneySpent, State.Money.TotalAdded - _startMoneyAdded,
            Math.Max(0, _startLife - State.Life), State.Life);

        /// <summary>このステージ。</summary>
        public StageDefinition Stage { get; }

        public WavePhase Phase { get; private set; }

        /// <summary>開始の演出の残りの秒数（表示用、spec 040 FR-005）。</summary>
        public double IntroSecondsLeft => (double)_introStepsLeft / SimulationClock.StepsPerSecond;

        /// <summary>開始の演出の進み具合（0 から 1、表示用）。演出がなければ 1。</summary>
        public double IntroProgress => _introSteps == 0 ? 1d : 1d - (double)_introStepsLeft / _introSteps;

        /// <summary>最後のステージを終えた（spec 002 FR-101）。</summary>
        public bool IsRunCleared => Phase == WavePhase.Completed && _isFinal;

        /// <summary>ゲーム1回分の状態（plan 16.2）。</summary>
        public RunState State { get; }

        /// <summary>召喚・強化・撤退の返還に使う所持金（<see cref="RunState.Money"/>）。</summary>
        public CoinWallet Wallet => State.Money;

        public UnitUpgrades Upgrades => State.Upgrades;

        /// <summary>
        /// 残りの敵の数（FR-009、AC-017）: まだ出ていない敵と、フィールドにいる（倒していない・ゴールしていない）敵の合計。
        /// </summary>
        public int RemainingEnemies => Field.RemainingEnemies;

        public BattleMap Map { get; }
        public Battlefield Field { get; }
        public UnitSummoner Summoner { get; }
        public UnitDeployment Deployment { get; }

        /// <summary>この戦闘マスを終えた（<see cref="WavePhase.Completed"/> か <see cref="WavePhase.GameOver"/>）。</summary>
        public event Action Ended;

        /// <summary>
        /// 揃った図柄の効果をこの戦闘にすぐ出す（FR-112、<see cref="Battlefield.ApplySlot"/>）。
        /// </summary>
        public void ApplySlot(SlotSymbol symbol, double rate = 1)
        {
            Field.ApplySlot(symbol, rate);
        }

        /// <summary>
        /// 時間を進める。開始の演出中は演出の残りだけを減らし、終わったら残りのステップで戦闘を進める（FR-019）。
        /// 撃破ドロップは落ちた時点でコイン／所持金に、ゴールに着いた敵の分はライフから引く（FR-013, FR-033）。
        /// 戦闘マスが終わったら残りのステップは捨てる。
        /// </summary>
        public void Advance(int steps)
        {
            var i = 0;
            for (; i < steps && Phase == WavePhase.Intro; i++)
            {
                if (--_introStepsLeft <= 0)
                {
                    Phase = WavePhase.Fighting;
                }
            }

            for (; i < steps && Phase == WavePhase.Fighting; i++)
            {
                Field.Advance(1);
                Summoner.Advance(1);
                CollectDrops();
                CollectLifeLoss();

                if (State.IsGameOver)
                {
                    Phase = WavePhase.GameOver;
                    Ended?.Invoke();
                }
                else if (Field.IsCleared)
                {
                    End();
                }
            }
        }

        /// <summary>
        /// 揃いのターン（spec 017 FR-001・D-08）: 戦闘中だけ、出目の効果の発動待ちを進める（<see cref="Battlefield.AdvanceEffectDelays"/>）。
        /// 効果で倒した敵のドロップを回収し、敵がいなくなって出現も終わっていればステージを終える。開始の演出の時間は進めない。
        /// </summary>
        public void AdvanceEffectDelays(int steps)
        {
            for (var i = 0; i < steps && Phase == WavePhase.Fighting; i++)
            {
                Field.AdvanceEffectDelays(1);
                CollectDrops();
                if (Field.IsCleared)
                {
                    End();
                }
            }
        }

        private void CollectDrops()
        {
            var coins = Field.DroppedCoins;
            if (coins > _collectedCoins)
            {
                State.Coins.Add(coins - _collectedCoins);
                _collectedCoins = coins;
            }

            var money = Field.DroppedMoney;
            if (money > _collectedMoney)
            {
                State.Money.Add(money - _collectedMoney);
                _collectedMoney = money;
            }
        }

        private void CollectLifeLoss()
        {
            if (Field.Life < _fieldLife)
            {
                State.LoseLife(_fieldLife - Field.Life);
                _fieldLife = Field.Life;
            }
        }

        /// <summary>ステージを終える。配置中の味方はストックにならない（spec 002 FR-106）。</summary>
        private void End()
        {
            Phase = WavePhase.Completed;
            Ended?.Invoke();
        }
    }

    /// <summary>1ステージの出入り: 使った・得たコイン（スロット）と所持金（召喚・強化・撤退の返還）、減ったライフと残りライフ。</summary>
    public readonly struct StageSummary
    {
        public StageSummary(int coinsSpent, int coinsGained, int moneySpent, int moneyGained, int lifeLost, int life)
        {
            CoinsSpent = coinsSpent;
            CoinsGained = coinsGained;
            MoneySpent = moneySpent;
            MoneyGained = moneyGained;
            LifeLost = lifeLost;
            Life = life;
        }

        public int CoinsSpent { get; }
        public int CoinsGained { get; }
        public int MoneySpent { get; }
        public int MoneyGained { get; }
        public int LifeLost { get; }
        public int Life { get; }
    }
}
