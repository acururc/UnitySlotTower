using System.IO;
using NUnit.Framework;
using UnitySlotTower.Core.Battle;
using UnitySlotTower.Core.Data;
using UnitySlotTower.Core.Economy;
using UnitySlotTower.Tests.EditMode.Data;

namespace UnitySlotTower.Tests.EditMode.Battle
{
    [Description("FR-026: 種類ごとの段階的な強化と支払い")]
    public sealed class UnitUpgradeTests
    {
        // 表は BattleFixtures.Upgrades（sword: 3段階、archer: 2段階、tank は行がない）。
        private static UnitUpgradeTable LoadTable(string csv = BattleFixtures.Upgrades) =>
            BattleFixtures.LoadUpgrades(csv);

        [Test]
        public void Upgrade_Pays_The_Next_Level_Cost()
        {
            var wallet = new CoinWallet(100);
            var upgrades = new UnitUpgrades(LoadTable(), wallet);

            var result = upgrades.TryUpgrade("sword");

            Assert.That((result, upgrades.Level("sword"), wallet.Coins), Is.EqualTo((UpgradeResult.Upgraded, 2, 80)));
        }

        [Test]
        public void Next_Cost_Is_The_Cost_Of_The_Next_Level()
        {
            var upgrades = new UnitUpgrades(LoadTable(), new CoinWallet(100));
            upgrades.TryUpgrade("sword");

            Assert.That(upgrades.NextCost("sword"), Is.EqualTo(35));
        }

        [Test]
        public void Upgrade_Is_Rejected_When_Coins_Are_Short()
        {
            var wallet = new CoinWallet(19);
            var upgrades = new UnitUpgrades(LoadTable(), wallet);

            var result = upgrades.TryUpgrade("sword");

            Assert.That((result, upgrades.Level("sword"), wallet.Coins),
                Is.EqualTo((UpgradeResult.NotEnoughCoins, 1, 19)));
        }

        [Test]
        public void Upgrade_Is_Rejected_At_The_Max_Level()
        {
            var wallet = new CoinWallet(100);
            var upgrades = new UnitUpgrades(LoadTable(), wallet);
            upgrades.TryUpgrade("archer");

            var result = upgrades.TryUpgrade("archer");

            Assert.That((result, upgrades.Level("archer"), wallet.Coins, upgrades.NextCost("archer")),
                Is.EqualTo((UpgradeResult.MaxLevel, 2, 70, (int?)null)));
        }

        [Test]
        public void Unit_Without_Rows_Cannot_Be_Upgraded()
        {
            var upgrades = new UnitUpgrades(LoadTable(), new CoinWallet(100));

            Assert.That((upgrades.TryUpgrade("tank"), upgrades.Current("tank").AtkMult),
                Is.EqualTo((UpgradeResult.MaxLevel, 1.0)));
        }

        [Test]
        public void Upgrade_Changes_Only_That_Unit_Type()
        {
            var upgrades = new UnitUpgrades(LoadTable(), new CoinWallet(100));

            upgrades.TryUpgrade("sword");

            Assert.That((upgrades.Current("sword").HpMult, upgrades.Level("archer")), Is.EqualTo((1.5, 1)));
        }

        [Test]
        public void Missing_Level_Is_Rejected()
        {
            Assert.Throws<CsvFormatException>(() =>
                LoadTable("unit_id,level,hp_mult,atk_mult,def_mult,buff_mult,cost\nsword,1,1,1,1,1,0\nsword,3,2,1.5,3,1,35\n"));
        }

        [Test]
        public void Unknown_Unit_Is_Rejected()
        {
            Assert.Throws<CsvFormatException>(() =>
                LoadTable("unit_id,level,hp_mult,atk_mult,def_mult,buff_mult,cost\nghost,1,1,1,1,1,0\n"));
        }

        [Test]
        [Description("plan 5章: 段階1〜5、強化費用（段階2〜5）600 / 1000 / 1500 / 2200 円（2026-12-03 GAME_ANALYSIS 所見2で 400 / 700 / 1100 / 1600 から上げた）")]
        public void Project_Table_Has_Five_Levels_With_Planned_Costs_For_Every_Unit()
        {
            var units = UnitTable.Load(CsvParser.Parse(UnitTable.FileName,
                File.ReadAllText(Path.Combine(TablePaths.Root, UnitTable.FileName))));
            var table = UnitUpgradeTable.Load(CsvParser.Parse(UnitUpgradeTable.FileName,
                File.ReadAllText(Path.Combine(TablePaths.Root, UnitUpgradeTable.FileName))), units);

            foreach (var unit in units.All)
            {
                Assert.That(new[]
                    {
                        table.MaxLevel(unit.Id), table.Get(unit.Id, 2).Cost, table.Get(unit.Id, 3).Cost,
                        table.Get(unit.Id, 4).Cost, table.Get(unit.Id, 5).Cost,
                    },
                    Is.EqualTo(new[] { 5, 600, 1000, 1500, 2200 }), unit.Id);
            }
        }

