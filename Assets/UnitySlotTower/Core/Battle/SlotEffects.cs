using System;
using System.Collections.Generic;
using UnitySlotTower.Core.Simulation;
using UnitySlotTower.Core.Slot;

namespace UnitySlotTower.Core.Battle
{
    /// <summary>
    /// 1つの戦闘の間だけ効く出目の効果（FR-112、plan 2.3）。停止（白7）・毒（黄7）・攻撃力（バー）・攻撃速度（青7、spec 023）は残りステップ数で持ち、
    /// <see cref="Battlefield.Advance"/> の中でだけ減る（倍速・スロー・一時停止に従う、E-26）。コインは所持金のドロップの倍率を上げる。
    /// 全体ダメージ（赤7）と回復（緑7）はその場の効果なので <see cref="Battlefield.ApplySlot"/> が直接出す。
    /// 効果の強さは同じ回に揃った数の倍率（rate、1 / 1.2 / 1.5、spec 018 FR-002・FR-003）。賭け枚数では変わらない。
    /// 戦闘ごとに新しく作る（持ち越さない、E-16）。値は slot_rules.csv。
    /// </summary>
    public sealed class SlotEffects
    {
        private readonly SlotRules _rules;
        private readonly int _poisonTickSteps;
        private readonly int _baseStopSteps;
        private readonly int _baseAttackSteps;
        private readonly int _baseSpeedSteps;
        private int _poisonTickCount;
        private double _pendingSpeedRate = 1;
        private double _poisonRate = 1;
        private double _pendingStopRate = 1;
        private double _pendingPoisonRate = 1;
        private double _pendingAttackRate = 1;

        // 金貨が吸い込まれるまでの残りステップと倍率（揃うたびに1つ、spec 009 FR-003）。
        private readonly List<int> _coinDelays = new List<int>();
        private readonly List<double> _coinRates = new List<double>();

        // 上限との比較で浮動小数の誤差を吸収する幅。
        private const double CapEpsilon = 1e-9;

        // 図柄ごとの主な数字の倍率（spec 019 の報酬、SlotSymbol の並び）。
        private readonly double[] _symbolRates = new double[SlotSymbols.Count];

        /// <param name="symbolRate">図柄ごとの主な数字の倍率（spec 019 FR-303）。null なら全て1。遅延・演出の秒数には掛けない。</param>
        public SlotEffects(SlotRules rules, Func<SlotSymbol, double> symbolRate = null)
        {
            _rules = rules ?? throw new ArgumentNullException(nameof(rules));
            for (var i = 0; i < _symbolRates.Length; i++)
            {
                _symbolRates[i] = symbolRate?.Invoke((SlotSymbol)i) ?? 1d;
            }

            _baseStopSteps = StepsOf(rules.WhiteStopSeconds * SymbolRate(SlotSymbol.White7));
            StopSteps = _baseStopSteps;
            PoisonSteps = StepsOf(rules.YellowPoisonSeconds);
            _baseAttackSteps = StepsOf(rules.BarSeconds);
            AttackSteps = _baseAttackSteps;
            _baseSpeedSteps = StepsOf(rules.BlueSpeedSeconds);
            SpeedSteps = _baseSpeedSteps;
            BlueDelaySteps = Math.Max(0, StepsOf(rules.BlueDelaySeconds));
            RedDelaySteps = Math.Max(0, StepsOf(rules.RedDelaySeconds));
            WhiteDelaySteps = Math.Max(0, StepsOf(rules.WhiteDelaySeconds));
            GreenDelaySteps = Math.Max(0, StepsOf(rules.GreenDelaySeconds));
            YellowDelaySteps = Math.Max(0, StepsOf(rules.YellowDelaySeconds));
            BarDelaySteps = Math.Max(0, StepsOf(rules.BarDelaySeconds));
            CoinDelaySteps = Math.Max(0, StepsOf(rules.CoinDelaySeconds));
            _poisonTickSteps = Math.Max(1, StepsOf(rules.YellowPoisonTickSeconds));
        }

        /// <summary>今回（直近に始まった）停止の長さ（ステップ、倍率込み）。表示の円ゲージの分母。</summary>
        public int StopSteps { get; private set; }

        /// <summary>毒の長さ（ステップ）。</summary>
        public int PoisonSteps { get; }

        /// <summary>今回（直近に始まった）攻撃力アップの長さ（ステップ、倍率込み、spec 018 D4）。表示の円ゲージの分母。</summary>
        public int AttackSteps { get; private set; }

