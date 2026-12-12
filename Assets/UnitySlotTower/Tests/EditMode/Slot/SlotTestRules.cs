using System.Globalization;
using System.IO;
using UnitySlotTower.Core.Data;
using UnitySlotTower.Core.Slot;
using UnitySlotTower.Tests.EditMode.Data;

namespace UnitySlotTower.Tests.EditMode.Slot
{
    /// <summary>テスト用の slot_rules・リール・抽選表。</summary>
    internal static class SlotTestRules
    {
        /// <summary>plan 16.3 の仮の並び（左・中・右、spec 023 で白7を足した slot_reels.csv と同じ）。</summary>
        public const string PlanLeft = "red7 blue7 green7 yellow7 bar coin white7";
        public const string PlanCenter = "red7 green7 bar blue7 white7 coin yellow7";
        public const string PlanRight = "red7 bar yellow7 white7 green7 blue7 coin";

        public static SlotRules Create(double redHpRate = 0.2, double whiteStopSeconds = 3,
            double greenHealRate = 0.5, double yellowHpRate = 0.04, double yellowPoisonTickSeconds = 1,
            double yellowPoisonSeconds = 5, double barAttackStep = 1, double barSeconds = 10,
            double coinStep = 0.1, double coinCap = 1.5, double redDelaySeconds = 0, double whiteDelaySeconds = 0,
            double greenDelaySeconds = 0, double yellowDelaySeconds = 0, double barDelaySeconds = 0, double coinDelaySeconds = 0,
            double bossDamageRate = 0.5, double lineHitRate = 0.6, double lineGapSeconds = 0.4, int showcaseCoins = 3,
            double reelLineSeconds = 0.5, double alignTurnTailSeconds = 0.6, double multiHitRate2 = 1.2, double multiHitRate3 = 1.5,
            double multiHitPauseSeconds = 0, string coinRates = null, double blueSpeedStep = 0.5, double blueSpeedSeconds = 10,
            double blueDelaySeconds = 0) =>
            SlotRules.Load(CsvParser.Parse(SlotRules.FileName,
                "key,value\nfirst_stop_seconds,1\nstop_interval_seconds,0.4\n" +
                $"red_hp_rate,{N(redHpRate)}\nred_delay_seconds,{N(redDelaySeconds)}\nwhite_stop_seconds,{N(whiteStopSeconds)}\nwhite_delay_seconds,{N(whiteDelaySeconds)}\nblue_speed_step,{N(blueSpeedStep)}\nblue_speed_seconds,{N(blueSpeedSeconds)}\nblue_delay_seconds,{N(blueDelaySeconds)}\ngreen_heal_rate,{N(greenHealRate)}\n" +
                $"green_delay_seconds,{N(greenDelaySeconds)}\nyellow_delay_seconds,{N(yellowDelaySeconds)}\n" +
                $"yellow_hp_rate,{N(yellowHpRate)}\nyellow_poison_tick_seconds,{N(yellowPoisonTickSeconds)}\n" +
                $"yellow_poison_seconds,{N(yellowPoisonSeconds)}\nbar_attack_step,{N(barAttackStep)}\nbar_seconds,{N(barSeconds)}\nbar_delay_seconds,{N(barDelaySeconds)}\n" +
                $"coin_rates,{coinRates ?? CoinRates(coinStep, coinCap)}\ncoin_delay_seconds,{N(coinDelaySeconds)}\n" +
                $"boss_damage_rate,{N(bossDamageRate)}\nline_hit_rate,{N(lineHitRate)}\nline_gap_seconds,{N(lineGapSeconds)}\nshowcase_coins,{showcaseCoins}\n" +
                $"reel_line_seconds,{N(reelLineSeconds)}\nalign_turn_tail_seconds,{N(alignTurnTailSeconds)}\n" +
                $"multi_hit_rate_2,{N(multiHitRate2)}\nmulti_hit_rate_3,{N(multiHitRate3)}\nmulti_hit_pause_seconds,{N(multiHitPauseSeconds)}\n"));

        /// <summary>3本の並び（図柄 ID を空白区切り）から slot_reels を作る。</summary>
        public static SlotReels Reels(string left = PlanLeft, string center = PlanCenter, string right = PlanRight) =>
            SlotReels.Load(CsvParser.Parse(SlotReels.FileName, ReelsCsv(left, center, right)));

        public static string ReelsCsv(params string[] reels)
        {
            var csv = "reel,index,symbol\n";
            for (var reel = 0; reel < reels.Length; reel++)
            {
                var ids = reels[reel].Split(' ');
                for (var i = 0; i < ids.Length; i++)
                {
                    csv += $"{reel},{i},{ids[i]}\n";
                }
            }

            return csv;
        }

        public static CsvTable ProjectTable(string fileName) =>
            CsvParser.Parse(fileName, File.ReadAllText(Path.Combine(TablePaths.Root, fileName)));

        // 昔の coin_step・coin_cap の形（1 + 幅×段、上限で止まる）を coin_rates の並びにする。
        private static string CoinRates(double step, double cap)
        {
            var rates = new System.Collections.Generic.List<string>();
            for (var i = 1; 1 + step * i < cap - 1e-9; i++)
            {
                rates.Add(N(System.Math.Round(1 + step * i, 6)));
            }

            rates.Add(N(cap));
            return string.Join(" ", rates);
        }

        private static string N(double value) => value.ToString(CultureInfo.InvariantCulture);
    }
}
