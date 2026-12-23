using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnitySlotTower.Core.Battle;
using UnitySlotTower.Core.Data;
using UnitySlotTower.Core.Run;
using UnitySlotTower.Core.Slot;
using UnitySlotTower.Tests.EditMode.Slot;

namespace UnitySlotTower.Tests.EditMode.Data
{
    public sealed class TableValidationTests
    {
        // ステージ3は飛行だけ（spec 031 FR-006）。
        [TestCase(2)]
        [TestCase(4)]
        [TestCase(5)]
        [TestCase(6)]
        [TestCase(7)]
        [TestCase(8)]
        public void Later_Stages_Mix_Heavy_Into_Ground_Groups(int stage)
        {
            var rows = CsvParser.Parse("waves.csv", TablePaths.ReadAll()["waves.csv"]).Rows;
            Assert.That(rows.Any(row => row.GetInt("stage") == stage && row.Get("enemy_id") == "heavy"),
                Is.True);
        }

        [Test]
        [Description("AC-056: ステージ1には重装を出せない")]
        public void Heavy_In_Stage_1_Is_An_Error()
        {
            var files = TablePaths.ReadAll();
            files["waves.csv"] += "1,4,70,heavy,S2,first_g2,0,1,0,1\n";
            var line = files["waves.csv"].TrimEnd('\n').Split('\n').Length;
            Assert.That(GameDataValidator.ValidateAll(files).Errors.Select(e => (e.File, e.Line, e.Column)),
                Does.Contain(("waves.csv", line, 4)));
        }

        [TestCase("0")]
        [TestCase("-0.1")]
        [TestCase("1.01")]
        [TestCase("NaN")]
        [TestCase("Infinity")]
        public void Invalid_Enemy_Ranged_Damage_Rate_Is_Reported(string rate)
        {
            var files = TablePaths.ReadAll();
            files["enemies.csv"] = files["enemies.csv"].Replace(",0.5\n", "," + rate + "\n");
            Assert.That(GameDataValidator.ValidateAll(files).Errors.Any(e =>
                e.File == "enemies.csv" && e.Column == 20), Is.True);
        }

        private static readonly TableSchema UnitSchema = new TableSchema("units.csv", new[] { "id" },
            ColumnRule.Id("id"),
            ColumnRule.Int("cost", 0, 999),
            ColumnRule.Float("cooldown", 0, 600),
            ColumnRule.Enum("tile", "ground", "high"));

        private static ValidationReport Validate(string text)
        {
            var report = new ValidationReport();
            TableValidator.ValidateColumns(CsvParser.Parse("units.csv", text), UnitSchema, report);
            return report;
        }

        [Test]
        public void Valid_Table_Has_No_Errors()
        {
            Assert.That(Validate("id,cost,cooldown,tile\ntank,15,20,ground\n").IsValid, Is.True);
        }

        [Test]
        public void Wrong_Type_Reports_File_Line_And_Column()
        {
            var error = Validate("id,cost,cooldown,tile\ntank,15,20,ground\nsword,x,12,ground\n").Errors.Single();

            Assert.That((error.File, error.Line, error.Column), Is.EqualTo(("units.csv", 3, 2)));
        }

        [Test]
        public void Out_Of_Range_Value_Is_An_Error()
        {
            Assert.That(Validate("id,cost,cooldown,tile\ntank,-1,20,ground\n").IsValid, Is.False);
        }

        [Test]
        public void Unknown_Enum_Value_Is_An_Error()
        {
            Assert.That(Validate("id,cost,cooldown,tile\ntank,15,20,water\n").IsValid, Is.False);
        }

        [Test]
        public void Missing_Column_Is_An_Error()
        {
            Assert.That(Validate("id,cost,tile\ntank,15,ground\n").IsValid, Is.False);
        }

        [Test]
        public void Duplicate_Key_Is_An_Error()
        {
            Assert.That(Validate("id,cost,cooldown,tile\ntank,15,20,ground\ntank,12,12,ground\n").IsValid, Is.False);
        }

