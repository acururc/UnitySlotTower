using System.Linq;
using NUnit.Framework;
using UnitySlotTower.Core.Battle;
using UnitySlotTower.Core.Data;
using UnitySlotTower.Core.Run;
using UnitySlotTower.Core.Simulation;
using UnitySlotTower.Core.Slot;
using UnitySlotTower.Tests.EditMode.Battle;
using UnitySlotTower.Tests.EditMode.Slot;

namespace UnitySlotTower.Tests.EditMode.Run
{
    [Description("spec 019 FR-302・FR-303・FR-307: ステージクリアの報酬の3択")]
    public sealed class RunRewardsTests
    {
        private const string Rewards =
            "id,kind,target,amount,max\n" +
            "red_up,symbol,red7,0.25,2\n" +
            "blue_up,symbol,blue7,0.25,2\n" +
            "sword_free,upgrade,sword,1,0\n" +
            "sword_fast,cooldown,sword,0.2,2\n" +
            "coins,coins,,3,0\n" +
            "money,money,,400,0\n";

        private static RunRewardTable LoadRewards(string csv = Rewards) =>
            RunRewardTable.Load(CsvParser.Parse(RunRewardTable.FileName, csv), BattleFixtures.LoadUnits());

        private static RunState Create(string rewards = Rewards, ulong seed = 1)
        {
            var config = GameConfig.Load(CsvParser.Parse(GameConfig.FileName,
                "key,value\ninitial_coins,3\ninitial_money,0\nbet,1\nlife,10\n" +
                "deploy_limit,8\nretreat_refund_rate,0.5\nintro_seconds,2\nplacement_time_scale,0.1\nwave_gap_seconds,1\nfirst_stage_free_summons,0\n"));
            return new RunState(config, BattleFixtures.LoadUpgrades(), SlotTestRules.Create(), LoadRewards(rewards),
                new SeededRandom(seed));
        }

        [Test]
        public void Table_Rejects_Unknown_Kind_Symbol_And_Unit()
        {
            Assert.Throws<CsvFormatException>(() => LoadRewards("id,kind,target,amount,max\nx,heal,,1,0\n"));
            Assert.Throws<CsvFormatException>(() => LoadRewards("id,kind,target,amount,max\nx,symbol,purple7,0.25,2\n"));
            Assert.Throws<CsvFormatException>(() => LoadRewards("id,kind,target,amount,max\nx,weight,red7,1.5,2\n"));
            Assert.Throws<CsvFormatException>(() => LoadRewards("id,kind,target,amount,max\nx,upgrade,wizard,1,0\n"));
            Assert.Throws<CsvFormatException>(() => LoadRewards("id,kind,target,amount,max\nx,coins,,-3,0\n"));
            Assert.Throws<CsvFormatException>(() => LoadRewards("id,kind,target,amount,max\nx,coins,,3,0\nx,money,,3,0\n"));
        }

        [Test]
        [Description("FR-302: 3つは互いに違い、乱数を固定すると同じ3つになる")]
        public void Draw_Returns_Three_Distinct_Rewards_Deterministically()
        {
            for (ulong seed = 1; seed <= 20; seed++)
            {
                var first = Create(seed: seed).DrawRewards(3).Select(r => r.Id).ToArray();
                var second = Create(seed: seed).DrawRewards(3).Select(r => r.Id).ToArray();

                Assert.That(first, Has.Length.EqualTo(3).And.Unique);
                Assert.That(second, Is.EqualTo(first));
            }
        }

        [Test]
        [Description("FR-302: 上限に達した候補（図柄・待ち時間の max、最大段の強化）は出ない")]
        public void Draw_Skips_Rewards_At_Their_Limit()
        {
            var run = Create();
            var table = LoadRewards();
            run.ApplyReward(table.Get("red_up"));
            run.ApplyReward(table.Get("red_up"));
            run.ApplyReward(table.Get("sword_fast"));
            run.ApplyReward(table.Get("sword_fast"));
            run.ApplyReward(table.Get("sword_free"));
            run.ApplyReward(table.Get("sword_free"));

            for (var i = 0; i < 30; i++)
            {
                var ids = run.DrawRewards(3).Select(r => r.Id).ToArray();
                Assert.That(ids, Is.EquivalentTo(new[] { "blue_up", "coins", "money" }));
            }
        }

        [Test]
        public void Draw_Returns_Fewer_When_Not_Enough_Candidates()
        {
            var run = Create("id,kind,target,amount,max\ncoins,coins,,3,0\nmoney,money,,400,0\n");

            Assert.That(run.DrawRewards(3).Select(r => r.Id), Is.EquivalentTo(new[] { "coins", "money" }));
        }