        /// <summary>赤7が揃ってからダメージが入るまでのステップ（spec 003 FR-005）。0 ならすぐ。</summary>
        public int RedDelaySteps { get; }

        /// <summary>白7が揃ってから停止が始まる（盤面が凍りつく）までのステップ（spec 004 FR-003）。0 ならすぐ。</summary>
        public int WhiteDelaySteps { get; }

        /// <summary>緑7が揃ってから回復する（光の柱が立つ）までのステップ（spec 005 FR-002）。0 ならすぐ。</summary>
        public int GreenDelaySteps { get; }

        /// <summary>黄7が揃ってから毒が始まる（毒の沼が弾ける）までのステップ（spec 006 FR-003）。0 ならすぐ。</summary>
        public int YellowDelaySteps { get; }

        /// <summary>沼が弾けるまでの残りステップ。0 なら待っていない。</summary>
        public int PoisonDelayStepsLeft { get; private set; }

        /// <summary>黄7が揃い、毒の沼が弾けるのを待っている（spec 006 FR-003）。</summary>
        public bool IsPoisonPending => PoisonDelayStepsLeft > 0;

        /// <summary>バーが揃ってから攻撃力アップが始まる（闘気が爆発する）までのステップ（spec 007 FR-003）。0 ならすぐ。</summary>
        public int BarDelaySteps { get; }

        /// <summary>闘気が爆発するまでの残りステップ。0 なら待っていない。</summary>
        public int AttackDelayStepsLeft { get; private set; }

        /// <summary>バーが揃い、闘気が爆発するのを待っている（spec 007 FR-003）。</summary>
        public bool IsAttackPending => AttackDelayStepsLeft > 0;

        /// <summary>凍りつくまでの残りステップ。0 なら待っていない。</summary>
        public int StopDelayStepsLeft { get; private set; }

        /// <summary>白7が揃い、凍りつくのを待っている（spec 004 FR-003）。</summary>
        public bool IsStopPending => StopDelayStepsLeft > 0;

        public int StopStepsLeft { get; private set; }
        public int PoisonStepsLeft { get; private set; }
        public int AttackStepsLeft { get; private set; }

        /// <summary>全ての敵が止まっている（移動も攻撃もしない、E-27）。</summary>
        public bool IsStopped => StopStepsLeft > 0;

        public bool IsPoisoned => PoisonStepsLeft > 0;
        public bool IsAttackUp => AttackStepsLeft > 0;

        /// <summary>今回（直近に始まった）攻撃速度アップの長さ（ステップ、倍率込み、spec 023 FR-004）。表示の円ゲージの分母。</summary>
        public int SpeedSteps { get; private set; }

        public int SpeedStepsLeft { get; private set; }

        /// <summary>青7の攻撃速度アップの効果中（spec 023 FR-004）。</summary>
        public bool IsSpeedUp => SpeedStepsLeft > 0;

        /// <summary>青7が揃ってから攻撃速度アップが始まるまでのステップ（spec 023）。0 ならすぐ。</summary>
        public int BlueDelaySteps { get; }

        /// <summary>攻撃速度アップが始まるまでの残りステップ。0 なら待っていない。</summary>
        public int SpeedDelayStepsLeft { get; private set; }

        /// <summary>青7が揃い、攻撃速度アップが始まるのを待っている。</summary>
        public bool IsSpeedPending => SpeedDelayStepsLeft > 0;

        /// <summary>攻撃速度の倍率: 青7の効果中は <see cref="BlueSpeedRate"/>、それ以外は1。攻撃の間隔をこれで割る。</summary>
        public double SpeedRate => IsSpeedUp ? BlueSpeedRate : 1;

        /// <summary>青7の攻撃速度の倍率（1 + blue_speed_step × 図柄の倍率、spec 023 FR-004・FR-005）。</summary>
        public double BlueSpeedRate => Tidy(1 + _rules.BlueSpeedStep * SymbolRate(SlotSymbol.Blue7));

        /// <summary>倍率に入ったコインの段数（揃えたときの倍率の合計、spec 018 D4）。</summary>
        public double Coins { get; private set; }

        /// <summary>コインが揃ってから倍率が上がる（金貨が所持金の表示に吸い込まれる）までのステップ（spec 009 FR-003）。0 ならすぐ。</summary>
        public int CoinDelaySteps { get; }

