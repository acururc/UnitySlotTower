using UnitySlotTower.Core.Data;

namespace UnitySlotTower.Core.Slot
{
    /// <summary>slot_rules.csv の値（plan 16.3）。掛け金は game_config.csv の <c>bet</c>。</summary>
    public sealed class SlotRules
    {
        public const string FileName = "slot_rules.csv";

        /// <summary>レバーから左リールが止まるまでの秒数（自動停止）。</summary>
        public double FirstStopSeconds { get; private set; }

        /// <summary>リールが1本止まってから次が止まるまでの秒数。</summary>
        public double StopIntervalSeconds { get; private set; }

        /// <summary>赤7で敵全員に与えるダメージの率（最大 HP に掛ける、賭け1枚あたり、spec 011 FR-021）。</summary>
        public double RedHpRate { get; private set; }

        /// <summary>赤7が揃ってからダメージが入る（息吹が爆発する）までの戦闘の秒数（spec 003 FR-005）。0 ならすぐ。</summary>
        public double RedDelaySeconds { get; private set; }
        public double WhiteStopSeconds { get; private set; }

        /// <summary>白7が揃ってから停止が始まる（盤面が凍りつく）までの戦闘の秒数（spec 004 FR-003）。0 ならすぐ。</summary>
        public double WhiteDelaySeconds { get; private set; }

        /// <summary>青7の攻撃速度の倍率の上げ幅（倍率は 1 + 幅 × 図柄の倍率、spec 023 FR-004）。</summary>
        public double BlueSpeedStep { get; private set; }

        /// <summary>青7の攻撃速度アップの秒数（spec 023 FR-004）。</summary>
        public double BlueSpeedSeconds { get; private set; }

        /// <summary>青7が揃ってから攻撃速度アップが始まるまでの戦闘の秒数（spec 023）。0 ならすぐ。</summary>
        public double BlueDelaySeconds { get; private set; }

        public double GreenHealRate { get; private set; }

        /// <summary>緑7が揃ってから回復する（光の柱が立つ）までの戦闘の秒数（spec 005 FR-002）。0 ならすぐ。</summary>
        public double GreenDelaySeconds { get; private set; }

        /// <summary>毒の1回のダメージの率（最大 HP に掛ける、賭け1枚あたり、spec 011 FR-021）。</summary>
        public double YellowHpRate { get; private set; }
        public double YellowPoisonTickSeconds { get; private set; }
        public double YellowPoisonSeconds { get; private set; }

        /// <summary>黄7が揃ってから毒が始まる（毒の沼が弾ける）までの戦闘の秒数（spec 006 FR-003）。0 ならすぐ。</summary>
        public double YellowDelaySeconds { get; private set; }

        /// <summary>バーの攻撃力の倍率の上げ幅（倍率は 1 + 幅 × 賭け枚数、spec 011 D6）。</summary>
        public double BarAttackStep { get; private set; }
        public double BarSeconds { get; private set; }

        /// <summary>バーが揃ってから攻撃力アップが始まる（闘気が爆発する）までの戦闘の秒数（spec 007 FR-003）。0 ならすぐ。</summary>
        public double BarDelaySeconds { get; private set; }

        public const string CoinRatesKey = "coin_rates";
        public const string CoinRatesRule = "coin_rates は 1 より大きい数を小さい順に空白区切りで書く";

        private double[] _coinRates = { 1d };

        /// <summary>コイン1回・2回…ぶんの所持金の倍率（小さい順、spec 021 D-25）。最後が上限。</summary>
        public System.Collections.Generic.IReadOnlyList<double> CoinRates => _coinRates;

        /// <summary>所持金の倍率の上限（倍率そのもの。<see cref="CoinRates"/> の最後）。</summary>
        public double CoinCap => _coinRates[_coinRates.Length - 1];

        /// <summary>コイン steps 回ぶんの倍率。0 で 1、端数は表の隣どうしを直線で埋め、表の数を越えたら上限。</summary>
        public double CoinRateAt(double steps)
        {
            if (steps <= 0d)
            {
                return 1d;
            }

            if (steps >= _coinRates.Length)
            {
                return CoinCap;
            }

            var whole = (int)System.Math.Floor(steps);
            var from = whole == 0 ? 1d : _coinRates[whole - 1];
            return from + (_coinRates[whole] - from) * (steps - whole);
        }

        /// <summary>coin_rates の値（空白区切り）を読む。1 より大きい数が小さい順に1つ以上でなければ false。</summary>
        public static bool TryParseCoinRates(string text, out double[] rates)
        {
            rates = null;
            var parts = (text ?? string.Empty).Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0)
            {
                return false;
            }

            var parsed = new double[parts.Length];
            var previous = 1d;
            for (var i = 0; i < parts.Length; i++)
            {
                if (!double.TryParse(parts[i], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out parsed[i])
                    || parsed[i] <= previous)
                {
                    return false;
                }

                previous = parsed[i];
            }

            rates = parsed;
            return true;
        }

