using System;
using System.Collections.Generic;
using UnitySlotTower.Core.Battle;
using UnitySlotTower.Core.Data;
using UnitySlotTower.Core.Slot;

namespace UnitySlotTower.Core.Run
{
    /// <summary>ステージクリアの報酬の種類（spec 019 G-03）。</summary>
    public enum RunRewardKind
    {
        /// <summary>図柄1種の効果を強くする（その周の間）。</summary>
        Symbol,

        /// <summary>1職の強化を1段無料で上げる。</summary>
        Upgrade,

        /// <summary>1職の召喚の待ち時間を短くする（その周の間）。</summary>
        Cooldown,

        /// <summary>スロットのコインを足す。</summary>
        Coins,

        /// <summary>所持金を足す。</summary>
        Money,
    }

    /// <summary>報酬の候補1つ（run_rewards.csv の1行）。</summary>
    public sealed class RunReward
    {
        public RunReward(string id, RunRewardKind kind, string target, double amount, int max)
        {
            Id = id;
            Kind = kind;
            Target = target;
            Amount = amount;
            Max = max;
        }

        public string Id { get; }
        public RunRewardKind Kind { get; }

        /// <summary>図柄の id（symbol）か職の id（upgrade・cooldown）。コイン・所持金は空。</summary>
        public string Target { get; }

        /// <summary>図柄: 1段で初期値に足す割合。待ち時間: 1回で縮める割合。強化: 使わない。コイン・所持金: 足す数。</summary>
        public double Amount { get; }

        /// <summary>1周で取れる回数（0 なら上限なし）。強化は最大段で止まる。</summary>
        public int Max { get; }

        /// <summary>symbol のときの図柄。</summary>
        public SlotSymbol Symbol => (SlotSymbol)Array.IndexOf(SlotSymbols.Ids, Target);

        /// <summary>日本語モードの文言の id（ui_texts.csv、<c>{0}</c> に <see cref="DisplayValue"/> が入る）。</summary>
        public string TextId
        {
            get
            {
                switch (Kind)
                {
                    case RunRewardKind.Symbol: return "reward_symbol_" + Target;
                    case RunRewardKind.Upgrade: return "reward_upgrade_" + Target;
                    case RunRewardKind.Cooldown: return "reward_cooldown_" + Target;
                    case RunRewardKind.Coins: return "reward_coins";
                    default: return "reward_money";
                }
            }
        }

        /// <summary>札に出す数: 図柄・待ち時間は割合（%）、強化は1、コイン・所持金は量。</summary>
        public int DisplayValue =>
            Kind == RunRewardKind.Symbol || Kind == RunRewardKind.Cooldown ? (int)Math.Round(Amount * 100)
            : Kind == RunRewardKind.Upgrade ? 1
            : (int)Math.Round(Amount);
    }

    /// <summary>報酬の候補の表（spec 019 plan、run_rewards.csv）。</summary>
    public sealed class RunRewardTable
    {
        public const string FileName = "run_rewards.csv";

        public static readonly string[] KindIds = { "symbol", "upgrade", "cooldown", "coins", "money" };

        private readonly List<RunReward> _all = new List<RunReward>();
        private readonly Dictionary<string, RunReward> _byId = new Dictionary<string, RunReward>();

        /// <summary>候補のない表（報酬の3択を出さない）。</summary>
        public static RunRewardTable Empty { get; } = new RunRewardTable();

        public IReadOnlyList<RunReward> All => _all;

        public RunReward Get(string id) => _byId[id];

        public static RunRewardTable Load(CsvTable table, UnitTable units)
        {
            var rewards = new RunRewardTable();
            foreach (var row in table.Rows)
            {
                var id = row.Get("id");
                if (string.IsNullOrEmpty(id) || rewards._byId.ContainsKey(id))
                {
                    throw row.Error("id", $"報酬の id '{id}' が空か重複している");
                }

                var kindIndex = Array.IndexOf(KindIds, row.Get("kind"));
                if (kindIndex < 0)
                {
                    throw row.Error("kind", $"未知の報酬の種類 '{row.Get("kind")}'");
                }

                var kind = (RunRewardKind)kindIndex;
                var target = row.Get("target");
                switch (kind)
                {
                    case RunRewardKind.Symbol:
                        SlotSymbols.Parse(row, "target");
                        break;
                    case RunRewardKind.Upgrade:
                    case RunRewardKind.Cooldown:
                        if (!units.Contains(target))
                        {
                            throw row.Error("target", $"味方 '{target}' がない");
                        }

                        break;
                }

                var amount = row.GetDouble("amount");
                if (amount < 0 || (kind == RunRewardKind.Cooldown && amount >= 1))
                {
                    throw row.Error("amount", $"量が範囲外: {amount}");
                }

                var max = row.GetInt("max");
                if (max < 0 || (kind == RunRewardKind.Cooldown && amount * max >= 1))
                {
                    throw row.Error("max", $"上限が範囲外: {max}");
                }

                var reward = new RunReward(id, kind, target, amount, max);
                rewards._all.Add(reward);
                rewards._byId.Add(id, reward);
            }

            return rewards;
        }
    }
}
