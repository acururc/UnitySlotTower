using System;
using System.Collections.Generic;
using UnitySlotTower.Core.Battle;
using UnitySlotTower.Core.Data;
using UnitySlotTower.Core.Economy;
using UnitySlotTower.Core.Simulation;
using UnitySlotTower.Core.Slot;

namespace UnitySlotTower.Core.Run
{
    /// <summary>
    /// ゲーム1回分の状態（plan 16.2）。コイン（スロット用）と所持金（召喚・強化・撤退の返還）は別の財布で、
    /// ライフ・強化とともにステージをまたいで残る（spec 002 FR-105）。配置とスロットの効果はステージごとの
    /// <see cref="BattleNodeRun"/> が持つので持ち越さない。リトライでは作り直す（AC-004）。
    /// </summary>
    public sealed class RunState
    {
        /// <param name="slotRules">スロットの値。</param>
        /// <param name="rewardTable">ステージクリアの報酬の候補（spec 019）。null なら候補なし。</param>
        /// <param name="random">報酬の抽選と出現のパターンの選択に使う乱数（spec 019 G-06）。null なら固定のシード。</param>
        public RunState(GameConfig config, UnitUpgradeTable upgradeTable, SlotRules slotRules,
            RunRewardTable rewardTable = null, IRandom random = null)
        {
            SlotRules = slotRules ?? throw new ArgumentNullException(nameof(slotRules));
            Coins = new CoinWallet(config.InitialCoins);
            Money = new CoinWallet(config.InitialMoney);
            MaxLife = config.Life;
            Life = config.Life;
            Upgrades = new UnitUpgrades(upgradeTable, Money);
            _firstStageFreeSummons = config.FirstStageFreeSummons;
            RewardTable = rewardTable ?? RunRewardTable.Empty;
            Rewards = new RunRewards(RewardTable);
            _random = random ?? new SeededRandom(1);
        }

        private readonly IRandom _random;

        // ステージごとに選んだ出現のパターン（spec 019 FR-305・FR-307）。
        private readonly Dictionary<int, int> _patterns = new Dictionary<int, int>();

        /// <summary>報酬の候補。</summary>
        public RunRewardTable RewardTable { get; }

        /// <summary>この周に取った報酬（spec 019）。</summary>
        public RunRewards Rewards { get; }

        /// <summary>
        /// 図柄のいまの抽選の重み（shift の札の下げ側の下限に使う、spec 028 FR-002）。RunController がスロットの重みをつなぐ。
        /// null なら下限を見ない。
        /// </summary>
        public Func<SlotSymbol, int> SymbolWeight { get; set; }

        // 下げた後の重みの下限（spec 028 D4）。
        private const int MinShiftedWeight = 1;

        // shift の組を引き直す回数の上限（組が尽きたときに止める）。
        private const int ShiftAttempts = 64;

        /// <summary>
        /// 上限に達したものを除いた候補から、互いに違う報酬を最大 <paramref name="count"/> 個、乱数で選ぶ（spec 019 FR-302）。
        /// shift の雛形を引いたら、上げる図柄と下げる図柄を乱数で決めた札にする（同じ組は並べない、spec 028 FR-002）。
        /// </summary>
        public IReadOnlyList<RunReward> DrawRewards(int count)
        {
            var candidates = new List<RunReward>();
            foreach (var reward in RewardTable.All)
            {
                if (reward.Kind == RunRewardKind.Shift ? !Rewards.IsAtMax(reward) : CanTake(reward))
                {
                    candidates.Add(reward);
                }
            }

            var picked = new List<RunReward>(count);
            while (picked.Count < count && candidates.Count > 0)
            {
                var index = _random.NextInt(0, candidates.Count);
                var candidate = candidates[index];
                if (candidate.Kind == RunRewardKind.Shift)
                {
                    // 雛形は何枚でも札を作れるので残す。組が尽きたら外す。
                    var shift = DrawShift(candidate, picked);
                    if (shift != null)
                    {
                        picked.Add(shift);
                    }
                    else
                    {
                        candidates.RemoveAt(index);
                    }

                    continue;
                }

                picked.Add(candidate);
                candidates.RemoveAt(index);
            }

            return picked;
        }

        // 上げる図柄を全図柄から、下げる図柄を「上げ以外で、下げても下限以上で、この3択にまだない組」から、それぞれ均等に選ぶ。
        // 上げる図柄に下げられる相手がなければ上げる図柄を引き直す。
        private RunReward DrawShift(RunReward template, List<RunReward> picked)
        {
            var downs = new List<SlotSymbol>(SlotSymbols.Count);
            for (var attempt = 0; attempt < ShiftAttempts; attempt++)
            {
                var up = (SlotSymbol)_random.NextInt(0, SlotSymbols.Count);
                downs.Clear();
                for (var s = 0; s < SlotSymbols.Count; s++)
                {
                    var down = (SlotSymbol)s;
                    if (down != up && CanLower(down, template.Amount) && !IsPicked(picked, up, down))
                    {
                        downs.Add(down);
                    }
                }

                if (downs.Count > 0)
                {
                    return RunReward.Shift(template, up, downs[_random.NextInt(0, downs.Count)]);
                }
            }

            return null;
        }

        private static bool IsPicked(List<RunReward> picked, SlotSymbol up, SlotSymbol down)
        {
            foreach (var reward in picked)
            {
                if (reward.IsConcreteShift && reward.Symbol == up && reward.DownSymbol == down) return true;
            }

            return false;
        }

        private bool CanLower(SlotSymbol symbol, double amount) =>
            SymbolWeight == null || SymbolWeight(symbol) - (int)amount >= MinShiftedWeight;