        [Test]
        [Description("GAME_ANALYSIS 所見2（2026-12-03）: 毎段で役目の数字が上がる。剣士・弓は攻撃が毎段1ずつ、タンクは HP、バッファーは倍率が毎段0.5ずつ（2026-12-13 所見2: 四捨五入で空振りしない）")]
        public void Project_Upgrade_Stats_Raise_Each_Role_Every_Level()
        {
            var units = UnitTable.Load(CsvParser.Parse(UnitTable.FileName,
                File.ReadAllText(Path.Combine(TablePaths.Root, UnitTable.FileName))));
            var table = UnitUpgradeTable.Load(CsvParser.Parse(UnitUpgradeTable.FileName,
                File.ReadAllText(Path.Combine(TablePaths.Root, UnitUpgradeTable.FileName))), units);
            int[] Each(System.Func<UnitUpgradeLevel, int> stat, string id)
            {
                var values = new int[5];
                for (var level = 1; level <= 5; level++) values[level - 1] = stat(table.Get(id, level));
                return values;
            }

            var sword = units.Get("sword");
            var archer = units.Get("archer");
            var tank = units.Get("tank");
            var buffer = units.Get("buffer");
            Assert.That(Each(l => l.AtkOf(sword), "sword"), Is.EqualTo(new[] { 1, 2, 3, 4, 6 }));
            Assert.That(Each(l => l.AtkOf(archer), "archer"), Is.EqualTo(new[] { 1, 2, 3, 4, 5 }));
            Assert.That(Each(l => l.MaxHpOf(sword), "sword"), Is.EqualTo(new[] { 20, 28, 38, 50, 64 }));
            Assert.That(Each(l => l.MaxHpOf(tank), "tank"), Is.EqualTo(new[] { 30, 48, 69, 96, 135 }));
            Assert.That(Each(l => l.AtkOf(tank), "tank"), Is.EqualTo(new[] { 0, 0, 0, 0, 0 }));
            Assert.That(Each(l => (int)System.Math.Round(l.BuffRateOf(buffer) * 10), "buffer"),
                Is.EqualTo(new[] { 20, 25, 30, 35, 40 }));
            // spec 037 AC-001: 剣士は速さと止める数、タンクは止める数、弓は HP の伸びが小さい。
            Assert.That(Each(l => l.MaxHpOf(archer), "archer"), Is.EqualTo(new[] { 8, 9, 10, 10, 12 }));
            Assert.That(Each(l => (int)System.Math.Round(l.AttackSpeedMult * 100), "sword"), Is.EqualTo(new[] { 100, 125, 125, 160, 200 }));
            Assert.That(Each(l => (int)System.Math.Round(l.AttackSpeedMult * 100), "archer"), Is.EqualTo(new[] { 100, 100, 100, 100, 100 }));
            Assert.That(Each(l => l.BlockOf(sword), "sword"), Is.EqualTo(new[] { 2, 2, 3, 3, 4 }));
            Assert.That(Each(l => l.BlockOf(tank), "tank"), Is.EqualTo(new[] { 3, 3, 3, 5, 6 }));
            Assert.That(Each(l => l.BlockOf(archer), "archer"), Is.EqualTo(new[] { 0, 0, 0, 0, 0 }));
        }

