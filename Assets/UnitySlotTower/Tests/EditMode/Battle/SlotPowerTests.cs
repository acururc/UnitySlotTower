using System;
using NUnit.Framework;
using UnitySlotTower.Core.Battle;
using UnitySlotTower.Core.Simulation;
using UnitySlotTower.Core.Slot;
using UnitySlotTower.Tests.EditMode.Slot;

namespace UnitySlotTower.Tests.EditMode.Battle
{
    /// <summary>
    /// spec 018 AC-001: 効果の強さは同じ回に揃った数の倍率（1本×1・2本×1.2・3本×1.5）で、賭け枚数では変わらない。
    /// 赤7・毒は最大 HP の割合（ボスは半分、最低1、spec 011 FR-021）。
    /// </summary>
    public sealed class SlotPowerTests
    {
        private static Battlefield Create(string waveRows, SlotRules rules = null) =>
            new Battlefield(BattleFixtures.LoadWave(waveRows), BattleFixtures.LoadRanges(), 10, new SeededRandom(1),
                new SlotEffects(rules ?? SlotTestRules.Create()));

        [TestCase(1, 1.0)]
        [TestCase(2, 1.2)]
        [TestCase(3, 1.5)]
        [Description("018 FR-002: 揃った数の倍率は 1本×1・2本×1.2・3本×1.5")]
        public void Multi_Hit_Rate_Follows_The_Number_Of_Lines(int hits, double rate)
        {
            Assert.That(SlotTestRules.Create().MultiHitRate(hits), Is.EqualTo(rate));
        }

