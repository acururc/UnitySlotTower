using System.Linq;
using NUnit.Framework;
using UnitySlotTower.Core.Battle;
using UnitySlotTower.Core.Data;
using UnitySlotTower.Core.Run;
using UnitySlotTower.Tests.EditMode.Data;

namespace UnitySlotTower.Tests.EditMode.Battle
{
    /// <summary>
    /// 中ボス・最終ボス（FR-030, AC-010）。中ボスは固有行動なしで強いステータスだけ、最終ボスは範囲攻撃を持つ（2026-10-30 ユーザー決定）。
    /// 範囲攻撃は <see cref="BattleFixtures"/> の quaker（(0,0) から動かず、2 秒ごとに半径 1.5 マスへ攻撃力 500）で見る。
    /// 味方の防御は剣士・弓とも 50 なので、1 回の範囲攻撃で 450 減る。
    /// </summary>
    public sealed class BossTests
    {
        private const string Quaker = "0,quaker,S1,g,1\n";

        private static Battlefield FieldWithQuaker() => BattleFixtures.CreateField(Quaker);

        [Test]
        public void Area_Attack_Hits_Every_Unit_Within_Its_Radius()
        {
            var field = FieldWithQuaker();
            var units = BattleFixtures.LoadUnits();
            var sword = field.AddUnit(units.Get("sword"), new GridPoint(1, 0), Facing.Right);
            var near = field.AddUnit(units.Get("archer"), new GridPoint(1, 1), Facing.Right);
            var far = field.AddUnit(units.Get("archer"), new GridPoint(3, 1), Facing.Right);

            field.Advance(120);

            Assert.That((sword.Hp, near.Hp, far.Hp), Is.EqualTo((750, 250, 700)));
        }

        [Test]
        public void First_Area_Attack_Comes_One_Interval_After_Spawning()
        {
            var field = FieldWithQuaker();
            var sword = field.AddUnit(BattleFixtures.LoadUnits().Get("sword"), new GridPoint(1, 0), Facing.Right);

            field.Advance(119);

            Assert.That(sword.Hp, Is.EqualTo(1200));
        }

        [Test]
        public void Area_Attack_Repeats_Every_Interval()
        {
            var field = FieldWithQuaker();
            var sword = field.AddUnit(BattleFixtures.LoadUnits().Get("sword"), new GridPoint(1, 0), Facing.Right);

            field.Advance(240);

            Assert.That(sword.Hp, Is.EqualTo(300));
        }

        [Test]
        [Description("味方の攻撃と同じく、対象がないあいだは間隔を消費せず、入った瞬間に撃つ")]
        public void Area_Attack_Waits_For_A_Unit_In_Its_Radius()
        {
            var field = FieldWithQuaker();
            field.Advance(300);
            var sword = field.AddUnit(BattleFixtures.LoadUnits().Get("sword"), new GridPoint(1, 0), Facing.Right);

            field.Advance(1);

            Assert.That(sword.Hp, Is.EqualTo(750));
        }

        [Test]
        public void Area_Attack_Without_Interval_Is_A_Load_Error()
        {
            var text = BattleFixtures.Enemies.Replace("500,1.5,2\n", "500,1.5,0\n");

            var ex = Assert.Throws<CsvFormatException>(() => EnemyTable.Load(CsvParser.Parse(EnemyTable.FileName, text)));

            Assert.That((ex.Error.Line, ex.Error.Column), Is.EqualTo((11, 19)));
        }

        private static EnemyTable ProjectEnemies() =>
            EnemyTable.Load(CsvParser.Parse(EnemyTable.FileName, TablePaths.ReadAll()[EnemyTable.FileName]));

        [Test]
        [Description("FR-030 / plan 5章: ボスはブロック消費2以上。中ボスは固有行動なし、最終ボスは範囲攻撃")]
        public void Project_Bosses_Block_Heavily_And_Only_The_Final_Boss_Has_An_Area_Attack()
        {
            var enemies = ProjectEnemies();
            var mid = enemies.Get("mid_boss");
            var final = enemies.Get("final_boss");

            Assert.That((mid.BlockCost >= 2, final.BlockCost >= 2, mid.HasAreaAttack, final.HasAreaAttack),
                Is.EqualTo((true, true, false, true)));
        }

        [Test]
        [Description("plan 16.2・17.1: 中ボスはコインなし・所持金 100% で 120 円、最終ボスは落とさない")]
        public void Project_Boss_Drops_Follow_Plan()
        {
            var enemies = ProjectEnemies();
            var mid = enemies.Get("mid_boss");
            var final = enemies.Get("final_boss");

            Assert.That((mid.CoinRate, mid.MoneyRate, mid.MoneyMin, mid.MoneyMax, final.CoinRate, final.MoneyRate),
                Is.EqualTo((0.0, 1.0, 200, 200, 0.0, 0.0)));
        }

        [Test]
        [Description("AC-010 / plan 4章: 最終ボスがゴールに着けば全ライフを失いゲームオーバー")]
        public void Project_Final_Boss_Takes_All_Life_At_The_Goal()
        {
            var tables = TablePaths.ReadAll();
            var life = GameConfig.Load(CsvParser.Parse(GameConfig.FileName, tables[GameConfig.FileName])).Life;

            Assert.That(ProjectEnemies().Get("final_boss").LifeDamage, Is.GreaterThanOrEqualTo(life));
        }

        [TestCase(4, "mid_boss", 7)]
        [TestCase(8, "final_boss", 10)]
        [Description("FR-104・spec 034 FR-008: ボスは最後のウェーブに1体だけで、どの出現パターンでも護衛が一緒に来る（最後に1体だけ残らない）。最初の護衛は1秒以内、最後の護衛はボスが本拠地に着く前に追いつく")]
        public void Project_Bosses_Come_With_Escorts(int stageNumber, string bossId, int escorts)
        {
            var tables = TablePaths.ReadAll();
            var paths = CsvParser.Parse(BattleMap.PathsFileName, tables[BattleMap.PathsFileName]);
            var waves = CsvParser.Parse(WaveSchedule.FileName, tables[WaveSchedule.FileName]);
            var stage = StageTable.Load(CsvParser.Parse(StageTable.FileName, tables[StageTable.FileName])).Get(stageNumber);
            var map = BattleMap.Load(stage.MapId, tables[BattleMap.MapFileName(stage.MapId)], paths);
            var patterns = WaveSchedule.PatternCount(waves, stageNumber);
            Assert.That(patterns, Is.GreaterThan(1));
            for (var pattern = 1; pattern <= patterns; pattern++)
            {
                var spawns = WaveSchedule.Load(waves, stageNumber, map, ProjectEnemies(), null, pattern).Spawns;
                var boss = spawns.Single(s => s.IsBoss);
                var after = spawns.Where(s => !s.IsBoss && s.Wave == boss.Wave && s.Time >= boss.Time).ToArray();
                var travel = (boss.Path.Cells.Count - 1) / boss.Enemy.MoveSpeed;

                Assert.That((boss.Enemy.Id, after.Length), Is.EqualTo((bossId, escorts)), $"パターン {pattern}");
                Assert.That(after.Min(s => s.Time) - boss.Time, Is.LessThanOrEqualTo(1), $"パターン {pattern}");
                Assert.That(after.Max(s => s.Time) - boss.Time, Is.LessThan(travel), $"パターン {pattern}");
            }
        }
    }
}
