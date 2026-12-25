using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnitySlotTower.Core.Battle;
using UnitySlotTower.Core.Data;
using UnitySlotTower.Core.Run;
using UnitySlotTower.Core.Simulation;
using UnitySlotTower.Core.Slot;

namespace UnitySlotTower.Tests.EditMode.Data
{
    [Description("spec 031 AC-001〜AC-003: 序盤3ステージの実データ")]
    public sealed class EarlyStageTests
    {
        private Dictionary<string, string> _files;

        [SetUp]
        public void SetUp() => _files = TablePaths.ReadAll();

        private CsvTable Table(string name) => CsvParser.Parse(name, _files[name]);

        private StageDefinition Stage(int number) => StageTable.Load(Table(StageTable.FileName)).Get(number);

        private BattleMap Map(string id) => BattleMap.Load(id, _files[BattleMap.MapFileName(id)], Table(BattleMap.PathsFileName));

        private WaveSchedule Schedule(int stage, int pattern, BattleMap map) => WaveSchedule.Load(Table(WaveSchedule.FileName), stage, map,
            EnemyTable.Load(Table(EnemyTable.FileName)), Table(WaveSchedule.StageWavesFileName), pattern);

        [Test]
        [Description("FR-001: 崩れると真ん中の道だけが残り、上下の道は高台、その外は置けないマスになる。通るはずの敵の経路は同じ実体のまま")]
        public void Stage_1_Collapses_Into_One_Road()
        {
            var map = Map(Stage(1).MapId);
            var center = map.FindPath("first_g2");
            map.CollapseInto(Map(Stage(1).CollapseMapId));

            Assert.That(map.Paths, Is.EqualTo(new[] { center }));
            for (var x = 0; x < map.Width; x++)
            {
                Assert.That(Enumerable.Range(0, map.Height).Where(y => y != 2).Select(y => map.TileAt(new GridPoint(x, y))),
                    Is.EqualTo(new[] { MapTile.Blocked, MapTile.HighGround, MapTile.HighGround, MapTile.Blocked }), $"列 {x}");
                Assert.That(map.SpawnNumberAt(new GridPoint(x, 1)) + map.SpawnNumberAt(new GridPoint(x, 3)), Is.EqualTo(0));
            }
        }