        /// <summary>コインが揃ってから所持金の倍率が上がる（金貨が所持金の表示に吸い込まれる）までの戦闘の秒数（spec 009 FR-003）。0 ならすぐ。</summary>
        public double CoinDelaySeconds { get; private set; }

        /// <summary>赤7・毒のボスへのダメージの倍率（spec 011 FR-021）。</summary>
        public double BossDamageRate { get; private set; }

        /// <summary>有効ライン1本が揃う確率（spec 011 FR-010）。</summary>
        public double LineHitRate { get; private set; }

        /// <summary>二重・三重のとき、揃ったラインの通知をずらす秒数（spec 011 FR-012、表示の時間）。</summary>
        public double LineGapSeconds { get; private set; }

        /// <summary>揃ったライン1本ぶんのリールの上の演出の秒数（spec 017 FR-003、表示の時間）。盤面の演出はリールの段の後に始まる。</summary>
        public double ReelLineSeconds { get; private set; }

        /// <summary>揃いのターンで、効果が入りきってから戦闘を再開するまでの余韻の秒数（spec 017 FR-001）。</summary>
        public double AlignTurnTailSeconds { get; private set; }

        /// <summary>ステージ1の見せ場で補うコインの枚数（spec 011 FR-031）。</summary>
        public int ShowcaseCoins { get; private set; }

        /// <summary>同じ回に2本揃ったときの効果の倍率（spec 018 FR-002）。</summary>
        public double MultiHitRate2 { get; private set; }

        /// <summary>同じ回に3本揃ったときの効果の倍率（spec 018 FR-002）。</summary>
        public double MultiHitRate3 { get; private set; }

        /// <summary>二重・三重のとき、リールの段の後に倍率を見せる間（秒、spec 018 FR-006）。盤面の段と玉はその分遅れる。</summary>
        public double MultiHitPauseSeconds { get; private set; }

        /// <summary>同じ回に揃ったライン数 hits（1〜3）の効果の倍率: 1本＝1、2本＝<see cref="MultiHitRate2"/>、3本＝<see cref="MultiHitRate3"/>（spec 018 FR-002）。</summary>
        public double MultiHitRate(int hits)
        {
            switch (hits)
            {
                case 1:
                    return 1;
                case 2:
                    return MultiHitRate2;
                case 3:
                    return MultiHitRate3;
                default:
                    throw new System.ArgumentOutOfRangeException(nameof(hits), hits, "1〜3");
            }
        }

        public static SlotRules Load(CsvTable table)
        {
            var values = new KeyValueTable(table);
            return new SlotRules
            {
                FirstStopSeconds = values.GetDouble("first_stop_seconds"),
                StopIntervalSeconds = values.GetDouble("stop_interval_seconds"),
                RedHpRate = values.GetDouble("red_hp_rate"),
                RedDelaySeconds = values.GetDouble("red_delay_seconds"),
                WhiteStopSeconds = values.GetDouble("white_stop_seconds"),
                WhiteDelaySeconds = values.GetDouble("white_delay_seconds"),
                BlueSpeedStep = values.GetDouble("blue_speed_step"),
                BlueSpeedSeconds = values.GetDouble("blue_speed_seconds"),
                BlueDelaySeconds = values.GetDouble("blue_delay_seconds"),
                GreenHealRate = values.GetDouble("green_heal_rate"),
                GreenDelaySeconds = values.GetDouble("green_delay_seconds"),
                YellowDelaySeconds = values.GetDouble("yellow_delay_seconds"),
                YellowHpRate = values.GetDouble("yellow_hp_rate"),
                YellowPoisonTickSeconds = values.GetDouble("yellow_poison_tick_seconds"),
                YellowPoisonSeconds = values.GetDouble("yellow_poison_seconds"),
                BarAttackStep = values.GetDouble("bar_attack_step"),
                BarSeconds = values.GetDouble("bar_seconds"),
                BarDelaySeconds = values.GetDouble("bar_delay_seconds"),
                _coinRates = TryParseCoinRates(values.Row(CoinRatesKey).Get(KeyValueTable.ValueColumn), out var coinRates)
                    ? coinRates
                    : throw values.Row(CoinRatesKey).Error(KeyValueTable.ValueColumn, CoinRatesRule),
                CoinDelaySeconds = values.GetDouble("coin_delay_seconds"),
                BossDamageRate = values.GetDouble("boss_damage_rate"),
                LineHitRate = values.GetDouble("line_hit_rate"),
                LineGapSeconds = values.GetDouble("line_gap_seconds"),
                ReelLineSeconds = values.GetDouble("reel_line_seconds"),
                AlignTurnTailSeconds = values.GetDouble("align_turn_tail_seconds"),
                ShowcaseCoins = values.GetInt("showcase_coins"),
                MultiHitRate2 = values.GetDouble("multi_hit_rate_2"),
                MultiHitRate3 = values.GetDouble("multi_hit_rate_3"),
                MultiHitPauseSeconds = values.GetDouble("multi_hit_pause_seconds"),
            };
        }
    }
}
