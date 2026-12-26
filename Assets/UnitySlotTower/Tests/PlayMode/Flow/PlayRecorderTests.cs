using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnitySlotTower.Battle;
using UnitySlotTower.Core.Battle;
using UnitySlotTower.Flow;
using UnitySlotTower.Slot;
using Object = UnityEngine.Object;

namespace UnitySlotTower.Tests.PlayMode.Flow
{
    [Description("spec 038: プレイの記録。操作と戦闘の出来事が1行ずつ残り、20周分だけ残し、書けなくてもゲームは止まらない")]
    public sealed class PlayRecorderTests
    {
        private string _directory;
        private bool _runInBackground;
        private RunController _run;
        private BattleController _battle;

        [SetUp]
        public void SetUp()
        {
            _runInBackground = Application.runInBackground;
            Application.runInBackground = true;
            _directory = Path.Combine(Path.GetTempPath(), "unityslottower-playlog-" + Guid.NewGuid().ToString("N"));
            PlayRecorder.DirectoryOverride = _directory;
            PlayRecorder.Disabled = false;
        }

        [TearDown]
        public void TearDown()
        {
            PlayRecorder.Disabled = true;
            PlayRecorder.DirectoryOverride = null;
            RunController.SkipRewardChoice = true;
            Time.timeScale = 1f;
            Application.runInBackground = _runInBackground;
            // 開いたままの記録を閉じてから消す。
            var recorder = Object.FindAnyObjectByType<PlayRecorder>();
            if (recorder != null) Object.DestroyImmediate(recorder);
            if (Directory.Exists(_directory)) Directory.Delete(_directory, true);
            if (File.Exists(_directory)) File.Delete(_directory);
        }

        private IEnumerator LoadGame()
        {
            SceneManager.sceneLoaded += StageTestUtil.UseShortWaves;
            try
            {
                yield return SceneManager.LoadSceneAsync("Game");
            }
            finally
            {
                SceneManager.sceneLoaded -= StageTestUtil.UseShortWaves;
            }

            _run = Object.FindAnyObjectByType<RunController>();
            _battle = Object.FindAnyObjectByType<BattleController>();
            for (var i = 0; i < 60 && _battle.Run == null; i++) yield return null;
            yield return StageTestUtil.WaitForIntro(_battle);
        }