        [Test]
        public void Reference_To_Unknown_Id_Is_An_Error()
        {
            var units = CsvParser.Parse("units.csv", "id\ntank\n");
            var ranges = CsvParser.Parse("unit_ranges.csv", "unit_id\ntank\nbow\n");
            var report = new ValidationReport();

            TableValidator.ValidateReference(ranges, "unit_id", units, "id", report);

            Assert.That(report.Errors.Single().Line, Is.EqualTo(3));
        }

        [Test]
        public void Probability_Sum_Above_One_Is_An_Error()
        {
            var table = CsvParser.Parse("slot_probabilities.csv",
                "role,state,setting1\nbell,normal,1/2\nreplay,normal,1/1.5\nbell,kakuhen,1/2\n");
            var report = new ValidationReport();

            TableValidator.ValidateProbabilitySum(table, "state", new[] { "setting1" }, report);

            Assert.That(report.Errors.Count, Is.EqualTo(1));
        }

        [Test]
        public void Probability_Sum_Up_To_One_Is_Valid()
        {
            var table = CsvParser.Parse("slot_probabilities.csv",
                "role,state,setting1\nbell,normal,1/2\nreplay,normal,1/2\n");
            var report = new ValidationReport();

            TableValidator.ValidateProbabilitySum(table, "state", new[] { "setting1" }, report);

            Assert.That(report.IsValid, Is.True);
        }

        [Test]
        public void Path_With_A_Gap_Is_An_Error()
        {
            var table = CsvParser.Parse("map_paths.csv",
                "map_id,path_id,step,x,y\nw1,p1,1,0,2\nw1,p1,2,1,2\nw1,p1,3,3,2\n");
            var report = new ValidationReport();

            TableValidator.ValidatePathContinuity(table, report);

            Assert.That(report.Errors.Single().Line, Is.EqualTo(4));
        }

        [Test]
        public void Connected_Paths_Are_Valid_Regardless_Of_Row_Order()
        {
            var table = CsvParser.Parse("map_paths.csv",
                "map_id,path_id,step,x,y\nw1,p1,2,1,2\nw1,p2,1,5,5\nw1,p1,1,0,2\nw1,p1,3,1,3\nw1,p2,2,5,4\n");
            var report = new ValidationReport();

            TableValidator.ValidatePathContinuity(table, report);

            Assert.That(report.IsValid, Is.True);
        }

        [Test]
        public void Project_Tables_Are_All_Valid()
        {
            var report = GameDataValidator.ValidateAll(TablePaths.ReadAll());

            Assert.That(report.IsValid, Is.True, report.ToString());
        }

        [Test]
        public void Base_Stats_Match_E05()
        {
            var files = TablePaths.ReadAll();
            var enemies = CsvParser.Parse("enemies.csv", files["enemies.csv"]);
            var units = CsvParser.Parse("units.csv", files["units.csv"]);
            var melee = enemies.Rows.Single(row => row.Get("id") == "melee");
            Assert.That((melee.GetInt("max_hp"), melee.GetInt("atk"), melee.GetDouble("attack_interval"),
                melee.GetInt("money_min"), melee.GetInt("money_max")), Is.EqualTo((6, 1, 1.0, 50, 50)));
            var sword = units.Rows.Single(row => row.Get("id") == "sword");
            Assert.That((sword.GetInt("max_hp"), sword.GetInt("atk"), sword.GetDouble("attack_interval")),
                Is.EqualTo((20, 1, 0.5)));
            Assert.That(units.Rows.All(row => row.GetInt("def") == 0), Is.True);
            Assert.That(enemies.Rows.All(row => row.GetInt("def") == 0), Is.True);
            Assert.That(units.Rows.Single(row => row.Get("id") == "tank").GetInt("atk"), Is.EqualTo(0));
            Assert.That(units.Rows.Single(row => row.Get("id") == "buffer").GetInt("atk"), Is.EqualTo(0));
        }

        [Test]
        public void Broken_Project_Table_Fails_With_Its_File_Name()
        {
            var files = TablePaths.ReadAll();
            files["game_config.csv"] = files["game_config.csv"].Replace("deploy_limit,8", "deploy_limit,eight");

            var report = GameDataValidator.ValidateAll(files);

            Assert.That(report.Errors.Select(e => e.File), Does.Contain("game_config.csv"));
        }