        [TestCase(0)]
        [TestCase(4)]
        public void Multi_Hit_Rate_Out_Of_Range_Throws(int hits)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => SlotTestRules.Create().MultiHitRate(hits));
        }

        [TestCase(1.0, 1000 - 200)]
        [TestCase(1.2, 1000 - 240)]
        [TestCase(1.5, 1000 - 300)]
        [Description("018 FR-003: 赤7は最大HPの20%×倍率")]
        public void Red_Scales_With_Rate(double rate, int expected)
        {
            var field = Create("0,melee,S1,g,0\n");
            field.Advance(1);

            field.ApplySlot(SlotSymbol.Red7, rate);

            Assert.That(field.Enemies[0].Hp, Is.EqualTo(expected));
        }

        [Test]
        [Description("spec 011 FR-021: ボスへの赤7は boss_damage_rate（0.5）倍")]
        public void Red_Is_Halved_For_Bosses()
        {
            var field = Create("0,melee,S1,g,1\n0,melee,S1,g,0\n");
            field.Advance(1);

            field.ApplySlot(SlotSymbol.Red7, 1.5);

            Assert.That((field.Enemies[0].IsBoss, field.Enemies[0].Hp, field.Enemies[1].Hp), Is.EqualTo((true, 1000 - 150, 1000 - 300)));
        }

        [Test]
        [Description("spec 011 FR-021: 割合のダメージは最低1")]
        public void Hp_Rate_Damage_Is_At_Least_One()
        {
            var field = Create("0,melee,S1,g,0\n", SlotTestRules.Create(redHpRate: 0.0001));
            field.Advance(1);

            field.ApplySlot(SlotSymbol.Red7);

            Assert.That(field.Enemies[0].Hp, Is.EqualTo(999));
        }

        [Test]
        [Description("018 FR-003: 毒は毎秒最大HPの4%×倍率、ボスは半分")]
        public void Poison_Scales_With_Rate_And_Is_Halved_For_Bosses()
        {
            var field = Create("0,quaker,S1,g,0\n0,quaker,S1,g,1\n");
            field.Advance(1);

            field.ApplySlot(SlotSymbol.Yellow7, 1.5);
            field.Advance(60);

            Assert.That((field.Enemies[0].Hp, field.Enemies[1].Hp), Is.EqualTo((100000 - 6000, 100000 - 3000)));
        }

        [TestCase(1.0, 180)]
        [TestCase(1.2, 216)]
        [TestCase(1.5, 270)]
        [Description("018 FR-003: 白7の停止は3秒×倍率（表示の分母も同じ）")]
        public void Stop_Duration_Scales_With_Rate(double rate, int steps)
        {
            var field = Create("0,melee,S1,g,0\n");

            field.ApplySlot(SlotSymbol.White7, rate);

            Assert.That((field.Effects.StopStepsLeft, field.Effects.StopSteps), Is.EqualTo((steps, steps)));
        }

        [TestCase(1.0, 600)]
        [TestCase(1.2, 720)]
        [TestCase(1.5, 900)]
        [Description("018 D4: バーの攻撃力は ×2 のまま、時間が10秒×倍率（表示の分母も同じ）")]
        public void Bar_Duration_Scales_With_Rate(double rate, int steps)
        {
            var field = Create("0,quaker,S1,g,0\n");

            field.ApplySlot(SlotSymbol.Bar, rate);

            Assert.That((field.Effects.AttackRate, field.Effects.AttackStepsLeft, field.Effects.AttackSteps),
                Is.EqualTo((2.0, steps, steps)));
        }

        [Test]
        [Description("018 FR-003: 緑7の回復量は倍率倍")]
        public void Green_Heal_Scales_With_Rate()
        {
            var field = Create("0,brute,S1,g,0\n", SlotTestRules.Create(greenHealRate: 0.01));
            var sword = field.AddUnit(BattleFixtures.LoadUnits().Get("sword"), new GridPoint(1, 0), Facing.Right);
            for (var i = 0; i < 120 && sword.Hp == sword.MaxHp; i++)
            {
                field.Advance(1);
            }

            Assume.That(sword.MaxHp - sword.Hp, Is.GreaterThanOrEqualTo(18));
            var hp = sword.Hp;

            field.ApplySlot(SlotSymbol.Green7, 1.5);

            Assert.That(sword.Hp, Is.EqualTo(hp + 18));
        }

        [Test]
        [Description("spec 031 FR-013: コインは揃った数の倍率（1 / 1.2 / 1.5）に関係なく1回で1段（+0.1）上がり、上限1.5で止まって抽選から外れる")]
        public void Coin_Steps_Once_Whatever_The_Rate_Up_To_The_Cap()
        {
            var field = Create("0,quaker,S1,g,0\n");

            field.ApplySlot(SlotSymbol.Coin, 1.5);
            var first = (field.Effects.MoneyRate, field.Effects.CanRoll(SlotSymbol.Coin));
            field.ApplySlot(SlotSymbol.Coin, 1.5);
            field.ApplySlot(SlotSymbol.Coin, 1.5);
            var third = (field.Effects.MoneyRate, field.Effects.CanRoll(SlotSymbol.Coin));
            field.ApplySlot(SlotSymbol.Coin, 1.2);

            Assert.That((first, third, field.Effects.MoneyRate, field.Effects.CanRoll(SlotSymbol.Coin)),
                Is.EqualTo(((1.1, true), (1.3, true), 1.4, true)));
        }

        [Test]
        [Description("spec 009 + 018: 待っているコインは揃った数に関係なく1段と数え、吸い込みで1段上がる")]
        public void Pending_Coins_Count_One_Step()
        {
            var field = Create("0,quaker,S1,g,0\n", SlotTestRules.Create(coinDelaySeconds: 1));

            field.ApplySlot(SlotSymbol.Coin, 1.2);
            var waiting = (field.Effects.PendingCoins, field.Effects.MoneyRate);
            field.Advance(60);

            Assert.That((waiting, field.Effects.PendingCoins, field.Effects.MoneyRate), Is.EqualTo(((1.0, 1.0), 0.0, 1.1)));
        }

        [Test]
        [Description("spec 003 + 018: 待っている赤7は揃えたときの倍率で当たる")]
        public void Delayed_Red_Keeps_Its_Rate()
        {
            var field = Create("0,melee,S1,g,0\n", SlotTestRules.Create(redDelaySeconds: 1));
            field.Advance(1);

            field.ApplySlot(SlotSymbol.Red7, 1.2);
            field.Advance(60);

            Assert.That(field.Enemies[0].Hp, Is.EqualTo(1000 - 240));
        }

        [TestCase(0.0)]
        [TestCase(-1.0)]
        public void Rate_Not_Positive_Throws(double rate)
        {
            var field = Create("0,melee,S1,g,0\n");

            Assert.Throws<ArgumentOutOfRangeException>(() => field.ApplySlot(SlotSymbol.Red7, rate));
        }
    }
}
