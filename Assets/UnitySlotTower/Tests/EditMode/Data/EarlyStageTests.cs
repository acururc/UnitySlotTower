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
        [Description("spec 039 AC-002: 所持金0・コイン0で来ても ¥860 から始まり、戦士と盾は選べず、弓を1段強化して足していけば守り切れる（詰みがない）")]
        public void Stage_3_Can_Be_Held_From_The_Minimum_Money(int pattern)
        {
            var (run, state) = StartStage3(pattern, 1, 0);
            Assert.That((state.Money.Coins, run.Deployment.Select("sword"), run.Deployment.Select("tank")),
                Is.EqualTo((860, SummonResult.NoTile, SummonResult.NoTile)));

            Fight(run, int.MaxValue, true);
            Assert.That(run.Phase, Is.EqualTo(WavePhase.Completed), $"守り切れない（残りライフ {state.Life}、残りの敵 {run.RemainingEnemies}）");
        }

        [Test]
        [Description("spec 039 AC-002: 弓2体を置いて放置すると、弓を3段まで強化していても負ける")]
        public void Stage_3_Is_Lost_With_Two_Idle_Archers([Values(1, 2, 3)] int pattern, [Values(1, 2, 3)] int level)
        {
            var (run, state) = StartStage3(pattern, level, 1000);
            Fight(run, 2, false);
            Assert.That(run.Phase, Is.EqualTo(WavePhase.GameOver), $"残りライフ {state.Life}");
        }

        private (BattleNodeRun Run, RunState State) StartStage3(int pattern, int archerLevel, int money)
        {
            var config = GameConfig.Load(Table(GameConfig.FileName));
            var units = UnitTable.Load(Table(UnitTable.FileName));
            var state = new RunState(config, UnitUpgradeTable.Load(Table(UnitUpgradeTable.FileName), units),
                SlotRules.Load(Table(SlotRules.FileName)));
            state.Money.Reset(99999);
            for (var i = 1; i < archerLevel; i++) Assert.That(state.Upgrades.TryUpgrade("archer"), Is.EqualTo(UpgradeResult.Upgraded));
            state.AdvanceStage();
            state.AdvanceStage();
            var stage = Stage(3);
            state.Money.Reset(money);
            state.Coins.Reset(0);
            state.EnsureMoney(stage.MinMoney);
            var map = Map(stage.MapId);
            _ranges = UnitRanges.Load(Table(UnitRanges.FileName), units);
            return (new BattleNodeRun(config, units, _ranges, state, stage, false, map,
                new WaveProgress(Schedule(3, pattern, map), stage.Mode, config.WaveGapSeconds), new SeededRandom(1)), state);
        }

        private UnitRanges _ranges;

        // 置けるだけ弓を置く（placeLimit 体まで）。upgradeFirst なら1体置いた後、先に1段強化してから足す。
        private void Fight(BattleNodeRun run, int placeLimit, bool upgradeFirst)
        {
            var placed = 0;
            for (var i = 0; i < 300 * SimulationClock.StepsPerSecond && run.Phase != WavePhase.Completed && run.Phase != WavePhase.GameOver; i++)
            {
                if (run.Phase == WavePhase.Fighting && i % 30 == 0 && placed < placeLimit)
                {
                    if (upgradeFirst && placed > 0 && run.Upgrades.Level("archer") == 1)
                    {
                        run.Deployment.Upgrade("archer");
                    }
                    else
                    {
                        var before = run.Field.Units.Count;
                        PlaceArcher(run, _ranges);
                        if (run.Field.Units.Count > before) placed++;
                    }
                }

                run.Advance(1);
            }
        }

        // 買えるなら、2本の経路のマスを一番多く射程に入れる空いた高台へ弓を置く（もう届いているマスは軽く数えて散らす。同じなら本拠地に近いほう）。
        private static void PlaceArcher(BattleNodeRun run, UnitRanges ranges)
        {
            if (run.Deployment.Select("archer") != SummonResult.Summoned) return;
            var route = run.Map.Paths.SelectMany(p => p.Cells).ToList();
            var worth = route.Select(c => 1.0 / (1 + 0.5 * run.Field.Units.Count(u => u.RangeCells.Contains(c)))).ToList();
            var best = (Score: 0.0, Cell: default(GridPoint), Facing: Facing.Right);
            for (var x = 0; x < run.Map.Width; x++)
            {
                for (var y = 0; y < run.Map.Height; y++)
                {
                    var cell = new GridPoint(x, y);
                    if (!run.Deployment.CanPlace(cell)) continue;
                    foreach (var facing in new[] { Facing.Right, Facing.Left, Facing.Up, Facing.Down })
                    {
                        var range = ranges.CellsFrom("archer", cell, facing);
                        var score = route.Select((c, i) => range.Contains(c) ? worth[i] : 0).Sum();
                        if (score > best.Score + 1e-9 || (System.Math.Abs(score - best.Score) < 1e-9 && x > best.Cell.X)) best = (score, cell, facing);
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