        [Test]
        [Description("spec 021 D-25: coin_rates は 1 より大きい数を小さい順に空白区切りで1つ以上。数でない・1 以下・小さい順でない・空は失敗")]
        public void Coin_Rates_Must_Be_Rising_Numbers_Above_One()
        {
            var errors = new List<string>();
            foreach (var value in new[] { "1.1 1.3 1.5 2.0", "1.1 x", "1.0 1.3", "1.3 1.1", "1.1 1.1", "" })
            {
                var files = TablePaths.ReadAll();
                files["slot_rules.csv"] = files["slot_rules.csv"].Replace("coin_rates,1.1 1.3 1.5 2.0", "coin_rates," + value);
                if (GameDataValidator.ValidateAll(files).Errors.Any(e => e.File == "slot_rules.csv"))
                {
                    errors.Add(value);
                }
            }

            Assert.That(errors, Is.EqualTo(new[] { "1.1 x", "1.0 1.3", "1.3 1.1", "1.1 1.1", "" }));
        }

        [Test]
        [Description("FR-074: 配置中の時間の倍率は 0 より大きく 1 以下（0 だと止まり、1 より大きいと速くなる）")]
        public void Placement_Time_Scale_Outside_Zero_To_One_Fails()
        {
            var errors = new List<string>();
            foreach (var value in new[] { "0", "1.5" })
            {
                var files = TablePaths.ReadAll();
                files["game_config.csv"] = files["game_config.csv"].Replace("placement_time_scale,0.2", "placement_time_scale," + value);
                if (GameDataValidator.ValidateAll(files).Errors.Any(e => e.File == "game_config.csv"))
                {
                    errors.Add(value);
                }
            }

            Assert.That(errors, Is.EqualTo(new[] { "0", "1.5" }));
        }

        [Test]
        public void Ui_Texts_With_A_Duplicate_Id_Or_Empty_Text_Fail()
        {
            // 文字あり版の文言（T352）。
            var files = TablePaths.ReadAll();
            files["ui_texts.csv"] += "life,命\n";
            var duplicate = GameDataValidator.ValidateAll(files);
            files = TablePaths.ReadAll();
            files["ui_texts.csv"] += "extra_text, \n";
            var empty = GameDataValidator.ValidateAll(files);

            Assert.That((duplicate.Errors.Any(e => e.File == "ui_texts.csv"), empty.Errors.Any(e => e.File == "ui_texts.csv")),
                Is.EqualTo((true, true)), duplicate + "\n" + empty);
        }

        [Test]
        public void Missing_Project_Table_Is_An_Error()
        {
            var files = TablePaths.ReadAll();
            files.Remove("units.csv");

            var report = GameDataValidator.ValidateAll(files);

            Assert.That(report.Errors.Select(e => e.File), Does.Contain("units.csv"));
        }

        [Test]
        public void Unknown_Map_Tile_Is_An_Error()
        {
            var files = TablePaths.ReadAll();
            files["maps/first.csv"] = "S1,G,Q\nX,G,E\n";

            var report = GameDataValidator.ValidateAll(files);

            Assert.That(report.Errors.Select(e => (e.File, e.Line, e.Column)), Does.Contain(("maps/first.csv", 1, 3)));
        }

        [Test]
        public void Wave_Spawn_Not_On_Its_Path_Is_An_Error()
        {
            var files = TablePaths.ReadAll();
            files["waves.csv"] += "1,1,0,melee,S1,first_g2,0,3,1,1\n";
            var line = files["waves.csv"].TrimEnd('\n').Split('\n').Length;

            var report = GameDataValidator.ValidateAll(files);

            Assert.That(report.Errors.Select(e => (e.File, e.Line, e.Column)), Does.Contain(("waves.csv", line, 5)));
        }

        [Test]
        [Description("FR-034, AC-031: ステージ1の敵が中央のレーン以外から出るとエラー")]
        public void Stage_1_Enemy_Off_The_Center_Lane_Is_An_Error()
        {
            var files = TablePaths.ReadAll();
            files["waves.csv"] += "1,4,70,melee,S1,first_g1,0,3,1,1\n";
            var line = files["waves.csv"].TrimEnd('\n').Split('\n').Length;

            var report = GameDataValidator.ValidateAll(files);

            Assert.That(report.Errors.Select(e => (e.File, e.Line, e.Column)), Does.Contain(("waves.csv", line, 6)));
        }

