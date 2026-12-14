using System;
using System.Collections.Generic;
using UnitySlotTower.Core.Slot;

namespace UnitySlotTower.Core.Run
{
    /// <summary>
    /// 1周で取った報酬の回数と、そこから出る倍率（spec 019 FR-302・FR-303）。図柄と待ち時間の倍率だけを持ち、
    /// 強化・コイン・所持金は <see cref="RunState.ApplyReward"/> がその場で反映する。
    /// </summary>
    public sealed class RunRewards
    {
        private readonly RunRewardTable _table;
        private readonly Dictionary<string, int> _taken = new Dictionary<string, int>();

        // 取ったことのある shift の札（id → 札、spec 028）。やり直しで回数が戻っても消さない（回数は _taken が持つ）。
        private readonly Dictionary<string, RunReward> _shifts = new Dictionary<string, RunReward>();

        public RunRewards(RunRewardTable table)
        {
            _table = table ?? throw new ArgumentNullException(nameof(table));
        }

        /// <summary>この周に取った回数。</summary>
        public int Taken(string rewardId) => _taken.TryGetValue(rewardId, out var count) ? count : 0;

        /// <summary>回数の上限に達したか（上限 0 は達しない）。</summary>
        public bool IsAtMax(RunReward reward) => reward.Max > 0 && Taken(reward.Id) >= reward.Max;

        internal void Take(RunReward reward)
        {
            if (IsAtMax(reward))
            {
                throw new InvalidOperationException($"報酬 '{reward.Id}' は上限に達している");
            }

            if (reward.IsConcreteShift)
            {
                _shifts[reward.Id] = reward;
            }

            _taken[reward.Id] = Taken(reward.Id) + 1;
        }

        /// <summary>図柄の主な数字に掛ける倍率: 1 + Σ(量 × 回数)。</summary>
        public double SymbolRate(SlotSymbol symbol)
        {
            var rate = 1d;
            foreach (var reward in _table.All)
            {
                if (reward.Kind == RunRewardKind.Symbol && reward.Symbol == symbol)
                {
                    rate += reward.Amount * Taken(reward.Id);
                }
            }

            return rate;
        }

        /// <summary>
        /// 図柄の抽選の重みに足す数: weight の Σ(量 × 回数)（spec 025 FR-001）と、shift の上げ +量・下げ −量（spec 028 FR-003）。負にもなる。
        /// </summary>
        public int WeightBonus(SlotSymbol symbol)
        {
            var bonus = 0;
            foreach (var reward in _table.All)
            {
                if (reward.Kind == RunRewardKind.Weight && reward.Symbol == symbol)
                {
                    bonus += (int)reward.Amount * Taken(reward.Id);
                }
            }

            foreach (var pair in _shifts)
            {
                var shift = pair.Value;
                var taken = Taken(pair.Key);
                if (taken == 0) continue;
                if (shift.Symbol == symbol) bonus += (int)shift.Amount * taken;
                if (shift.DownSymbol == symbol) bonus -= (int)shift.Amount * taken;
            }

            return bonus;
        }

        /// <summary>召喚の待ち時間に掛ける倍率: 1 - Σ(量 × 回数)。</summary>
        public double CooldownRate(string unitId)
        {
            var rate = 1d;
            foreach (var reward in _table.All)
            {
                if (reward.Kind == RunRewardKind.Cooldown && reward.Target == unitId)
                {
                    rate -= reward.Amount * Taken(reward.Id);
                }
            }

            return Math.Max(0, rate);
        }

        internal IReadOnlyDictionary<string, int> Snapshot() => new Dictionary<string, int>(_taken);

        internal void Restore(IReadOnlyDictionary<string, int> snapshot)
        {
            _taken.Clear();
            foreach (var pair in snapshot)
            {
                _taken[pair.Key] = pair.Value;
            }
        }
    }
}