        /// <summary>いま取れる報酬か（回数の上限、強化は最大段、shift は図柄の決まった札で下げ側が下限以上）。</summary>
        public bool CanTake(RunReward reward) =>
            !Rewards.IsAtMax(reward) &&
            (reward.Kind != RunRewardKind.Upgrade || Upgrades.NextCost(reward.Target) != null) &&
            (reward.Kind != RunRewardKind.Shift || (reward.IsConcreteShift && CanLower(reward.DownSymbol, reward.Amount)));

        /// <summary>報酬を取る（spec 019 FR-303）。取れない報酬なら例外。</summary>
        public void ApplyReward(RunReward reward)
        {
            if (reward == null)
            {
                throw new ArgumentNullException(nameof(reward));
            }

            if (!CanTake(reward))
            {
                throw new InvalidOperationException($"報酬 '{reward.Id}' は取れない");
            }

            switch (reward.Kind)
            {
                case RunRewardKind.Upgrade:
                    Upgrades.GrantLevel(reward.Target);
                    break;
                case RunRewardKind.Coins:
                    Coins.Add((int)Math.Round(reward.Amount));
                    break;
                case RunRewardKind.Money:
                    Money.Add((int)Math.Round(reward.Amount));
                    break;
            }

            Rewards.Take(reward);
        }

        /// <summary>
        /// いまのステージの出現のパターン（1 から <paramref name="patternCount"/>）。ステージごとに最初の1回だけ乱数で選び、
        /// やり直しでも同じパターンを返す（spec 019 FR-305・FR-307）。
        /// </summary>
        public int ChoosePattern(int patternCount)
        {
            if (patternCount < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(patternCount), patternCount, "パターンが1未満");
            }

            if (!_patterns.TryGetValue(StageIndex, out var pattern) || pattern > patternCount)
            {
                pattern = patternCount == 1 ? 1 : _random.NextInt(1, patternCount + 1);
                _patterns[StageIndex] = pattern;
            }

            return pattern;
        }

        /// <summary>スロットに賭けるコイン。</summary>
        public CoinWallet Coins { get; }

        /// <summary>召喚・強化に使い、撤退で返る所持金。</summary>
        public CoinWallet Money { get; }

        public int Life { get; private set; }
        public int MaxLife { get; }
        public UnitUpgrades Upgrades { get; }

        /// <summary>いまのステージ（1 から。spec 002 FR-101）。</summary>
        public int StageIndex { get; private set; } = 1;

        private readonly int _firstStageFreeSummons;

        /// <summary>このステージの開始時の無料の召喚の回数。ステージ1だけ game_config.csv の値、ほかは 0（spec 002 FR-108）。</summary>
        public int FreeSummons => StageIndex == 1 ? _firstStageFreeSummons : 0;

        /// <summary>次のステージへ進む。ライフ・コイン・所持金・強化はそのまま残る（FR-105）。</summary>
        public void AdvanceStage()
        {
            StageIndex++;
        }

        /// <summary>所持金が <paramref name="amount"/> より少なければ、そこまで補う（spec 031 FR-009）。</summary>
        public void EnsureMoney(int amount)
        {
            if (Money.Coins < amount)
            {
                Money.Add(amount - Money.Coins);
            }
        }

        private StageStart? _stageStart;

        // ステージ開始時の値（spec 010 FR-201）。
        private readonly struct StageStart
        {
            public readonly int Life;
            public readonly int Money;
            public readonly int Coins;
            public readonly IReadOnlyDictionary<string, int> Upgrades;
            public readonly IReadOnlyDictionary<string, int> Rewards;

            public StageStart(int life, int money, int coins, IReadOnlyDictionary<string, int> upgrades,
                IReadOnlyDictionary<string, int> rewards)
            {
                Life = life;
                Money = money;
                Coins = coins;
                Upgrades = upgrades;
                Rewards = rewards;
            }
        }

        /// <summary>
        /// いまのライフ・所持金・コイン・強化・報酬（spec 019 FR-307）を、このステージの開始時の値として記録する（spec 010 FR-201）。
        /// 出現のパターンはステージごとに <see cref="ChoosePattern"/> が覚えている。
        /// </summary>
        public void RecordStageStart()
        {
            _stageStart = new StageStart(Life, Money.Coins, Coins.Coins, Upgrades.Snapshot(), Rewards.Snapshot());
        }

        /// <summary>
        /// ライフ・所持金・コイン・強化を <see cref="RecordStageStart"/> の値に戻す。ステージ番号は変えない。何度戻しても同じ値。
        /// 記録がなければ例外。
        /// </summary>
        public void RestoreStageStart()
        {
            if (_stageStart == null)
            {
                throw new InvalidOperationException("ステージ開始時の値が記録されていない");
            }

            var start = _stageStart.Value;
            Life = start.Life;
            Money.Reset(start.Money);
            Coins.Reset(start.Coins);
            Upgrades.Restore(start.Upgrades);
            Rewards.Restore(start.Rewards);
        }

        /// <summary>スロットの値。戦闘マスごとの <see cref="SlotEffects"/> もこれで作る。</summary>
        public SlotRules SlotRules { get; }

        /// <summary>ライフが 0 になった（FR-013）。</summary>
        public bool IsGameOver => Life <= 0;

        /// <summary>ライフを減らす。0 より下にはならない。</summary>
        public void LoseLife(int amount)
        {
            if (amount < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(amount), amount, "ライフの減少が負");
            }

            Life = Math.Max(0, Life - amount);
        }
    }
}