        [Test]
        [Description("spec 037 FR-006: 次の段で実際に伸びるものだけを返す（攻撃しないタンクに攻撃は出ない）")]
        public void Project_Next_Level_Gains_Match_The_Table()
        {
            var units = UnitTable.Load(CsvParser.Parse(UnitTable.FileName,
                File.ReadAllText(Path.Combine(TablePaths.Root, UnitTable.FileName))));
            var table = UnitUpgradeTable.Load(CsvParser.Parse(UnitUpgradeTable.FileName,
                File.ReadAllText(Path.Combine(TablePaths.Root, UnitUpgradeTable.FileName))), units);
            UpgradeGains Next(string id, int level) => table.Get(id, level + 1).GainsOver(table.Get(id, level), units.Get(id));

            const UpgradeGains strike = UpgradeGains.Attack | UpgradeGains.Hp;
            Assert.That(new[] { Next("sword", 1), Next("sword", 2), Next("sword", 3), Next("sword", 4) }, Is.EqualTo(new[]
            {
                strike | UpgradeGains.Speed, strike | UpgradeGains.Block, strike | UpgradeGains.Speed,
                strike | UpgradeGains.Speed | UpgradeGains.Block,
            }));
            Assert.That(new[] { Next("tank", 1), Next("tank", 3) }, Is.EqualTo(new[] { UpgradeGains.Hp, UpgradeGains.Hp | UpgradeGains.Block }));
            Assert.That(Next("buffer", 1), Is.EqualTo(UpgradeGains.Hp | UpgradeGains.Buff));
        }
    }

    /// <summary>
    /// AC-022: 強化が配置中と今後の同種個体の両方に反映される（plan 5章）。剣士の段階2は HP 1200→1800・攻撃 400→500・防御 50→100、
    /// 弓の段階2は攻撃 350→700、ヒーラーの段階2は攻撃（回復量）200→300。
    /// </summary>
    [Description("FR-026, AC-022: 強化の反映")]
    public sealed class UnitUpgradeEffectTests
    {
        private CoinWallet _wallet;
        private Battlefield _field;

        private UnitDeployment Create(string waveRows = "", int coins = 1000)
        {
            _wallet = new CoinWallet(coins);
            var units = BattleFixtures.LoadUnits();
            _field = BattleFixtures.CreateField(waveRows);
            return new UnitDeployment(BattleFixtures.LoadMap(), units, BattleFixtures.LoadRanges(),
                new UnitSummoner(units, _wallet, 8, 0.5), _field, new UnitUpgrades(BattleFixtures.LoadUpgrades(), _wallet));
        }

        private BattleUnit Deploy(UnitDeployment deployment, string unitId, int x, int y)
        {
            deployment.Select(unitId);
            deployment.SetCursor(new GridPoint(x, y));
            deployment.ChooseCell();
            deployment.Confirm();
            return _field.Units[_field.Units.Count - 1];
        }

        [Test]
        public void Upgrade_Raises_The_Stats_Of_Deployed_Units_Of_That_Type()
        {
            var deployment = Create();
            var sword = Deploy(deployment, "sword", 1, 0);

            deployment.Upgrade("sword");

            Assert.That((sword.MaxHp, sword.Atk, sword.Def), Is.EqualTo((1800, 500, 100)));
        }

        [Test]
        public void Upgrade_Leaves_Other_Unit_Types_Unchanged()
        {
            var deployment = Create();
            var archer = Deploy(deployment, "archer", 1, 1);

            deployment.Upgrade("sword");

            Assert.That((archer.MaxHp, archer.Atk), Is.EqualTo((700, 350)));
        }

        [Test]
        public void Upgrade_Applies_To_Units_Placed_Afterwards_With_Full_Hp()
        {
            var deployment = Create();
            deployment.Upgrade("sword");

            var sword = Deploy(deployment, "sword", 1, 0);

            Assert.That((sword.MaxHp, sword.Hp, sword.Atk), Is.EqualTo((1800, 1800, 500)));
        }

        [Test]
        public void Upgrade_Pays_From_The_Shared_Wallet()
        {
            var deployment = Create(coins: 100);

            var result = deployment.Upgrade("sword");

            Assert.That((result, _wallet.Coins), Is.EqualTo((UpgradeResult.Upgraded, 80)));
        }

        [Test]
        [Description("plan 5章: 最大HPが増えた分は現在HPにも加算")]
        public void Max_Hp_Increase_Is_Added_To_The_Current_Hp()
        {
            // 近距離の敵（攻撃200）に1回殴られて 1200 − (200 − 50) = 1050。
            var deployment = Create("0,melee,S1,g,0\n");
            var sword = Deploy(deployment, "sword", 1, 0);
            _field.Advance(40);

            deployment.Upgrade("sword");

            Assert.That(sword.Hp, Is.EqualTo(1050 + 600));
        }

