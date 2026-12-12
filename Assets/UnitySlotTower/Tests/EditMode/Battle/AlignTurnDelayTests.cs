using NUnit.Framework;
using UnitySlotTower.Core.Battle;
using UnitySlotTower.Core.Simulation;
using UnitySlotTower.Core.Slot;
using UnitySlotTower.Tests.EditMode.Slot;

namespace UnitySlotTower.Tests.EditMode.Battle
{
    /// <summary>
    /// 揃いのターン（spec 017 FR-001・D-08）: 戦闘を止めたまま出目の効果の発動待ちだけを進める <see cref="Battlefield.AdvanceEffectDelays"/>。
    /// 待ちはどれも 1 秒（60 ステップ）、コインは 1.5 秒（90 ステップ）。
    /// </summary>
    public sealed class AlignTurnDelayTests
    {
        private static Battlefield Create(string waveRows) =>
            new Battlefield(BattleFixtures.LoadWave(waveRows), BattleFixtures.LoadRanges(), 10, new SeededRandom(1),
                new SlotEffects(SlotTestRules.Create(redDelaySeconds: 1, whiteDelaySeconds: 1, greenDelaySeconds: 1,
                    yellowDelaySeconds: 1, barDelaySeconds: 1, coinDelaySeconds: 1.5)));

        [Test]
        [Description("spec 017 D-08: 赤7の待ちは戦闘を止めたままでも進んで爆発し、敵は動かず、戦闘のステップ（Tick）も進まない")]
        public void Red_Strikes_While_The_Battle_Is_Stopped()
        {
            var field = Create("0,melee,S1,g,0\n");
            field.Advance(1);
            var struck = 0;
            field.RedStruck += () => struck++;
            var enemy = field.Enemies[0];
            var position = (enemy.X, enemy.Y);
            var tick = field.Tick;

            field.ApplySlot(SlotSymbol.Red7);
            field.AdvanceEffectDelays(59);
            var before = (enemy.Hp, struck, field.HasPendingSlotEffects);
            field.AdvanceEffectDelays(1);

            Assert.That((before, enemy.Hp, struck, field.HasPendingSlotEffects, (enemy.X, enemy.Y), field.Tick),
                Is.EqualTo(((1000, 0, true), 800, 1, false, position, tick)));
        }

        [Test]
        [Description("spec 017 D-08: 止めている間は出現もしない（待っている敵は戦闘が再開してから出る）")]
        public void No_Enemy_Spawns_While_Only_Delays_Advance()
        {
            var field = Create("0,melee,S1,g,0\n0.5,air,S2,a,0\n");
            field.Advance(1);

            field.AdvanceEffectDelays(120);

            Assert.That(field.Enemies.Count, Is.EqualTo(1));
        }

        [Test]
        [Description("spec 017 D-08: 白7・黄7・バー・緑7・コインも止めたまま発動し、時間の効果の長さは減らない（戦闘の再開から丸々続く）")]
        public void Timed_Effects_Start_While_Stopped_Without_Using_Their_Duration()
        {
            var field = Create("0,melee,S1,g,0\n");
            field.Advance(1);
            var fired = 0;
            field.WhiteFroze += () => fired++;
            field.YellowBurst += () => fired++;
            field.BarBurst += () => fired++;
            field.GreenHealed += () => fired++;
            field.CoinGained += () => fired++;

            foreach (var symbol in new[] { SlotSymbol.White7, SlotSymbol.Yellow7, SlotSymbol.Bar, SlotSymbol.Green7, SlotSymbol.Coin })
            {
                field.ApplySlot(symbol);
            }

            field.AdvanceEffectDelays(60);
            var at60 = (fired, field.HasPendingSlotEffects);
            field.AdvanceEffectDelays(30);
            var effects = field.Effects;
            var at90 = (fired, field.HasPendingSlotEffects);
            field.AdvanceEffectDelays(300);

            Assert.That((at60, at90, effects.StopStepsLeft == effects.StopSteps, effects.PoisonStepsLeft == effects.PoisonSteps,
                    effects.AttackStepsLeft == effects.AttackSteps, effects.Coins),
                Is.EqualTo(((4, true), (5, false), true, true, true, 1.0)));
        }

        [Test]
        [Description("spec 017 D-08: 止めている間に赤7で倒した敵もドロップして消える")]
        public void Enemy_Killed_While_Stopped_Drops_And_Is_Removed()
        {
            var field = Create("0,rich,S1,g,0\n");
            field.Advance(1);

            field.ApplySlot(SlotSymbol.Red7);
            field.AdvanceEffectDelays(60);

            Assert.That((field.Enemies.Count, field.DroppedCoins > 0), Is.EqualTo((0, true)));
        }

        [Test]
        [Description("spec 017: 正本の slot_rules.csv のリールの演出は1本 0.5 秒、余韻は 0.6 秒、盤面の演出の間は 1 秒")]
        public void Project_Align_Turn_Timings()
        {
            var rules = SlotRules.Load(SlotTestRules.ProjectTable(SlotRules.FileName));

            Assert.That((rules.ReelLineSeconds, rules.AlignTurnTailSeconds, rules.LineGapSeconds), Is.EqualTo((0.5, 0.6, 1.0)));
        }
    }
}