        [Test]
        [Description("spec 015 FR-001: ステージ1でも見せ場のウェーブ（slot_showcase）は中央のレーン以外から出てよい")]
        public void Stage_1_Showcase_Wave_Off_The_Center_Lane_Is_Allowed()
        {
            var files = TablePaths.ReadAll();
            files["waves.csv"] += "1,1,5,melee,S1,first_g1,0,3,1,1\n";

            var report = GameDataValidator.ValidateAll(files);

            Assert.That(report.Errors.Where(e => e.File == "waves.csv"), Is.Empty);
        }

        [Test]
        [Description("FR-034: 中央のレーン以外から出てよいのはステージ1以外")]
        public void Later_Stage_Enemy_Off_The_Center_Lane_Is_Allowed()
        {
            var files = TablePaths.ReadAll();
            files["waves.csv"] += "8,1,10,melee,S1,boss_a_g1,0,3,1,1\n";

            var report = GameDataValidator.ValidateAll(files);

            Assert.That(report.Errors.Where(e => e.File == "waves.csv"), Is.Empty);
        }

        [Test]
        [Description("FR-034: 群れの数は1以上")]
        public void Group_Of_Zero_Is_A_Validation_Error()
        {
            var files = TablePaths.ReadAll();
            files["waves.csv"] += "2,1,0,melee,S1,battle_a_g1,0,0,1,1\n";
            var line = files["waves.csv"].TrimEnd('\n').Split('\n').Length;

            var report = GameDataValidator.ValidateAll(files);

            Assert.That(report.Errors.Select(e => (e.File, e.Line, e.Column)), Does.Contain(("waves.csv", line, 8)));
        }

        [Test]
        public void Map_Without_Paths_Is_An_Error()
        {
            var files = TablePaths.ReadAll();
            files["map_paths.csv"] = WithoutLinesStartingWith(files["map_paths.csv"], "boss_a,");
            files["waves.csv"] = WithoutLinesStartingWith(files["waves.csv"], "8,");

            var report = GameDataValidator.ValidateAll(files);

            Assert.That(report.Errors.Select(e => e.File), Does.Contain("map_paths.csv"));
        }

        [Test]
        [Description("AC-102: 敵のいないステージはエラー")]
        public void Stage_Without_Enemies_Is_An_Error()
        {
            // ステージ2の出現の行だけを消す（stages.csv と stage_waves.csv の行は残る）。
            var files = TablePaths.ReadAll();
            files["waves.csv"] = WithoutLinesStartingWith(files["waves.csv"], "2,");

            var report = GameDataValidator.ValidateAll(files);

            Assert.That(report.Errors.Where(e => e.File == StageTable.FileName).Select(e => e.Message),
                Has.Some.Contains("ステージ 2"));
        }

        [Test]
        [Description("出目が重複する抽選表はエラー")]
        public void Duplicate_Slot_Outcome_Is_An_Error()
        {
            var files = TablePaths.ReadAll();
            files[SlotPatterns.FileName] = files[SlotPatterns.FileName].Replace("bar,3", "coin,3");

            var report = GameDataValidator.ValidateAll(files);

            Assert.That(report.Errors.Select(e => e.File), Does.Contain(SlotPatterns.FileName));
        }

        [Test]
        [Description("D-60: 個数の合計が21でない抽選表はエラー")]
        public void Slot_Table_Not_Totalling_21_Is_An_Error()
        {
            var files = TablePaths.ReadAll();
            files[SlotPatterns.FileName] = files[SlotPatterns.FileName].Replace("coin,3", "coin,2");

            var report = GameDataValidator.ValidateAll(files);

            Assert.That(report.Errors.Select(e => e.File), Does.Contain(SlotPatterns.FileName));
        }

