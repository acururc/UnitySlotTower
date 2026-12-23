using System.Text.RegularExpressions;
using NUnit.Framework;
using UnitySlotTower.Core.Battle;
using UnitySlotTower.Core.Data;
using UnitySlotTower.Core.Run;
using UnitySlotTower.Core.Simulation;
using UnitySlotTower.Tests.EditMode.Data;
using UnitySlotTower.Tests.EditMode.Slot;

namespace UnitySlotTower.Tests.EditMode.Battle
{
    /// <summary>spec 011 AC-005 の Core 部分: 見せ場のウェーブを出し終わると戦闘が止まり、解くまで進まない。</summary>
    public sealed class SlotShowcaseTests
    {
        private const int Second = 60;

        // ウェーブ1: melee 1体。ウェーブ2（見せ場）: melee 3体を0.5秒おき。
        // enemy を変えると両方のウェーブがその敵になる（rich: HP1・必ずコイン2〜3枚）。sword なら (1,0) 右向きに剣士を置く。
        private static Battlefield Create(bool showcase = true, string enemy = null, bool sword = false)
        {
            var stageWaves = "stage,wave,start_after,slot_showcase\n1,1,0,0\n" + $"1,2,0,{(showcase ? 1 : 0)}\n";
            var schedule = WaveSchedule.Load(
                CsvParser.Parse(WaveSchedule.FileName, BattleFixtures.StagedWavesHeader +
                    Regex.Replace($"1,0,{enemy ?? "fodder"},S1,g,0,1,0\n2,0,{enemy ?? "melee"},S1,g,0,3,0.5\n", "^(?=.)", "1,", RegexOptions.Multiline)),
                1, BattleFixtures.LoadMap(), BattleFixtures.LoadEnemies(),
                CsvParser.Parse(WaveSchedule.StageWavesFileName, stageWaves));
            var field = new Battlefield(new WaveProgress(schedule, WaveMode.Clear, 1), BattleFixtures.LoadRanges(), 10,
                new SeededRandom(1), new SlotEffects(SlotTestRules.Create()));
            if (sword)
            {
                field.AddUnit(BattleFixtures.LoadUnits().Get("sword"), new GridPoint(1, 0), Facing.Right);
            }

            return field;
        }

        [Test]
        [Description("FR-031: 見せ場のウェーブを出し終わると止まり、通知は1回。止まっている間は Advance しても何も動かない")]
        public void Battle_Holds_After_The_Showcase_Wave_Is_Emitted()
        {
            var field = Create();
            var held = 0;
            field.ShowcaseHeld += () => held++;

            for (var i = 0; i < 20 * Second && !field.IsShowcaseHolding; i++)
            {
                field.Advance(1);
            }

            var tick = field.Tick;
            var distance = field.Enemies[0].Distance;
            field.Advance(5 * Second);

            Assert.That((field.IsShowcaseHolding, held, field.Enemies.Count, field.Waves.Unspawned),
                Is.EqualTo((true, 1, 3, 0)));
            Assert.That((field.Tick, field.Enemies[0].Distance), Is.EqualTo((tick, distance)));
        }

        [Test]
        [Description("FR-031/033: 解くと進み、同じ戦闘ではもう止まらない")]
        public void Release_Resumes_And_Does_Not_Hold_Again()
        {
            var field = Create();
            for (var i = 0; i < 20 * Second && !field.IsShowcaseHolding; i++)
            {
                field.Advance(1);
            }

            var tick = field.Tick;
            field.ReleaseShowcase();
            field.Advance(Second);

            Assert.That((field.IsShowcaseHolding, field.ShowcaseStarted, field.Tick), Is.EqualTo((false, true, tick + Second)));
        }

        private static void AdvanceUntilHeld(Battlefield field)
        {
            for (var i = 0; i < 20 * Second && !field.IsShowcaseHolding; i++)
            {
                field.Advance(1);
            }
        }


        [Test]
        [Description("spec 015 FR-005, FR-006, AC-008: 見せ場の群れは落とさず、全滅するまで見せ場は終わらない（配置の止め）。普通のウェーブの敵は落とす")]
        public void Showcase_Enemies_Drop_Nothing_And_Pending_Until_All_Defeated()
        {
            var field = Create(enemy: "rich", sword: true);
            var drops = new System.Collections.Generic.List<(bool, int)>();
            field.EnemyDefeated += (enemy, money, coins) => drops.Add((enemy.FromShowcase, money + coins));

            AdvanceUntilHeld(field);
            Assert.That((field.IsShowcasePending, field.Enemies.Count > 0), Is.EqualTo((true, true)), "見せ場の群れが場にいない");
            Assert.That(field.Enemies, Has.All.Matches<BattleEnemy>(e => e.FromShowcase));
            field.ReleaseShowcase();
            Assert.That(field.IsShowcasePending, Is.True, "群れが残っているのに終わった");
            field.Advance(20 * Second);

            // ウェーブ1（見せ場でない）の1体は落とし、見せ場の3体は落とさない。
            Assert.That(drops.Count, Is.EqualTo(4), "4体とも剣士に倒されていない");
            Assert.That((drops[0].Item1, drops[0].Item2 > 0), Is.EqualTo((false, true)));
            Assert.That(drops.GetRange(1, 3), Has.All.EqualTo((true, 0)));
            Assert.That((field.IsShowcasePending, field.ShowcaseFinished), Is.EqualTo((false, true)));
        }