        /// <summary>揃って、金貨が吸い込まれるのを待っているコインの段数（spec 009 FR-003）。</summary>
        public double PendingCoins
        {
            get
            {
                var total = 0.0;
                foreach (var rate in _coinRates)
                {
                    total += rate;
                }

                return Tidy(total);
            }
        }

        /// <summary>攻撃力の倍率: バーの効果中は 1 + bar_attack_step（揃った数では変わらない、spec 018 D4）、それ以外は1。</summary>
        public double AttackRate => IsAttackUp ? BarAttackRate : 1;

        /// <summary>バーの攻撃力の倍率。</summary>
        public double BarAttackRate => Tidy(1 + _rules.BarAttackStep * SymbolRate(SlotSymbol.Bar));

        /// <summary>緑7の回復の率（最大 HP に掛ける、一重のとき）。</summary>
        public double GreenHealRate => _rules.GreenHealRate * SymbolRate(SlotSymbol.Green7);

        /// <summary>毒のダメージの率（最大 HP に掛ける）。今の毒の倍率込み。</summary>
        public double PoisonHpRate => _rules.YellowHpRate * SymbolRate(SlotSymbol.Yellow7) * _poisonRate;

        /// <summary>赤7のダメージの率（最大 HP に掛ける）。</summary>
        public double RedHpRate(double rate) => _rules.RedHpRate * SymbolRate(SlotSymbol.Red7) * rate;

        /// <summary>報酬による図柄の主な数字の倍率（spec 019）。</summary>
        public double SymbolRate(SlotSymbol symbol) => _symbolRates[(int)symbol];

        /// <summary>今の倍率の段（コインの数×報酬の倍率、coin_rates の何番目まで来たか、端数あり）。</summary>
        public double MoneySteps => Tidy(Coins * SymbolRate(SlotSymbol.Coin));

        // コイン coins 個ぶんの所持金の倍率（報酬込み、coin_rates の表、spec 021 D-25）。
        private double CoinRateOf(double coins) => Tidy(_rules.CoinRateAt(Tidy(coins * SymbolRate(SlotSymbol.Coin))));

        /// <summary>
        /// 最大 HP の割合のダメージ（spec 011 FR-021）: max(1, round(最大HP × 率 × (ボスなら boss_damage_rate)))。防御は無視する。
        /// </summary>
        public int HpRateDamage(BattleEnemy enemy, double rate)
        {
            var scaled = enemy.MaxHp * rate * (enemy.IsBoss ? _rules.BossDamageRate : 1);
            return Math.Max(1, (int)Math.Round(scaled, MidpointRounding.AwayFromZero));
        }

        /// <summary>所持金のドロップの倍率: coin_rates の表の段数番目（端数は直線で埋め、表を越えたら最後の値）。</summary>
        public double MoneyRate => CoinRateOf(Coins);

        /// <summary>待っているコインが全部入ったときの所持金の倍率（spec 021 FR-008: 倍率の札の「後」）。</summary>
        public double MoneyRateAfterPending => MoneyRateWith(PendingCoins);

        /// <summary>最後に揃ったコインが入る直前の所持金の倍率（spec 021 FR-008: 倍率の札の「前」）。待ちがなければ今の倍率。</summary>
        public double MoneyRateBeforeLastPending =>
            MoneyRateWith(_coinRates.Count > 0 ? PendingCoins - _coinRates[_coinRates.Count - 1] : 0);

        private double MoneyRateWith(double pending) => CoinRateOf(Coins + pending);

        public void AddCoin(double rate = 1) => Coins = Tidy(Coins + rate);

        /// <summary>
        /// コインが揃った: 待ちが 0 ならその場で倍率を揃った数の倍率ぶん上げて true、そうでなければ金貨が吸い込まれるまでの待ちを足して false（spec 009 FR-003）。
        /// 待ちの間に揃った分は別々に待つ。
        /// </summary>
        public bool QueueCoin(double rate = 1)
        {
            if (CoinDelaySteps <= 0)
            {
                AddCoin(rate);
                return true;
            }

            _coinDelays.Add(CoinDelaySteps);
            _coinRates.Add(rate);
            return false;
        }

        /// <summary>待っているコインを1ステップ減らし、0 になった分だけ倍率を上げてその数を返す。<see cref="Step"/> の後に呼ぶ。</summary>
        internal int StepCoinDelay()
        {
            var gained = 0;
            for (var i = _coinDelays.Count - 1; i >= 0; i--)
            {
                if (--_coinDelays[i] <= 0)
                {
                    AddCoin(_coinRates[i]);
                    _coinDelays.RemoveAt(i);
                    _coinRates.RemoveAt(i);
                    gained++;
                }
            }

            return gained;
        }