        [Test]
        [Description("FR-303: 図柄は 1 + 量×段、待ち時間は 1 - 量×回数、強化は無料で1段、コイン・所持金は足す")]
        public void Rewards_Apply_Their_Effect()
        {
            var run = Create();
            var table = LoadRewards();

            run.ApplyReward(table.Get("red_up"));
            run.ApplyReward(table.Get("red_up"));
            run.ApplyReward(table.Get("sword_fast"));
            run.ApplyReward(table.Get("sword_free"));
            run.ApplyReward(table.Get("coins"));
            run.ApplyReward(table.Get("money"));

            Assert.That(run.Rewards.SymbolRate(SlotSymbol.Red7), Is.EqualTo(1.5).Within(1e-9));
            Assert.That(run.Rewards.SymbolRate(SlotSymbol.Blue7), Is.EqualTo(1));
            Assert.That(run.Rewards.CooldownRate("sword"), Is.EqualTo(0.8).Within(1e-9));
            Assert.That(run.Rewards.CooldownRate("archer"), Is.EqualTo(1));
            Assert.That(run.Upgrades.Level("sword"), Is.EqualTo(2));
            Assert.That((run.Coins.Coins, run.Money.Coins), Is.EqualTo((6, 400)));
        }

        [Test]
        [Description("FR-307: やり直しでは報酬の状態もステージ開始時に戻る")]
        public void Restore_Stage_Start_Restores_Rewards()
        {
            var run = Create();
            var table = LoadRewards();
            run.ApplyReward(table.Get("red_up"));
            run.RecordStageStart();
            run.ApplyReward(table.Get("red_up"));
            run.ApplyReward(table.Get("sword_fast"));

            run.RestoreStageStart();

            Assert.That(run.Rewards.SymbolRate(SlotSymbol.Red7), Is.EqualTo(1.25).Within(1e-9));
            Assert.That(run.Rewards.CooldownRate("sword"), Is.EqualTo(1));
        }

        [Test]
        [Description("FR-305・FR-307: パターンはステージごとに1回だけ選び、やり直しでも同じ。1パターンなら1")]
        public void Pattern_Is_Chosen_Once_Per_Stage()
        {
            var run = Create(seed: 7);
            Assert.That(run.ChoosePattern(1), Is.EqualTo(1));

            run.AdvanceStage();
            var chosen = run.ChoosePattern(3);
            Assert.That(chosen, Is.InRange(1, 3));
            for (var i = 0; i < 10; i++)
            {
                Assert.That(run.ChoosePattern(3), Is.EqualTo(chosen));
            }
        }

        [Test]
        [Description("FR-305: いろいろな乱数でどのパターンも選ばれる")]
        public void Every_Pattern_Can_Be_Chosen()
        {
            var seen = Enumerable.Range(1, 40)
                .Select(seed => { var run = Create(seed: (ulong)seed); run.AdvanceStage(); return run.ChoosePattern(3); })
                .Distinct().OrderBy(x => x);

            Assert.That(seen, Is.EqualTo(new[] { 1, 2, 3 }));
        }

        [Test]
        [Description("FR-303: 図柄の倍率が SlotEffects の主な数字に掛かる（遅延は変えない）")]
        public void Symbol_Rate_Scales_Slot_Effects()
        {
            var rules = SlotTestRules.Create();
            var plain = new SlotEffects(rules);
            var boosted = new SlotEffects(rules,
                s => s == SlotSymbol.Red7 || s == SlotSymbol.White7 ? 1.5 : s == SlotSymbol.Blue7 ? 1.25 : 1);

            Assert.That(boosted.RedHpRate(1), Is.EqualTo(plain.RedHpRate(1) * 1.5).Within(1e-9));
            Assert.That(boosted.StopSteps, Is.EqualTo((int)System.Math.Round(plain.StopSteps * 1.5)).Within(1));
            // spec 023 FR-005: 青7は攻撃速度の倍率 1 + 0.5 × 図柄の倍率（報酬1回で 1.625）。時間は変えない。
            Assert.That((plain.BlueSpeedRate, boosted.BlueSpeedRate, boosted.SpeedSteps), Is.EqualTo((1.5, 1.625, plain.SpeedSteps)));
            Assert.That(boosted.GreenHealRate, Is.EqualTo(plain.GreenHealRate));
            Assert.That(boosted.RedDelaySteps, Is.EqualTo(plain.RedDelaySteps));
        }

        private static RunState CreateWithProjectRewards(ulong seed = 1)
        {
            var csv = Data.TablePaths.ReadAll()[RunRewardTable.FileName];
            return Create(csv, seed);
        }

        [Test]
        [Description("G-11・AC-302・spec 027 AC-001: 実データの候補は5つの7・バー・コインの+1段（7図柄）。札は互いに違う図柄")]
        public void Project_Rewards_Are_The_Seven_Symbols()
        {
            var expected = new[]
            {
                SlotSymbol.Red7, SlotSymbol.Blue7, SlotSymbol.Green7, SlotSymbol.Yellow7, SlotSymbol.White7, SlotSymbol.Bar,
                SlotSymbol.Coin
            };
            var run = CreateWithProjectRewards();

            Assert.That(run.RewardTable.All.Select(r => (r.Kind, r.Symbol, r.Max)),
                Is.EquivalentTo(expected.Select(s => (RunRewardKind.Weight, s, 2))));
            for (ulong seed = 1; seed <= 20; seed++)
            {
                var drawn = CreateWithProjectRewards(seed).DrawRewards(3);
                Assert.That(drawn.Select(r => r.Symbol).ToArray(), Has.Length.EqualTo(3).And.Unique);
                Assert.That(drawn.Select(r => r.Symbol), Is.SubsetOf(expected));
            }
        }