        [Test]
        [Description("spec 015 FR-007, AC-008: 見せ場の群れが全滅すると、青7の停止と黄7の毒が発動待ちも含めて消える（ほかの効果は残る）")]
        public void Showcase_End_Clears_Stop_And_Poison()
        {
            // 群れ（HP1）は止まったまま毒で倒れる。
            var field = Create(enemy: "rich");
            var ended = 0;
            field.ShowcaseEnded += () => ended++;
            AdvanceUntilHeld(field);
            field.ReleaseShowcase();
            field.Effects.StartStop(3);
            field.Effects.QueueStop(3);
            field.Effects.StartPoison(3);
            field.Effects.QueuePoison(3);
            field.Effects.StartAttack(3);
            for (var i = 0; i < 20 * Second && ended == 0; i++)
            {
                field.Advance(1);
            }

            Assert.That(field.Enemies.Count, Is.EqualTo(0), "群れが全滅しない");

            Assert.That((ended, field.Effects.IsStopped, field.Effects.IsStopPending, field.Effects.IsPoisoned, field.Effects.IsPoisonPending, field.Effects.IsAttackUp),
                Is.EqualTo((1, false, false, false, false, true)));
        }

        [Test]
        [Description("spec 031 FR-001・FR-002: 群れの全滅から CollapseSteps の間は戦闘も時計も進まず、見せ場も終わらない。CollapseImpactSteps でマップが1回だけ変わる")]
        public void Collapse_Holds_The_Battle_And_The_Lock_Until_It_Ends()
        {
            var field = Create(enemy: "rich", sword: true);
            field.CollapseSteps = 120;
            field.CollapseImpactSteps = 66;
            var log = new System.Collections.Generic.List<string>();
            field.CollapseStarted += () => log.Add("start");
            field.MapCollapsed += () => log.Add("impact");
            field.ShowcaseEnded += () => log.Add("end");
            AdvanceUntilHeld(field);
            field.ReleaseShowcase();
            for (var i = 0; i < 20 * Second && !field.IsCollapsing; i++)
            {
                field.Advance(1);
            }

            var tick = field.Tick;
            Assert.That((field.IsCollapsing, field.IsShowcasePending, string.Join(",", log)), Is.EqualTo((true, true, "start")));
            field.Advance(65);
            Assert.That((log.Count, field.CollapseFall < 1), Is.EqualTo((1, true)), "早く落ちる");
            field.Advance(1);
            Assert.That((string.Join(",", log), field.CollapseFall, field.IsShowcasePending), Is.EqualTo(("start,impact", 1d, true)));
            field.Advance(53);
            Assert.That((field.IsCollapsing, field.Tick), Is.EqualTo((true, tick)), "崩れている間に戦闘が進む");
            field.Advance(1);
            Assert.That((field.IsCollapsing, field.IsShowcasePending, string.Join(",", log)), Is.EqualTo((false, false, "start,impact,end")));
            field.Advance(10);
            Assert.That((field.Tick, log.Count), Is.EqualTo((tick + 10, 3)));
        }

        [TestCase(false)]
        [TestCase(true)]
        [Description("spec 031 FR-001・FR-002: 見せ場の赤7が当たった瞬間に崩れ始め（揃いのターンの間も進む）、建物が落ちると残った群れが一度に倒れてからマップが変わる")]
        public void Red_Strike_Starts_The_Collapse_And_The_Impact_Crushes_The_Rest(bool alignTurn)
        {
            var field = Create();
            field.CollapseSteps = 96;
            field.CollapseImpactSteps = 42;
            var leftAtImpact = -1;
            var starts = 0;
            var drops = 0;
            field.CollapseStarted += () => starts++;
            field.MapCollapsed += () => leftAtImpact = field.Enemies.Count;
            field.EnemyDefeated += (enemy, money, coins) => drops += money + coins;
            AdvanceUntilHeld(field);
            field.ReleaseShowcase();
            field.ApplySlot(UnitySlotTower.Core.Slot.SlotSymbol.Red7, 0.5);
            void Step(int steps)
            {
                if (alignTurn) field.AdvanceEffectDelays(steps);
                else field.Advance(steps);
            }

            for (var i = 0; i < 5 * Second && !field.IsCollapsing; i++) Step(1);
            Assert.That((field.IsCollapsing, field.Enemies.Count > 0), Is.EqualTo((true, true)), "赤7で崩れ始めない、または群れが先に全滅した");
            var left = field.Enemies.Count;
            Step(41);
            Assert.That((field.Enemies.Count, leftAtImpact), Is.EqualTo((left, -1)), "建物が落ちる前に倒れた");
            Step(1);
            Assert.That((field.Enemies.Count, leftAtImpact, drops), Is.EqualTo((0, 0, 0)), "落ちても群れが残る・お金を落とす");
            Step(54);
            field.Advance(Second);
            Assert.That((field.IsCollapsing, field.ShowcaseFinished, starts), Is.EqualTo((false, true, 1)));
        }