        /// <summary>停止・毒が始まった回数。始まった時点で出現していた敵を見分ける（<see cref="Battlefield.IsStopped"/>）。</summary>
        internal int StopCount { get; private set; }
        internal int PoisonCount { get; private set; }

        /// <summary>停止を始める（長さは倍率倍）。効果中なら長さを最初に戻す（ふつうは抽選で外れるので起きない）。</summary>
        public void StartStop(double rate = 1)
        {
            StopSteps = Scale(_baseStopSteps, rate);
            StopStepsLeft = StopSteps;
            StopCount++;
        }

        /// <summary>
        /// 白7が揃った: 待ちが 0 ならその場で停止を始めて true、そうでなければ凍りつくまでの待ちを入れて false（spec 004 FR-003）。
        /// 待ち中にもう一度来たら待ちを最初に戻す（ふつうは抽選で外れるので起きない）。
        /// </summary>
        public bool QueueStop(double rate = 1)
        {
            if (WhiteDelaySteps <= 0)
            {
                StartStop(rate);
                return true;
            }

            _pendingStopRate = rate;
            StopDelayStepsLeft = WhiteDelaySteps;
            return false;
        }

        /// <summary>凍りつくまでの待ちを1ステップ減らし、0 になったら停止を始めて true。<see cref="Step"/> の後に呼ぶ。</summary>
        internal bool StepStopDelay()
        {
            if (StopDelayStepsLeft <= 0 || --StopDelayStepsLeft > 0)
            {
                return false;
            }

            StartStop(_pendingStopRate);
            return true;
        }

        /// <summary>毒を始める（ダメージは倍率倍）。最初のダメージは1間隔の後。</summary>
        public void StartPoison(double rate = 1)
        {
            _poisonRate = rate;
            PoisonStepsLeft = PoisonSteps;
            _poisonTickCount = 0;
            PoisonCount++;
        }

        /// <summary>
        /// 黄7が揃った: 待ちが 0 ならその場で毒を始めて true、そうでなければ沼が弾けるまでの待ちを入れて false（spec 006 FR-003）。
        /// 待ち中にもう一度来たら待ちを最初に戻す（ふつうは抽選で外れるので起きない）。
        /// </summary>
        public bool QueuePoison(double rate = 1)
        {
            if (YellowDelaySteps <= 0)
            {
                StartPoison(rate);
                return true;
            }

            _pendingPoisonRate = rate;
            PoisonDelayStepsLeft = YellowDelaySteps;
            return false;
        }

        /// <summary>沼が弾けるまでの待ちを1ステップ減らし、0 になったら毒を始めて true。<see cref="Step"/> の後に呼ぶ。</summary>
        internal bool StepPoisonDelay()
        {
            if (PoisonDelayStepsLeft <= 0 || --PoisonDelayStepsLeft > 0)
            {
                return false;
            }

            StartPoison(_pendingPoisonRate);
            return true;
        }

        /// <summary>白7の停止と黄7の毒を、発動待ちも含めて消す（spec 015 FR-007: 見せ場の群れが全滅したとき）。</summary>
        public void ClearStopAndPoison()
        {
            StopStepsLeft = 0;
            StopDelayStepsLeft = 0;
            PoisonStepsLeft = 0;
            PoisonDelayStepsLeft = 0;
            _poisonTickCount = 0;
        }

        /// <summary>攻撃力アップを始める（倍率は 1 + bar_attack_step、長さが倍率倍、spec 018 D4）。</summary>
        public void StartAttack(double rate = 1)
        {
            AttackSteps = Scale(_baseAttackSteps, rate);
            AttackStepsLeft = AttackSteps;
        }

        /// <summary>
        /// バーが揃った: 待ちが 0 ならその場で攻撃力アップを始めて true、そうでなければ闘気が爆発するまでの待ちを入れて false（spec 007 FR-003）。
        /// 待ち中にもう一度来たら待ちを最初に戻す（ふつうは抽選で外れるので起きない）。
        /// </summary>
        public bool QueueAttack(double rate = 1)
        {
            if (BarDelaySteps <= 0)
            {
                StartAttack(rate);
                return true;
            }

            _pendingAttackRate = rate;
            AttackDelayStepsLeft = BarDelaySteps;
            return false;
        }