        private string[] Lines()
        {
            using (var stream = new FileStream(Directory.GetFiles(_directory).Single(), FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (var reader = new StreamReader(stream))
            {
                return reader.ReadToEnd().Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
            }
        }

        private string Last(string kind)
        {
            var line = Lines().LastOrDefault(l => l.StartsWith("{\"e\":\"" + kind + "\""));
            Assert.That(line, Is.Not.Null, $"{kind} の行がない");
            return line;
        }

        private BattleUnit Place(string id)
        {
            var deployment = _battle.Deployment;
            Assert.That(deployment.Select(id), Is.EqualTo(SummonResult.Summoned), "味方を選べない");
            for (var y = 0; y < _battle.Run.Map.Height; y++)
            {
                for (var x = 0; x < _battle.Run.Map.Width; x++)
                {
                    deployment.SetCursor(new GridPoint(x, y));
                    if (!deployment.ChooseCell()) continue;
                    deployment.SetFacing(Facing.Up);
                    Assert.That(deployment.Confirm(), Is.EqualTo(SummonResult.Summoned), "味方を置けない");
                    return _battle.Field.Units.Last();
                }
            }

            throw new AssertionException("置けるマスがない");
        }

        [UnityTest]
        [Description("AC-001: 開始・置く・強化・回す・下げる・一時停止・本拠地への侵入・終了・やり直し・3択が正しい値で残る")]
        public IEnumerator Actions_And_Battle_Events_Are_Written()
        {
            RunController.SkipRewardChoice = false;
            yield return LoadGame();
            var state = _run.State;
            Assert.That(Last("stage"), Does.Contain("\"stage\":1").And.Contain("\"retry\":false").And.Contain("\"pattern\":1")
                .And.Contain($"\"money\":{state.Money.Coins},").And.Contain("sword:1"));

            state.Money.Add(1000);
            var unit = Place("sword");
            yield return null;
            Assert.That(Last("place"), Does.Contain($"\"unit\":\"sword\",\"x\":{unit.Cell.X},\"y\":{unit.Cell.Y},\"facing\":\"Up\",\"money\":{state.Money.Coins}}}"));

            Assert.That(_battle.Deployment.Upgrade("sword"), Is.EqualTo(UpgradeResult.Upgraded));
            yield return null;
            Assert.That(Last("upgrade"), Does.Contain("\"unit\":\"sword\",\"level\":2,\"cost\":600"));

            _battle.SetPaused(true);
            yield return null;
            Last("pause");
            _battle.SetPaused(false);
            yield return null;
            Last("resume");

            var cabinet = Object.FindAnyObjectByType<SlotCabinet>();
            typeof(SlotCabinet).GetMethod("OnLever", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(cabinet, null);
            Assert.That(cabinet.SpinCount, Is.EqualTo(1), "レバーを引けない");
            Assert.That(Last("spin"), Does.Contain($"\"bet\":{cabinet.SpinBet},\"showcase\":false").And
                .Contain("\"hits\":\"" + string.Join(" ", cabinet.Hits.Select(h => h.Symbol)) + "\""));

            _battle.Deployment.Retreat(unit);
            yield return null;
            Assert.That(Last("retreat"), Does.Contain("\"unit\":\"sword\""));
            Assert.That(Lines().Any(l => l.Contains("\"fell\"")), Is.False, "下げた味方が倒れたことになっている");

            var before = state.Life;
            yield return StageTestUtil.ClearStage(_battle);
            yield return null;
            Assert.That(Last("end"), Does.Contain("\"win\":true").And.Contain($"\"life\":{state.Life}}}"));
            Assert.That(Lines().Count(l => l.StartsWith("{\"e\":\"leak\"")) + Lines().Count(l => l.StartsWith("{\"e\":\"kill\"")),
                Is.EqualTo(1), "敵1体の結末が1行にならない");
            if (state.Life < before) Assert.That(Last("damage"), Does.Contain($"\"lost\":{before - state.Life},"));
            Last("sec");

            yield return StageTestUtil.WaitForVictory(_battle);
            for (var i = 0; i < 60 && !_run.RewardScreen.IsOpen; i++) yield return null;
            var choices = _run.RewardScreen.Choices.Select(c => c.Id).ToArray();
            Assert.That(choices, Has.Length.EqualTo(3), "3択が出ない");
            _run.RewardScreen.Choose(1);
            Assert.That(Last("reward"), Does.Contain($"\"choices\":\"{string.Join(" ", choices)}\",\"chosen\":\"{choices[1]}\""));
            Assert.That(Last("stage"), Does.Contain("\"stage\":2").And.Contain("\"retry\":false"));

            _run.RetryStage();
            Assert.That(Last("stage"), Does.Contain("\"stage\":2").And.Contain("\"retry\":true"));
        }

        [Test]
        [Description("AC-002: 21周目で最も古い1つが消える")]
        public void Only_The_Newest_Twenty_Are_Kept()
        {
            Directory.CreateDirectory(_directory);
            for (var i = 1; i <= PlayLogFile.KeepFiles; i++) File.WriteAllText(Path.Combine(_directory, $"20200101-0000{i:00}-000.jsonl"), "");
            using (var log = new PlayLogFile(_directory))
            {
                log.Begin("run").End();
                var names = Directory.GetFiles(_directory).Select(Path.GetFileName).ToArray();
                Assert.That(names, Has.Length.EqualTo(PlayLogFile.KeepFiles));
                Assert.That(names, Has.No.Member("20200101-000001-000.jsonl").And.Member("20200101-000002-000.jsonl")
                    .And.Member(Path.GetFileName(log.FilePath)));
            }
        }

        [UnityTest]
        [Description("AC-002: 保存先に書けなくても（同じ名前のファイルがある）例外を出さず、ステージが始まる")]
        public IEnumerator Unwritable_Directory_Does_Not_Stop_The_Game()
        {
            File.WriteAllText(_directory, "ふさぐ");
            yield return LoadGame();
            var recorder = Object.FindAnyObjectByType<PlayRecorder>();
            Assert.That((recorder != null, recorder.FilePath, _battle.Run.Phase), Is.EqualTo((true, (string)null, WavePhase.Fighting)));
            yield return null;
        }
    }
}