        [Test]
        public void Unknown_Slot_Outcome_Is_An_Error()
        {
            var files = TablePaths.ReadAll();
            files[SlotPatterns.FileName] = files[SlotPatterns.FileName].Replace("bar,3", "seven,3");

            var report = GameDataValidator.ValidateAll(files);

            Assert.That(report.Errors.Select(e => e.File), Does.Contain(SlotPatterns.FileName));
        }

        [Test]
        public void Unknown_Slot_Rule_Key_Is_An_Error()
        {
            var files = TablePaths.ReadAll();
            files["slot_rules.csv"] += "bonus_rate,2\n";

            var report = GameDataValidator.ValidateAll(files);

            Assert.That(report.Errors.Select(e => e.File), Does.Contain("slot_rules.csv"));
        }

        [Test]
        [Description("D-62: 3本を同じ並びにすると、中段に揃えたとき上段か下段も揃うのでエラー")]
        public void Reels_Whose_Rows_Align_Are_An_Error()
        {
            var files = TablePaths.ReadAll();
            files[SlotReels.FileName] = SlotTestRules.ReelsCsv(SlotTestRules.PlanLeft, SlotTestRules.PlanLeft,
                SlotTestRules.PlanLeft);

            var report = GameDataValidator.ValidateAll(files);

            Assert.That(report.Errors.Select(e => e.File), Does.Contain(SlotReels.FileName));
        }

        [Test]
        public void Reel_With_A_Missing_Cell_Is_An_Error()
        {
            var files = TablePaths.ReadAll();
            files[SlotReels.FileName] = WithoutLinesStartingWith(files[SlotReels.FileName], "2,5,");

            var report = GameDataValidator.ValidateAll(files);

            Assert.That(report.Errors.Select(e => e.File), Does.Contain(SlotReels.FileName));
        }

        [Test]
        public void Wave_Of_An_Unknown_Stage_Is_An_Error()
        {
            var files = TablePaths.ReadAll();
            files["waves.csv"] += "9,1,0,melee,S1,first_g1,0,1,0,1\n";
            var line = files["waves.csv"].TrimEnd('\n').Split('\n').Length;

            var report = GameDataValidator.ValidateAll(files);

            Assert.That(report.Errors.Select(e => (e.File, e.Line)), Does.Contain(("waves.csv", line)));
        }

        [Test]
        [Description("D-71・plan 16.6・spec 020 FR-401: 横9〜12×縦4〜6 を外れるマップはエラー（6・7行目を足す）")]
        public void Map_Outside_The_Size_Range_Is_An_Error()
        {
            var files = TablePaths.ReadAll();
            files["maps/first.csv"] += "H,H,H,H,H,H,H,H,H,H\nH,H,H,H,H,H,H,H,H,H\n";

            var report = GameDataValidator.ValidateAll(files);

            Assert.That(report.Errors.Select(e => e.File), Does.Contain("maps/first.csv"));
        }

        [Test]
        [Description("FR-104・AC-102: boss 列のステージ（4）の最後のウェーブに中ボス（is_boss）が要る")]
        public void Boss_Stage_Without_Its_Boss_Is_An_Error()
        {
            var files = TablePaths.ReadAll();
            files["waves.csv"] = string.Join("\n", files["waves.csv"].Split('\n').Where(line => !line.Contains(",mid_boss,")));

            var report = GameDataValidator.ValidateAll(files);

            Assert.That(report.Errors.Where(e => e.File == "waves.csv").Select(e => e.Message),
                Has.Some.Contains("ステージ 4 の最後のウェーブにボス 'mid_boss'"));
        }

        [Test]
        [Description("FR-104: ボス（is_boss）が出るのは boss 列のステージだけ")]
        public void Boss_In_A_Stage_Without_Boss_Is_An_Error()
        {
            var files = TablePaths.ReadAll();
            files["waves.csv"] += "2,5,0,mid_boss,S1,battle_a_g1,1,1,0,1\n";
            var line = files["waves.csv"].TrimEnd('\n').Split('\n').Length;

            var report = GameDataValidator.ValidateAll(files);

            Assert.That(report.Errors.Select(e => (e.File, e.Line)), Does.Contain(("waves.csv", line)));
        }