        [TestCase(false)]
        [TestCase(true)]
        [Description("spec 031 FR-001: 崩れた後も残る道の群れは建物では倒れず、停止したまま毒で倒れる。全滅するまで見せ場は終わらない")]
        public void Enemies_On_The_Surviving_Road_Die_By_Poison_After_The_Collapse(bool alignTurn)
        {
            var field = Create();
            field.CollapseSteps = 96;
            field.CollapseImpactSteps = 42;
            field.SurvivesCollapse = path => true;
            var ended = 0;
            field.ShowcaseEnded += () => ended++;
            AdvanceUntilHeld(field);
            field.ReleaseShowcase();
            field.Effects.StartStop(3);
            field.Effects.StartPoison(5);
            field.ApplySlot(UnitySlotTower.Core.Slot.SlotSymbol.Red7, 0.5);
            for (var i = 0; i < 5 * Second && !field.IsCollapsing; i++) Step(field, alignTurn, 1);
            var left = field.Enemies.Count;
            Assert.That((field.IsCollapsing, left > 0), Is.EqualTo((true, true)));
            Step(field, alignTurn, 96);
            Assert.That((field.IsCollapsing, field.Enemies.Count, field.IsShowcasePending, field.Effects.IsPoisoned, field.Effects.IsStopped, ended),
                Is.EqualTo((false, left, true, true, true, 0)), "建物で倒れた、または毒と停止が消えた");
            var tickedAt = -1L;
            field.PoisonTicked += () => tickedAt = field.Tick;
            for (var i = 0; i < 10 * Second && ended == 0; i++) field.Advance(1);
            Assert.That((ended, field.Enemies.Count, tickedAt > 0, field.Effects.IsPoisoned, field.Effects.IsStopped), Is.EqualTo((1, 0, true, false, false)));
        }

        private static void Step(Battlefield field, bool alignTurn, int steps)
        {
            if (alignTurn) field.AdvanceEffectDelays(steps);
            else field.Advance(steps);
        }

        [Test]
        [Description("テスト用に見せ場を無効にすると止まらず、配置も止めず、見せ場の群れは普通の敵（落とし、ライフを減らす）")]
        public void Disabled_Showcase_Never_Holds_Or_Locks()
        {
            var field = Create();
            field.DisableShowcase();

            field.Advance(20 * Second);

            Assert.That((field.IsShowcaseHolding, field.IsShowcasePending), Is.EqualTo((false, false)));
            Assert.That((field.Waves.StartedWaves, field.Life < 9), Is.EqualTo((2, true)), "ウェーブが進まない、または見せ場の群れが本拠地に着かない");
            Assert.That(field.Enemies, Has.None.Matches<BattleEnemy>(e => e.FromShowcase));
        }

        [Test]
        [Description("見せ場のないステージは止まらない")]
        public void Battle_Without_Showcase_Never_Holds()
        {
            var field = Create(showcase: false);

            field.Advance(20 * Second);

            Assert.That((field.IsShowcaseHolding, field.ShowcaseStarted), Is.EqualTo((false, false)));
        }

        [Test]
        [Description("spec 015 FR-001: 正本のステージ1はウェーブ1が見せ場で、ほかのステージに見せ場はない")]
        public void Project_Stage_One_Wave_One_Is_The_Only_Showcase()
        {
            var stageWaves = CsvParser.Parse(WaveSchedule.StageWavesFileName,
                System.IO.File.ReadAllText(System.IO.Path.Combine(TablePaths.Root, WaveSchedule.StageWavesFileName)));
            var showcases = 0;
            foreach (var row in stageWaves.Rows)
            {
                if (row.GetBool(WaveSchedule.SlotShowcaseColumn))
                {
                    showcases++;
                    Assert.That((row.GetInt("stage"), row.GetInt(WaveSchedule.WaveColumn)), Is.EqualTo((1, 1)));
                }
            }

            Assert.That(showcases, Is.EqualTo(1));
        }
    }
}