        [Test]
        [Description("AC-302・spec 027 AC-001: 最大段の図柄は出ず、取れる図柄が3つ未満ならその数だけ出る（バー・コインも2段で外れる）")]
        public void Project_Rewards_Shrink_As_Symbols_Reach_Max()
        {
            var run = CreateWithProjectRewards();
            var table = run.RewardTable;
            foreach (var id in new[] { "red_up", "blue_up", "green_up", "yellow_up", "white_up" })
            {
                run.ApplyReward(table.Get(id));
                run.ApplyReward(table.Get(id));
            }

            Assert.That(run.DrawRewards(3).Select(r => r.Id), Is.EquivalentTo(new[] { "bar_up", "coin_up" }));
            run.ApplyReward(table.Get("bar_up"));
            run.ApplyReward(table.Get("bar_up"));
            run.ApplyReward(table.Get("coin_up"));
            Assert.That(run.DrawRewards(3).Select(r => r.Id), Is.EquivalentTo(new[] { "coin_up" }));
        }

        [Test]
        [Description("spec 025 FR-001・spec 027 FR-001・AC-001: 実データで各図柄の1段ごとに抽選の重みが +2（7は3→5→7、バー3→5→7、コイン2→4→6）、効果の強さは変わらない。やり直しで戻る")]
        public void Project_Symbol_Levels_Add_Two_Draw_Weight()
        {
            var run = CreateWithProjectRewards();
            var table = run.RewardTable;
            var patterns = SlotPatterns.Load(CsvParser.Parse(SlotPatterns.FileName,
                Data.TablePaths.ReadAll()[SlotPatterns.FileName])).Patterns;
            Assert.That(SlotMachine.HitShare(patterns, run.Rewards.WeightBonus, SlotSymbol.Red7), Is.EqualTo(3d / 20).Within(1e-9));
            Assert.That(SlotMachine.HitShare(patterns, run.Rewards.WeightBonus, SlotSymbol.Red7, 2), Is.EqualTo(5d / 22).Within(1e-9));
            Assert.That(SlotMachine.HitShare(patterns, run.Rewards.WeightBonus, SlotSymbol.Bar, 2), Is.EqualTo(5d / 22).Within(1e-9));
            Assert.That(SlotMachine.HitShare(patterns, run.Rewards.WeightBonus, SlotSymbol.Coin), Is.EqualTo(2d / 20).Within(1e-9));
            Assert.That(SlotMachine.HitShare(patterns, run.Rewards.WeightBonus, SlotSymbol.Coin, 2), Is.EqualTo(4d / 22).Within(1e-9));

            var ids = new[] { "red_up", "blue_up", "green_up", "yellow_up", "white_up", "bar_up", "coin_up" };
            var symbols = new[]
            {
                SlotSymbol.Red7, SlotSymbol.Blue7, SlotSymbol.Green7, SlotSymbol.Yellow7, SlotSymbol.White7, SlotSymbol.Bar,
                SlotSymbol.Coin
            };
            run.RecordStageStart();
            for (var level = 1; level <= 2; level++)
            {
                foreach (var id in ids)
                {
                    run.ApplyReward(table.Get(id));
                }

                foreach (var symbol in symbols)
                {
                    Assert.That(run.Rewards.WeightBonus(symbol), Is.EqualTo(2 * level), symbol.ToString());
                    Assert.That(run.Rewards.SymbolRate(symbol), Is.EqualTo(1), "効果の強さは変わらない");
                }
            }

            run.RestoreStageStart();
            Assert.That(run.Rewards.WeightBonus(SlotSymbol.Red7), Is.EqualTo(0));
            Assert.That(run.Rewards.WeightBonus(SlotSymbol.Coin), Is.EqualTo(0));
        }

        [Test]
        [Description("FR-303: 待ち時間の倍率が召喚の待ち時間に掛かる（剣士 12秒 × 0.8 = 9.6秒）")]
        public void Cooldown_Rate_Shortens_Summon_Cooldown()
        {
            var summoner = new UnitSummoner(BattleFixtures.LoadUnits(), new Core.Economy.CoinWallet(100), 8, 0.5)
            {
                CooldownRate = id => id == "sword" ? 0.8 : 1,
            };

            Assert.That(summoner.TrySummon("sword"), Is.EqualTo(SummonResult.Summoned));
            Assert.That(summoner.CooldownRemaining("sword"), Is.EqualTo(9.6).Within(0.05));
        }
    }
}
