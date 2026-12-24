using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnitySlotTower.Battle;
using UnitySlotTower.Core.Battle;
using UnitySlotTower.Flow;
using Object = UnityEngine.Object;

namespace UnitySlotTower.Tests.PlayMode.Battle
{
    [Description("spec 025 FR-003・FR-004 (AC-002, AC-003): 上端の帯のステージ n/8 と、味方の配置数 n/上限（上限で赤）")]
    public sealed class StageDeployCountTests
    {
        private RunController _run;
        private BattleController _battle;
        private OperationBarStatus _status;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            yield return SceneManager.LoadSceneAsync("Game");
            _run = Object.FindAnyObjectByType<RunController>();
            _battle = Object.FindAnyObjectByType<BattleController>();
            _status = Object.FindAnyObjectByType<OperationBarStatus>();
            for (var i = 0; i < 60 && (_battle == null || _battle.Run == null); i++)
            {
                yield return null;
            }

            Assert.That(_battle != null && _battle.Run != null && _status != null, Is.True, "ステージ1が始まらない");
            Assert.That(_status.StageText != null && _status.DeployBar != null, Is.True,
                "ステージ・配置数の表示がない（Setup の Stage And Deploy Count (spec 025)）");
        }

        [UnityTest]
        public IEnumerator Stage_Shows_Current_Over_Total()
        {
            yield return null;
            Assert.That(_status.StageText.text, Is.EqualTo("1/8"));

            _run.State.AdvanceStage();
            _run.State.AdvanceStage();
            typeof(RunController).GetMethod("BeginStage", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(_run, null);
            yield return null;
            yield return null;
            Assert.That(_status.StageText.text, Is.EqualTo("3/8"));
        }

        [UnityTest]
        public IEnumerator Deploy_Count_Follows_Summon_And_Retreat_And_Turns_Red_At_Limit()
        {
            yield return StageTestUtil.WaitForIntro(_battle);
            yield return null;
            var normal = _status.DeployBar.ColorOf(0);
            Assert.That((_status.DeployBar.Lit, _status.DeployBar.Count), Is.EqualTo((0, 8)));

            _battle.Wallet.Add(500);
            Place("sword");
            yield return null;
            Assert.That(_status.DeployBar.Lit, Is.EqualTo(1));
            Assert.That(_status.DeployBar.ColorOf(0), Is.Not.EqualTo(normal).And.Not.EqualTo(_status.DeployFullColor));

            var unit = _battle.Field.Units.First(u => u.IsAlive);
            _battle.Deployment.Retreat(unit);
            yield return null;
            Assert.That((_status.DeployBar.Lit, _status.DeployBar.Count), Is.EqualTo((0, 8)));

            // 上限を1にして1体置くと上限に達して赤。
            typeof(UnitSummoner).GetField("_deployLimit", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(_battle.Summoner, 1);
            Place("archer");
            yield return null;
            Assert.That(_status.DeployBar.Lit, Is.EqualTo(1));
            Assert.That(_status.DeployBar.ColorOf(0), Is.EqualTo(_status.DeployFullColor));
        }

        // 置けるマスを探して置く。
        private void Place(string unitId)
        {
            var deployment = _battle.Deployment;
            var map = Object.FindAnyObjectByType<BattleFieldView>().Map;
            Assert.That(deployment.Select(unitId), Is.EqualTo(SummonResult.Summoned), $"{unitId} を召喚できない");
            for (var n = 0; n < map.Width * map.Height; n++)
            {
                var cell = new GridPoint(n % map.Width, (map.Height / 2 + n / map.Width) % map.Height);
                if (deployment.CanPlace(cell))
                {
                    deployment.SetCursor(cell);
                    break;
                }
            }

            Assert.That(deployment.ChooseCell(), Is.True, $"{unitId} を置けるマスがない");
            Assert.That(deployment.Confirm(), Is.EqualTo(SummonResult.Summoned), $"{unitId} を置けない");
        }
    }
}