        [Test]
        [Description("AC-102: stage_waves.csv のウェーブに出現がなければエラー")]
        public void Stage_Wave_Without_Spawns_Is_An_Error()
        {
            var files = TablePaths.ReadAll();
            files[WaveSchedule.StageWavesFileName] += "2,6,40\n";
            var line = files[WaveSchedule.StageWavesFileName].TrimEnd('\n').Split('\n').Length;

            var report = GameDataValidator.ValidateAll(files);

            Assert.That(report.Errors.Select(e => (e.File, e.Line)), Does.Contain((WaveSchedule.StageWavesFileName, line)));
        }

        [Test]
        [Description("plan 2.1: timed のステージで次のウェーブが前のウェーブを出し終わる前に始まるとエラー")]
        public void Timed_Wave_Starting_Before_The_Previous_Ends_Is_An_Error()
        {
            var files = TablePaths.ReadAll();
            Assert.That(files[WaveSchedule.StageWavesFileName], Does.Contain("\n2,2,24,0\n"));
            files[WaveSchedule.StageWavesFileName] = files[WaveSchedule.StageWavesFileName].Replace("\n2,2,24,0\n", "\n2,2,5,0\n");

            var report = GameDataValidator.ValidateAll(files);

            Assert.That(report.Errors.Select(e => (e.File, e.Column)), Does.Contain((WaveSchedule.StageWavesFileName, 3)));
        }

        [Test]
        [Description("plan 2.1: ウェーブ1の start_after は0")]
        public void First_Wave_With_A_Start_Delay_Is_An_Error()
        {
            var files = TablePaths.ReadAll();
            files[WaveSchedule.StageWavesFileName] = files[WaveSchedule.StageWavesFileName].Replace("\n3,1,0,0\n", "\n3,1,4,0\n");

            var report = GameDataValidator.ValidateAll(files);

            Assert.That(report.Errors.Select(e => (e.File, e.Column)), Does.Contain((WaveSchedule.StageWavesFileName, 3)));
        }

        [Test]
        [Description("FR-101: ステージ番号は1から連番")]
        public void Stage_Numbers_With_A_Gap_Are_An_Error()
        {
            var files = TablePaths.ReadAll();
            files[StageTable.FileName] = files[StageTable.FileName].Replace("8,boss_a,", "9,boss_a,");

            var report = GameDataValidator.ValidateAll(files);

            Assert.That(report.Errors.Select(e => (e.File, e.Line, e.Column)), Does.Contain((StageTable.FileName, 9, 1)));
        }

        [Test]
        [Description("AC-102: ステージのマップのファイルがなければエラー")]
        public void Stage_With_A_Missing_Map_Is_An_Error()
        {
            var files = TablePaths.ReadAll();
            files[StageTable.FileName] = files[StageTable.FileName].Replace("2,battle_a,", "2,s9,");

            var report = GameDataValidator.ValidateAll(files);

            Assert.That(report.Errors.Select(e => e.File), Does.Contain("maps/s9.csv"));
        }

        [Test]
        [Description("FR-104: boss 列の敵が enemies.csv になければエラー")]
        public void Unknown_Stage_Boss_Is_An_Error()
        {
            var files = TablePaths.ReadAll();
            files[StageTable.FileName] = files[StageTable.FileName].Replace("4,elite_a,timed,mid_boss", "4,elite_a,timed,dragon");

            var report = GameDataValidator.ValidateAll(files);

            Assert.That(report.Errors.Select(e => (e.File, e.Line, e.Column)), Does.Contain((StageTable.FileName, 5, 4)));
        }

        [Test]
        [Description("FR-102: wave_mode は clear/timed のどれか")]
        public void Unknown_Wave_Mode_Is_An_Error()
        {
            var files = TablePaths.ReadAll();
            files[StageTable.FileName] = files[StageTable.FileName].Replace("2,battle_a,timed,", "2,battle_a,rush,");

            var report = GameDataValidator.ValidateAll(files);

            Assert.That(report.Errors.Select(e => (e.File, e.Line, e.Column)), Does.Contain((StageTable.FileName, 3, 3)));
        }

        private static string WithoutLinesStartingWith(string text, string prefix) =>
            string.Join("\n", text.Split('\n').Where(line => !line.StartsWith(prefix)));
    }
}