        // spec 037 用: 剣士の段階2で速さ2倍・止める数 +1。
        private static UnitUpgradeTable RoleTable() => BattleFixtures.LoadUpgrades(
            "unit_id,level,hp_mult,atk_mult,def_mult,buff_mult,cost,attack_speed_mult,block_add\nsword,1,1,1,1,1,0,1,0\nsword,2,1,1,1,1,20,2,1\n");

        [Test]
        [Description("spec 037 AC-001: 攻撃の速さの倍率だけ、同じ時間に当てる回数が増える")]
        public void Upgraded_Attack_Speed_Shortens_The_Interval()
        {
            int Hits(int level)
            {
                var units = BattleFixtures.LoadUnits();
                var field = BattleFixtures.CreateField("0,melee,S1,g,0\n");
                var hits = 0;
                field.UnitAttacked += (u, e) => hits++;
                field.AddUnit(units.Get("sword"), new GridPoint(1, 0), Facing.Right, RoleTable().Get("sword", level));
                field.Advance(40);
                var first = hits;
                field.Advance((int)System.Math.Round(units.Get("sword").AttackInterval * 60) - 1);
                return hits - first;
            }

            Assert.That(Hits(2), Is.GreaterThan(Hits(1)));
        }

        [Test]
        [Description("spec 037 AC-002: 敵を止めている最中に強化すると止める数だけ増え、止めた敵は外れない。やり直しで段を戻せば止める数も戻る")]
        public void Upgraded_Block_Grows_Without_Releasing_The_Blocked_Enemy()
        {
            var units = BattleFixtures.LoadUnits();
            var field = BattleFixtures.CreateField("0,melee,S1,g,0\n");
            var wallet = new CoinWallet(100);
            var upgrades = new UnitUpgrades(RoleTable(), wallet);
            var snapshot = upgrades.Snapshot();
            var sword = field.AddUnit(units.Get("sword"), new GridPoint(1, 0), Facing.Right, upgrades.Current("sword"));
            field.Advance(40);
            Assert.That(field.Enemies[0].BlockedBy, Is.SameAs(sword), "前提: 敵を止めている");
            var used = sword.BlockUsed;

            upgrades.TryUpgrade("sword");
            field.ApplyUpgrade("sword", upgrades.Current("sword"));
            field.Advance(1);

            Assert.That((sword.Block, sword.BlockUsed), Is.EqualTo((units.Get("sword").Block + 1, used)));
            Assert.That(field.Enemies[0].BlockedBy, Is.SameAs(sword));
            upgrades.Restore(snapshot);
            Assert.That(upgrades.Current("sword").BlockOf(units.Get("sword")), Is.EqualTo(units.Get("sword").Block));
        }

        [Test]
        public void Upgraded_Defense_Reduces_Damage_Taken()
        {
            var deployment = Create("0,melee,S1,g,0\n");
            deployment.Upgrade("sword");
            var sword = Deploy(deployment, "sword", 1, 0);

            _field.Advance(40);

            Assert.That(sword.Hp, Is.EqualTo(1800 - (200 - 100)));
        }

        [Test]
        public void Upgraded_Attack_Raises_Damage_Dealt()
        {
            var deployment = Create("0,melee,S1,g,0\n");
            deployment.Upgrade("archer");
            Deploy(deployment, "archer", 1, 1);

            _field.Advance(45);

            Assert.That(_field.Enemies[0].Hp, Is.EqualTo(1000 - (700 - 50)));
        }

        [Test]
        [Description("plan 16.5（2026-12-03 変更）: バッファーの強化は HP と倍率に効く（倍率 1.5×1.2 = 1.8、弓 350×1.8 = 630）")]
        public void Upgraded_Buffer_Raises_Its_Buff_Rate()
        {
            // 高台が2マスしかないので、配置操作を通さずに強化後の段階で置く（(0,1) から前方 2×3 に弓が入る）。
            var field = BattleFixtures.CreateField("0,melee,S1,g,0\n");
            var units = BattleFixtures.LoadUnits();
            var upgrades = new UnitUpgrades(BattleFixtures.LoadUpgrades(), new CoinWallet(100));
            upgrades.TryUpgrade("buffer");
            field.AddUnit(units.Get("archer"), new GridPoint(1, 1), Facing.Right);
            var buffer = field.AddUnit(units.Get("buffer"), new GridPoint(0, 1), Facing.Right,
                upgrades.Current("buffer"));

            field.Advance(45);

            Assert.That((field.Enemies[0].Hp, buffer.MaxHp), Is.EqualTo((1000 - (630 - 50), 1200)));
        }
    }
}
