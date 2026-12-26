using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnitySlotTower.Core.Battle;
using UnitySlotTower.Core.Data;
using UnitySlotTower.Core.Run;

namespace UnitySlotTower.Tests.EditMode.Data
{
    [Description("spec 039 AC-001: スロットを回したくなる敵の編成（実データ）")]
    public sealed class SlotChanceTests
    {
        private Dictionary<string, string> _files;

        [OneTimeSetUp]
        public void SetUp() => _files = TablePaths.ReadAll();

        private CsvTable Table(string name) => CsvParser.Parse(name, _files[name]);

        private List<CsvRow> Rows(int stage, int pattern) => Table(WaveSchedule.FileName).Rows
            .Where(r => r.GetInt("stage") == stage && r.GetInt("pattern") == pattern).ToList();

        private static bool IsEnemy(CsvRow row, string enemy) => row.Get("enemy_id") == enemy;

        [Test]
        [Description("FR-001・FR-002: ステージ3は開始と同時に来て、前半は3体ずつ、ウェーブ4は6体の群れ、ウェーブ5は2つの口から6体ずつ")]
        public void Stage_3_Starts_At_Once_And_Ends_In_Swarms([Values(1, 2, 3)] int pattern)
        {
            var rows = Rows(3, pattern);
            Assert.That(rows.Where(r => r.GetInt("wave") == 1).Min(r => r.GetDouble("time")), Is.Zero);
            Assert.That(rows.Where(r => r.GetInt("wave") <= 3).All(r => r.GetInt("count") == 3), Is.True);
            var last = rows.Where(r => r.GetInt("wave") >= 4).ToList();
            Assert.That(last.All(r => r.GetInt("count") == 6 && r.GetDouble("interval") <= 0.7), Is.True);
            Assert.That((last.Count(r => r.GetInt("wave") == 4), last.Where(r => r.GetInt("wave") == 5).Select(r => r.Get("spawn")).Distinct().Count()),
                Is.EqualTo((1, 2)));
        }

        [Test]
        [Description("FR-004〜FR-006: 重装は近接の半分以下の速さで、ステージ4・5は1回、6〜8は2回、5〜6体の群れで来る。ボスのウェーブには出ない")]
        public void Heavies_Come_In_Slow_Groups([Values(4, 5, 6, 7, 8)] int stage, [Values(1, 2, 3)] int pattern)
        {
            var enemies = EnemyTable.Load(Table(EnemyTable.FileName));
            Assert.That(enemies.Get("heavy").MoveSpeed, Is.LessThanOrEqualTo(enemies.Get("melee").MoveSpeed / 2));
            var rows = Rows(stage, pattern);
            var heavy = rows.Where(r => IsEnemy(r, "heavy")).ToList();
            Assert.That(heavy.Count, Is.EqualTo(stage <= 5 ? 1 : 2));
            Assert.That(heavy.All(r => r.GetInt("count") >= 5 && r.GetInt("count") <= 6 && r.GetDouble("interval") <= 2), Is.True);
            Assert.That(heavy.Any(h => rows.Any(r => r.GetBool("is_boss") && r.GetInt("wave") == h.GetInt("wave"))), Is.False);
        }

        [Test]
        [Description("FR-007・FR-008: ステージ4〜8の飛行は5〜6体の群れで体力2倍、ステージ5〜8では重装の群れが歩いている間に1回は来る")]
        public void Flyers_Come_In_Tough_Groups_Over_The_Heavies([Values(4, 5, 6, 7, 8)] int stage, [Values(1, 2, 3)] int pattern)
        {
            var rows = Rows(stage, pattern);
            var air = rows.Where(r => IsEnemy(r, "air")).ToList();
            Assert.That(air, Is.Not.Empty);
            Assert.That(air.All(r => r.GetInt("count") >= 5 && r.GetInt("count") <= 6 && r.GetDouble("interval") <= 0.7), Is.True);
            if (stage >= 5)
            {
                Assert.That(air.Any(a => rows.Any(h => IsEnemy(h, "heavy") && h.GetInt("wave") == a.GetInt("wave") &&
                    a.GetDouble("time") >= h.GetDouble("time") && a.GetDouble("time") <= h.GetDouble("time") + 20)), Is.True);
            }
        }

        [Test]
        [Description("FR-007: 空中の敵の体力の倍率はステージ4から2倍、ステージ1〜3は変えない。地上の敵には掛けない")]
        public void Only_Flyers_From_Stage_4_Are_Tougher()
        {
            var stages = StageTable.Load(Table(StageTable.FileName));
            var enemies = EnemyTable.Load(Table(EnemyTable.FileName));
            foreach (var stage in stages.Stages)
            {
                Assert.That((stage.HpRateOf(enemies.Get("air")), stage.HpRateOf(enemies.Get("melee"))),
                    Is.EqualTo((stage.EnemyHpRate * (stage.Number >= 4 ? 2 : 1), stage.EnemyHpRate)), $"ステージ {stage.Number}");
            }
        }

        [TestCase(3, 1200, 0.35)]
        [TestCase(4, 3050, 0.1)]
        [TestCase(5, 2500, 0.1)]
        [TestCase(6, 3050, 0.1)]
        [TestCase(7, 3000, 0.1)]
        [TestCase(8, 4000, 0.1)]
        [Description("FR-009: 敵が落とす所持金の合計は前の編成の±10%（ステージ3は+35%まで）")]
        public void Money_Per_Stage_Stays_Close(int stage, int before, double tolerance)
        {
            var enemies = EnemyTable.Load(Table(EnemyTable.FileName));
            for (var pattern = 1; pattern <= 3; pattern++)
            {
                var money = Rows(stage, pattern).Sum(r => r.GetInt("count") * enemies.Get(r.Get("enemy_id")).MoneyMin);
                Assert.That(money, Is.InRange(before * 0.9, before * (1 + tolerance)), $"パターン {pattern}");
            }
        }
    }
}
