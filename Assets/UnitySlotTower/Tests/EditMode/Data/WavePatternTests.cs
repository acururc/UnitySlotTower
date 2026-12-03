using System.Linq;
using NUnit.Framework;
using UnitySlotTower.Core.Battle;
using UnitySlotTower.Core.Data;
using UnitySlotTower.Core.Run;

namespace UnitySlotTower.Tests.EditMode.Data
{
    [Description("spec 019 FR-305・FR-306: 出現のパターン（waves.csv の pattern 列）")]
    public sealed class WavePatternTests
    {
        // waves.csv のステージ2の行を、pattern を書き換えて足す（変換で敵を変えられる）。
        private static string AddStage2Pattern(string waves, int pattern, System.Func<string[], string[]> change = null)
        {
            var lines = waves.TrimEnd('\n').Split('\n');
            var extra = lines.Skip(1)
                .Select(line => line.Split(','))
                .Where(cells => cells[0] == "2" && cells[9] == "1")
                .Select(cells =>
                {
                    var copy = (string[])cells.Clone();
                    copy[9] = pattern.ToString();
                    return string.Join(",", change == null ? copy : change(copy));
                });
            return string.Join("\n", lines.Concat(extra)) + "\n";
        }

        private static string[] Errors(System.Collections.Generic.Dictionary<string, string> files) =>
            GameDataValidator.ValidateAll(files).Errors.Select(e => e.Message).ToArray();

        [Test]
        public void Project_Tables_Have_Run_Rewards_And_Valid_Patterns()
        {
            var files = TablePaths.ReadAll();

            Assert.That(Errors(files), Is.Empty);
            Assert.That(files.ContainsKey(RunRewardTable.FileName));
            var waves = CsvParser.Parse(WaveSchedule.FileName, files[WaveSchedule.FileName]);
            Assert.That(Enumerable.Range(1, 8).Select(stage => WaveSchedule.PatternCount(waves, stage)),
                Is.EqualTo(new[] { 1, 3, 3, 3, 3, 3, 3, 3 }), "G-05: ステージ1は1つ、2〜8は2〜3パターン");
        }

        [Test]
        [Description("FR-305: パターンの数はステージの pattern の最大")]
        public void Pattern_Count_Is_The_Largest_Pattern_Of_The_Stage()
        {
            var files = TablePaths.ReadAll();
            var waves = CsvParser.Parse(WaveSchedule.FileName,
                AddStage2Pattern(files[WaveSchedule.FileName], 9, cells => { cells[7] = "1"; return cells; }));

            Assert.That(WaveSchedule.PatternCount(waves, 2), Is.EqualTo(9));
            Assert.That(WaveSchedule.PatternCount(waves, 1), Is.EqualTo(1));
        }

        [Test]
        [Description("FR-305: ステージ2〜8のパターンは、敵か道の並びが互いに違う")]
        public void Patterns_Of_A_Stage_Differ()
        {
            var waves = CsvParser.Parse(WaveSchedule.FileName, TablePaths.ReadAll()[WaveSchedule.FileName]);
            for (var stage = 2; stage <= 8; stage++)
            {
                var signatures = Enumerable.Range(1, WaveSchedule.PatternCount(waves, stage))
                    .Select(pattern => string.Join(";", waves.Rows
                        .Where(r => r.GetInt("stage") == stage && WaveSchedule.PatternOf(r) == pattern)
                        .Select(r => $"{r.Get("wave")},{r.Get("time")},{r.Get("enemy_id")},{r.Get("path_id")},{r.Get("count")}")
                        .OrderBy(s => s, System.StringComparer.Ordinal)))
                    .ToList();
                Assert.That(signatures.Distinct().Count(), Is.EqualTo(signatures.Count), $"stage {stage}");
            }
        }

        [Test]
        [Description("FR-306: 同じ強さのパターンは通る")]
        public void Equal_Pattern_Passes()
        {
            var files = TablePaths.ReadAll();
            var existing = WaveSchedule.PatternCount(CsvParser.Parse(WaveSchedule.FileName, files[WaveSchedule.FileName]), 2);
            files[WaveSchedule.FileName] = AddStage2Pattern(files[WaveSchedule.FileName], existing + 1);

            Assert.That(Errors(files), Is.Empty);
        }

        [Test]
        [Description("FR-306: 強さの差が 15% を超えるとエラー")]
        public void Unbalanced_Pattern_Fails()
        {
            var files = TablePaths.ReadAll();
            var count = WaveSchedule.PatternCount(CsvParser.Parse(WaveSchedule.FileName, files[WaveSchedule.FileName]), 2);
            files[WaveSchedule.FileName] = AddStage2Pattern(files[WaveSchedule.FileName], count + 1,
                cells => { cells[7] = "1"; return cells; });

            Assert.That(Errors(files), Has.Some.Contains("ステージ 2 のパターン"));
        }

        [Test]
        [Description("FR-306: 抜けたパターン（3 があって 2 がない）はエラー")]
        public void Missing_Pattern_Fails()
        {
            var files = TablePaths.ReadAll();
            var count = WaveSchedule.PatternCount(CsvParser.Parse(WaveSchedule.FileName, files[WaveSchedule.FileName]), 2);
            files[WaveSchedule.FileName] = AddStage2Pattern(files[WaveSchedule.FileName], count + 2);

            Assert.That(Errors(files), Has.Some.Contains($"パターン {count + 1} の敵が"));
        }

        [Test]
        [Description("G-05: ステージ1は1パターンだけ")]
        public void Stage_One_Must_Have_One_Pattern()
        {
            var files = TablePaths.ReadAll();
            var lines = files[WaveSchedule.FileName].TrimEnd('\n').Split('\n');
            var extra = lines.Skip(1).Where(l => l.StartsWith("1,")).Select(l => l.Substring(0, l.Length - 1) + "2");
            files[WaveSchedule.FileName] = string.Join("\n", lines.Concat(extra)) + "\n";

            Assert.That(Errors(files), Has.Some.Contains("ステージ1の出現は1パターンだけ"));
        }

        [Test]
        [Description("FR-304: 報酬ごとに日本語モードの文言がある")]
        public void Project_Rewards_Have_Texts()
        {
            var files = TablePaths.ReadAll();
            var units = UnitTable.Load(CsvParser.Parse(UnitTable.FileName, files[UnitTable.FileName]));
            var rewards = RunRewardTable.Load(CsvParser.Parse(RunRewardTable.FileName, files[RunRewardTable.FileName]), units);
            var texts = Core.Ui.UiTexts.Parse(files[Core.Ui.UiTexts.FileName]);

            Assert.That(rewards.All.Where(r => !texts.TryGet(r.TextId, out _)).Select(r => r.TextId), Is.Empty);
            Assert.That(texts.TryGet("reward_title", out _), Is.True);
        }

        [Test]
        public void Broken_Reward_Row_Fails()
        {
            var files = TablePaths.ReadAll();
            files[RunRewardTable.FileName] += "bad,upgrade,wizard,1,0\n";

            Assert.That(GameDataValidator.ValidateAll(files).Errors.Select(e => e.File), Does.Contain(RunRewardTable.FileName));
        }
    }
}
