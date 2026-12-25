using System.Collections.Generic;
using UnitySlotTower.Core.Data;

namespace UnitySlotTower.Core.Battle
{
    /// <summary>強化で伸びるもの（spec 037 FR-006）。</summary>
    [System.Flags]
    public enum UpgradeGains
    {
        None = 0,
        Attack = 1,
        Speed = 2,
        Block = 4,
        Hp = 8,
        Buff = 16,
    }

    /// <summary>強化の1段階（plan 5章）。倍率は基本ステータスにかける。</summary>
    public sealed class UnitUpgradeLevel
    {
        /// <summary>表に行がない種類の段階1（倍率1）。</summary>
        public static readonly UnitUpgradeLevel Base = new UnitUpgradeLevel(1, 1, 1, 1, 1, 0);

        internal UnitUpgradeLevel(int level, double hpMult, double atkMult, double defMult, double buffMult, int cost,
            double attackSpeedMult = 1, int blockAdd = 0)
        {
            Level = level;
            HpMult = hpMult;
            AtkMult = atkMult;
            DefMult = defMult;
            BuffMult = buffMult;
            Cost = cost;
            AttackSpeedMult = attackSpeedMult;
            BlockAdd = blockAdd;
        }

        public int Level { get; }
        public double HpMult { get; }
        public double AtkMult { get; }
        public double DefMult { get; }

        /// <summary>バッファーの倍率（<see cref="UnitDefinition.BuffRate"/>）にかける倍率。ほかの役割では使わない。</summary>
        public double BuffMult { get; }

        /// <summary>1つ前の段階からこの段階へ上げる費用（コイン）。段階1では使わない。</summary>
        public int Cost { get; }

        /// <summary>攻撃の速さの倍率（spec 037）。青7の効果とは掛け合わさる。</summary>
        public double AttackSpeedMult { get; }

        /// <summary>止められる数に足す分（spec 037）。</summary>
        public int BlockAdd { get; }

        public int BlockOf(UnitDefinition unit) => unit.Block + BlockAdd;

        /// <summary>前の段からこの段へ上げると実際に伸びるもの（攻撃しない職の攻撃などは入らない）。</summary>
        public UpgradeGains GainsOver(UnitUpgradeLevel previous, UnitDefinition unit)
        {
            var gains = UpgradeGains.None;
            if (AtkOf(unit) > previous.AtkOf(unit)) gains |= UpgradeGains.Attack;
            if (unit.Atk > 0 && AttackSpeedMult > previous.AttackSpeedMult) gains |= UpgradeGains.Speed;
            if (BlockOf(unit) > previous.BlockOf(unit)) gains |= UpgradeGains.Block;
            if (MaxHpOf(unit) > previous.MaxHpOf(unit)) gains |= UpgradeGains.Hp;
            if (unit.Role == UnitRole.Buff && BuffRateOf(unit) > previous.BuffRateOf(unit)) gains |= UpgradeGains.Buff;
            return gains;
        }

        /// <summary>この段階の最大 HP（基本値に倍率をかけて四捨五入）。攻撃・防御も同じ。</summary>
        public int MaxHpOf(UnitDefinition unit) => Scale(unit.MaxHp, HpMult);

        public int AtkOf(UnitDefinition unit) => Scale(unit.Atk, AtkMult);

        public int DefOf(UnitDefinition unit) => Scale(unit.Def, DefMult);

        /// <summary>この段階のバッファーの倍率（四捨五入しない。攻撃力にかけた後で丸める）。</summary>
        public double BuffRateOf(UnitDefinition unit) => unit.BuffRate * BuffMult;

        private static int Scale(int value, double rate) =>
            (int)System.Math.Round(value * rate, System.MidpointRounding.AwayFromZero);
    }

    /// <summary>unit_upgrades.csv の種類×段階ごとの倍率と費用。</summary>
    public sealed class UnitUpgradeTable
    {
        public const string FileName = "unit_upgrades.csv";

        private readonly Dictionary<string, List<UnitUpgradeLevel>> _levels =
            new Dictionary<string, List<UnitUpgradeLevel>>();

        private UnitUpgradeTable()
        {
        }

        /// <summary>表に行がない種類は 1（強化できない）。</summary>
        public int MaxLevel(string unitId) => _levels.TryGetValue(unitId, out var levels) ? levels.Count : 1;

        /// <param name="level">1 〜 <see cref="MaxLevel"/>。</param>
        public UnitUpgradeLevel Get(string unitId, int level)
        {
            if (!_levels.TryGetValue(unitId, out var levels))
            {
                return UnitUpgradeLevel.Base;
            }

            return levels[level - 1];
        }

        /// <summary>種類ごとに段階1から抜けなく並んでいること（行の順は問わない）。</summary>
        public static UnitUpgradeTable Load(CsvTable table, UnitTable units)
        {
            var upgrades = new UnitUpgradeTable();
            var rows = new Dictionary<string, SortedDictionary<int, CsvRow>>();
            foreach (var row in table.Rows)
            {
                var id = row.Get("unit_id");
                if (!units.Contains(id))
                {
                    throw row.Error("unit_id", $"味方 '{id}' がない");
                }

                if (!rows.TryGetValue(id, out var byLevel))
                {
                    byLevel = new SortedDictionary<int, CsvRow>();
                    rows.Add(id, byLevel);
                }

                var level = row.GetInt("level");
                if (byLevel.ContainsKey(level))
                {
                    throw row.Error("level", $"味方 '{id}' の段階 {level} が重複している");
                }

                byLevel.Add(level, row);
            }

            foreach (var pair in rows)
            {
                var levels = new List<UnitUpgradeLevel>();
                foreach (var entry in pair.Value)
                {
                    if (entry.Key != levels.Count + 1)
                    {
                        throw entry.Value.Error("level", $"味方 '{pair.Key}' の段階 {levels.Count + 1} がない");
                    }

                    var row = entry.Value;
                    levels.Add(new UnitUpgradeLevel(entry.Key, row.GetDouble("hp_mult"), row.GetDouble("atk_mult"),
                        row.GetDouble("def_mult"), row.GetDouble("buff_mult"), row.GetInt("cost"),
                        row.Table.HasColumn("attack_speed_mult") ? row.GetDouble("attack_speed_mult") : 1,
                        row.Table.HasColumn("block_add") ? row.GetInt("block_add") : 0));
                }

                upgrades._levels.Add(pair.Key, levels);
            }

            return upgrades;
        }
    }
}
