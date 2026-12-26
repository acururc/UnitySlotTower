using System;
using System.Collections.Generic;
using UnitySlotTower.Core.Battle;
using UnitySlotTower.Core.Data;

namespace UnitySlotTower.Core.Run
{
    /// <summary>ステージのウェーブの進み方（FR-102、plan 2.1）。</summary>
    public enum WaveMode
    {
        /// <summary>前のウェーブが全滅してから次が来る（ステージ1のチュートリアル）。</summary>
        Clear,

        /// <summary>決めた時刻か、全滅してからの間隔の早いほうで次が来る（E-24）。</summary>
        Timed,
    }

    /// <summary>stages.csv の1行。</summary>
    public sealed class StageDefinition
    {
        internal StageDefinition(int number, string mapId, WaveMode mode, string bossId, double enemyHpRate = 1,
            string themeId = StageTable.DefaultTheme, string collapseMapId = null, int minMoney = 0,
            double airHpRate = 1)
        {
            Number = number;
            MapId = mapId;
            Mode = mode;
            BossId = bossId;
            EnemyHpRate = enemyHpRate;
            ThemeId = themeId;
            CollapseMapId = collapseMapId;
            MinMoney = minMoney;
            AirHpRate = airHpRate;
        }

        /// <summary>1から始まるステージ番号。</summary>
        public int Number { get; }

        public string MapId { get; }
        public WaveMode Mode { get; }

        /// <summary>最後のウェーブに出るボスの敵 id（FR-104）。ボスのいないステージは null。</summary>
        public string BossId { get; }

        /// <summary>このステージの敵（ボスを含む）の HP の倍率（T617）。enemy_hp_rate 列がなければ 1。</summary>
        public double EnemyHpRate { get; }

        /// <summary>このステージの舞台（spec 022 FR-006、<see cref="StageTable.ThemeIds"/> のどれか）。theme 列がなければ city。</summary>
        public string ThemeId { get; }

        /// <summary>見せ場の後に建物が崩れて変わるマップ（spec 031 FR-001）。変わらないステージは null。</summary>
        public string CollapseMapId { get; }

        /// <summary>開始時の所持金がこれより少なければここまで補う（spec 031 FR-009）。0 なら補わない。</summary>
        public int MinMoney { get; }

        /// <summary>空中の敵の HP に、<see cref="EnemyHpRate"/> とは別に掛ける倍率（spec 039 FR-007）。air_hp_rate 列がなければ 1。</summary>
        public double AirHpRate { get; }

        /// <summary>この敵がこのステージで出るときの HP の倍率。</summary>
        public double HpRateOf(EnemyDefinition enemy) => enemy.IsAir ? EnemyHpRate * AirHpRate : EnemyHpRate;
    }

    /// <summary>ステージの表（FR-101〜FR-104、plan 2.1）。ステージ番号で引く。</summary>
    public sealed class StageTable
    {
        public const string FileName = "stages.csv";

        /// <summary>wave_mode 列の値（<see cref="WaveMode"/> の順）。</summary>
        public static readonly string[] ModeIds = { "clear", "timed" };

        /// <summary>boss 列でボスがいないことを表す値。</summary>
        public const string NoBoss = "none";

        /// <summary>敵の HP の倍率の列（T617、省略可）。</summary>
        public const string EnemyHpRateColumn = "enemy_hp_rate";

        /// <summary>舞台の列（spec 022、省略可）。</summary>
        public const string ThemeColumn = "theme";

        /// <summary>theme 列の値（spec 022 D-04: 崩れた都市・機械の施設・AI の中枢、spec 031 FR-007: ビルの屋上）。</summary>
        public static readonly string[] ThemeIds = { "city", "facility", "core", "rooftop" };

        /// <summary>見せ場の後のマップの列（spec 031、省略可）。変わらないなら <see cref="NoCollapse"/>。</summary>
        public const string CollapseMapColumn = "collapse_map";

        /// <summary>collapse_map 列でマップが変わらないことを表す値。</summary>
        public const string NoCollapse = "none";

        /// <summary>開始時の所持金の下限の列（spec 031、省略可）。</summary>
        public const string MinMoneyColumn = "min_money";

        /// <summary>空中の敵の HP の倍率の列（spec 039、省略可）。</summary>
        public const string AirHpRateColumn = "air_hp_rate";

        /// <summary>theme 列がないときの舞台。</summary>
        public const string DefaultTheme = "city";

        private readonly List<StageDefinition> _stages = new List<StageDefinition>();

        private StageTable()
        {
        }

        /// <summary>行の順。</summary>
        public IReadOnlyList<StageDefinition> Stages => _stages;

        public int Count => _stages.Count;

        public StageDefinition Get(int number)
        {
            foreach (var stage in _stages)
            {
                if (stage.Number == number)
                {
                    return stage;
                }
            }

            throw new KeyNotFoundException($"ステージ {number} がない");
        }

        /// <summary>そのマップを使うステージ。なければ null。</summary>
        public StageDefinition FindByMap(string mapId)
        {
            foreach (var stage in _stages)
            {
                if (stage.MapId == mapId)
                {
                    return stage;
                }
            }

            return null;
        }

        /// <summary>不正な行（番号の重複・1未満・未知の進み方）はファイル名・行・列つきの <see cref="CsvFormatException"/>。</summary>
        public static StageTable Load(CsvTable table)
        {
            var result = new StageTable();
            foreach (var row in table.Rows)
            {
                var number = row.GetInt("stage");
                if (number < 1)
                {
                    throw row.Error("stage", $"ステージは1以上: {number}");
                }

                foreach (var stage in result._stages)
                {
                    if (stage.Number == number)
                    {
                        throw row.Error("stage", $"ステージ {number} が重複している");
                    }
                }

                var modeIndex = Array.IndexOf(ModeIds, row.Get("wave_mode"));
                if (modeIndex < 0)
                {
                    throw row.Error("wave_mode", $"進み方は {string.Join("/", ModeIds)} のどれか: '{row.Get("wave_mode")}'");
                }

                var hpRate = table.HasColumn(EnemyHpRateColumn) ? row.GetDouble(EnemyHpRateColumn) : 1;
                if (!(hpRate > 0))
                {
                    throw row.Error(EnemyHpRateColumn, $"敵の HP の倍率は0より大きい: {hpRate}");
                }

                var theme = table.HasColumn(ThemeColumn) ? row.Get(ThemeColumn) : DefaultTheme;
                if (Array.IndexOf(ThemeIds, theme) < 0)
                {
                    throw row.Error(ThemeColumn, $"舞台は {string.Join("/", ThemeIds)} のどれか: '{theme}'");
                }

                var collapse = table.HasColumn(CollapseMapColumn) ? row.Get(CollapseMapColumn) : NoCollapse;
                var minMoney = table.HasColumn(MinMoneyColumn) ? row.GetInt(MinMoneyColumn) : 0;
                var airHpRate = table.HasColumn(AirHpRateColumn) ? row.GetDouble(AirHpRateColumn) : 1;
                if (!(airHpRate > 0))
                {
                    throw row.Error(AirHpRateColumn, $"空中の敵の HP の倍率は0より大きい: {airHpRate}");
                }

                var boss = row.Get("boss");
                result._stages.Add(new StageDefinition(number, row.Get("map_id"), (WaveMode)modeIndex,
                    boss == NoBoss ? null : boss, hpRate, theme,
                    collapse == NoCollapse ? null : collapse, minMoney, airHpRate));
            }

            return result;
        }
    }
}