        [Test]
        [Description("FR-001: 崩れた後のマップに後のウェーブの経路がなければ検証で弾く")]
        public void Collapse_Map_Without_The_Remaining_Path_Fails_Validation()
        {
            _files[WaveSchedule.FileName] = _files[WaveSchedule.FileName].Replace("1,2,0,melee,S2,first_g2,", "1,2,0,melee,S1,first_g1,");

            Assert.That(GameDataValidator.ValidateAll(_files).Errors.Select(e => e.Message), Has.Some.Contains("'first_g1' が 'first_after' にない"));
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [Description("FR-004・FR-005: ステージ2の飛行は最後のウェーブの最後の3体だけで、本拠地まで20秒以上かかる")]
        public void Stage_2_Ends_With_Three_Slow_Winding_Flyers(int pattern)
        {
            var schedule = Schedule(2, pattern, Map(Stage(2).MapId));
            var air = schedule.Spawns.Where(s => s.Enemy.IsAir).ToArray();
            var last = schedule.Waves[schedule.Waves.Count - 1];

            Assert.That(air.Length, Is.EqualTo(3));
            Assert.That(last.Spawns.Skip(last.Spawns.Count - 3).All(s => s.Enemy.IsAir), Is.True, "飛行が最後に出ない");
            Assert.That(air.All(s => (s.Path.Cells.Count - 1) / s.Enemy.MoveSpeed >= 20), Is.True, "20秒より早く着く");
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [Description("FR-006: ステージ3は飛行だけで、地上の置き場所がない")]
        public void Stage_3_Is_All_Air_On_A_Roof(int pattern)
        {
            var map = Map(Stage(3).MapId);

            Assert.That((map.HasTile(MapTile.Ground), map.HasTile(MapTile.HighGround)), Is.EqualTo((false, true)));
            Assert.That(Schedule(3, pattern, map).Spawns.All(s => s.Enemy.IsAir), Is.True);
        }

        [TestCase("sword", 2, false)]
        [TestCase("sword", 3, true)]
        [TestCase("tank", 1, true)]
        [Description("spec 037 AC-002: 最終ボスを止められるのはタンクと、強化3段目からの剣士")]
        public void Final_Boss_Is_Held_Only_By_Enough_Block(string unitId, int level, bool held)
        {
            var units = UnitTable.Load(Table(UnitTable.FileName));
            var upgrades = UnitUpgradeTable.Load(Table(UnitUpgradeTable.FileName), units);
            var boss = EnemyTable.Load(Table(EnemyTable.FileName)).Get("final_boss");
            Assert.That(upgrades.Get(unitId, level).BlockOf(units.Get(unitId)) >= boss.BlockCost, Is.EqualTo(held));
        }

        [TestCase(0, 300)]
        [TestCase(299, 300)]
        [TestCase(300, 300)]
        [TestCase(450, 450)]
        [Description("spec 031 FR-016: ステージ2の開始時、所持金が ¥300 未満なら ¥300 まで補い、それ以上なら変えない")]
        public void Stage_2_Starts_With_At_Least_300(int carried, int expected)
        {
            var units = UnitTable.Load(Table(UnitTable.FileName));
            var state = new RunState(GameConfig.Load(Table(GameConfig.FileName)),
                UnitUpgradeTable.Load(Table(UnitUpgradeTable.FileName), units), SlotRules.Load(Table(SlotRules.FileName)));
            state.Money.Reset(carried);
            state.EnsureMoney(Stage(2).MinMoney);
            Assert.That(state.Money.Coins, Is.EqualTo(expected));
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [Description("FR-008・FR-009: 所持金0で来ても ¥240 から始まり、戦士と盾は選べず、スロットなしでも弓を足していけば守り切れる")]
        public void Stage_3_Can_Be_Held_From_The_Minimum_Money(int pattern)
        {
            var config = GameConfig.Load(Table(GameConfig.FileName));
            var units = UnitTable.Load(Table(UnitTable.FileName));
            var ranges = UnitRanges.Load(Table(UnitRanges.FileName), units);
            var rules = SlotRules.Load(Table(SlotRules.FileName));
            var state = new RunState(config, UnitUpgradeTable.Load(Table(UnitUpgradeTable.FileName), units), rules);
            state.AdvanceStage();
            state.AdvanceStage();
            state.Money.Reset(0);
            var stage = Stage(3);
            state.EnsureMoney(stage.MinMoney);
            Assert.That(state.Money.Coins, Is.EqualTo(240));

            var map = Map(stage.MapId);
            var run = new BattleNodeRun(config, units, ranges, state, stage, false, map,
                new WaveProgress(Schedule(3, pattern, map), stage.Mode, config.WaveGapSeconds), new SeededRandom(1));
            Assert.That((run.Deployment.Select("sword"), run.Deployment.Select("tank")), Is.EqualTo((SummonResult.NoTile, SummonResult.NoTile)));

            var log = new List<string>();
            run.Field.UnitFell += u => log.Add($"{run.Field.Tick / 60}秒 {u.Cell} の弓が倒れた");
            run.Field.EnemyDefeated += (e, m, c) => log.Add($"{run.Field.Tick / 60}秒 撃破");
            run.Field.BaseReached += c => log.Add($"{run.Field.Tick / 60}秒 到達");
            for (var i = 0; i < 300 * SimulationClock.StepsPerSecond && run.Phase != WavePhase.Completed && run.Phase != WavePhase.GameOver; i++)
            {
                if (run.Phase == WavePhase.Fighting && i % 30 == 0) PlaceArcher(run, ranges);
                run.Advance(1);
            }

            TestContext.WriteLine($"パターン {pattern}: 残りライフ {state.Life}、所持金 {state.Money.Coins}、弓 {run.Field.Units.Count}");
            Assert.That(run.Phase, Is.EqualTo(WavePhase.Completed), $"守り切れない（残りライフ {state.Life}、残りの敵 {run.RemainingEnemies}、倒れずに残った弓 {run.Field.Units.Count}）{string.Join(" / ", log)}");
            Assert.That(state.Life, Is.GreaterThanOrEqualTo(5), "スロットなしでは余裕がなさすぎる");
        }

        // 買えるなら、2本の経路のマスを一番多く射程に入れる空いた高台へ弓を置く（同じなら本拠地に近いほう: 合流する所に固める）。
        private static void PlaceArcher(BattleNodeRun run, UnitRanges ranges)
        {
            if (run.Deployment.Select("archer") != SummonResult.Summoned) return;
            var route = run.Map.Paths.SelectMany(p => p.Cells).ToList();
            var best = (Score: 0, Cell: default(GridPoint), Facing: Facing.Right);
            for (var x = 0; x < run.Map.Width; x++)
            {
                for (var y = 0; y < run.Map.Height; y++)
                {
                    var cell = new GridPoint(x, y);
                    if (!run.Deployment.CanPlace(cell)) continue;
                    foreach (var facing in new[] { Facing.Right, Facing.Left, Facing.Up, Facing.Down })
                    {
                        var range = ranges.CellsFrom("archer", cell, facing);
                        var score = route.Count(c => range.Contains(c));
                        if (score > best.Score || (score == best.Score && x > best.Cell.X)) best = (score, cell, facing);
                    }
                }
            }

            if (best.Score == 0)
            {
                run.Deployment.Cancel();
                return;
            }

            run.Deployment.SetCursor(best.Cell);
            run.Deployment.ChooseCell();
            run.Deployment.SetFacing(best.Facing);
            run.Deployment.Confirm();
        }
    }
}