        /// <summary>闘気が爆発するまでの待ちを1ステップ減らし、0 になったら攻撃力アップを始めて true。<see cref="Step"/> の後に呼ぶ。</summary>
        internal bool StepAttackDelay()
        {
            if (AttackDelayStepsLeft <= 0 || --AttackDelayStepsLeft > 0)
            {
                return false;
            }

            StartAttack(_pendingAttackRate);
            return true;
        }

        /// <summary>攻撃速度アップを始める（長さが倍率倍、バーと同じ）。効果中なら長さを最初に戻す（倍率は重ならない）。</summary>
        public void StartSpeed(double rate = 1)
        {
            SpeedSteps = Scale(_baseSpeedSteps, rate);
            SpeedStepsLeft = SpeedSteps;
        }

        /// <summary>青7が揃った: 待ちが 0 ならその場で攻撃速度アップを始めて true、そうでなければ待ちを入れて false（spec 023 FR-004）。</summary>
        public bool QueueSpeed(double rate = 1)
        {
            if (BlueDelaySteps <= 0)
            {
                StartSpeed(rate);
                return true;
            }

            _pendingSpeedRate = rate;
            SpeedDelayStepsLeft = BlueDelaySteps;
            return false;
        }

        /// <summary>攻撃速度アップの待ちを1ステップ減らし、0 になったら始めて true。<see cref="Step"/> の後に呼ぶ。</summary>
        internal bool StepSpeedDelay()
        {
            if (SpeedDelayStepsLeft <= 0 || --SpeedDelayStepsLeft > 0)
            {
                return false;
            }

            StartSpeed(_pendingSpeedRate);
            return true;
        }

        /// <summary>
        /// 発動中の出目（E-11）。白7・黄7・バー・青7（spec 023）は残り時間がある間（白7は凍りつくのを待つ間も、spec 004 FR-005。黄7は沼が弾けるのを待つ間も、spec 006 FR-005。バーは闘気が爆発するのを待つ間も、spec 007 FR-005）、
        /// コインは倍率が上限に達したら（待っている分を足して、spec 009 FR-004）true。赤7・緑7は常に false。
        /// </summary>
        public bool IsActive(SlotSymbol symbol)
        {
            switch (symbol)
            {
                case SlotSymbol.White7:
                    return IsStopped || IsStopPending;
                case SlotSymbol.Yellow7:
                    return IsPoisoned || IsPoisonPending;
                case SlotSymbol.Bar:
                    return IsAttackUp || IsAttackPending;
                case SlotSymbol.Blue7:
                    return IsSpeedUp || IsSpeedPending;
                case SlotSymbol.Coin:
                    // 待っている分も数える（spec 009 FR-004）。
                    return CoinRateOf(Coins + PendingCoins) >= _rules.CoinCap - CapEpsilon;
                default:
                    return false;
            }
        }

        /// <summary>レバーの抽選に出してよい出目（<see cref="IsActive"/> でない）。</summary>
        public bool CanRoll(SlotSymbol symbol) => !IsActive(symbol);

        /// <summary>
        /// 戦闘の1ステップ分、残り時間を減らす。このステップで毒のダメージが入るなら true（毒の最後のステップも含む）。
        /// </summary>
        internal bool Step()
        {
            var poisonTick = false;
            if (PoisonStepsLeft > 0)
            {
                _poisonTickCount++;
                if (_poisonTickCount >= _poisonTickSteps)
                {
                    _poisonTickCount = 0;
                    poisonTick = true;
                }

                PoisonStepsLeft--;
            }

            if (StopStepsLeft > 0)
            {
                StopStepsLeft--;
            }

            if (AttackStepsLeft > 0)
            {
                AttackStepsLeft--;
            }

            if (SpeedStepsLeft > 0)
            {
                SpeedStepsLeft--;
            }

            return poisonTick;
        }

        /// <summary>所持金のドロップ量に倍率を掛けて四捨五入する（plan 16.2）。</summary>
        public int ApplyMoneyRate(int amount) =>
            (int)Math.Round(amount * MoneyRate, MidpointRounding.AwayFromZero);

        private static int StepsOf(double seconds) => (int)Math.Round(seconds * SimulationClock.StepsPerSecond);

        private static int Scale(int steps, double rate) => (int)Math.Round(steps * rate, MidpointRounding.AwayFromZero);

        // 0.1 刻みの和の誤差（1.1000000000000001 など）で四捨五入がずれないよう、倍率を小数6桁にそろえる。
        private static double Tidy(double rate) => Math.Round(rate, 6);
    }
}
