using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnitySlotTower.Battle;
using UnitySlotTower.Core.Battle;
using UnitySlotTower.Flow;

namespace UnitySlotTower.Tests.PlayMode.Battle
{
    [Description("spec 031 AC-003: ステージ3（屋上）は所持金を ¥240 まで補い、置く場所のない札は暗く、選べない")]
    public sealed class RooftopStageTests
    {
        [UnityTest]
        public IEnumerator Rooftop_Tops_Up_Money_And_Dims_Ground_Cards()
        {
            yield return SceneManager.LoadSceneAsync("Game");
            var run = Object.FindAnyObjectByType<RunController>();
            var battle = Object.FindAnyObjectByType<BattleController>();
            for (var i = 0; i < 300 && battle.Field == null; i++) yield return null;
            run.State.AdvanceStage();
            run.State.AdvanceStage();
            run.State.Money.Reset(10);
            typeof(RunController).GetMethod("BeginStage", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(run, null);
            yield return StageTestUtil.WaitForIntro(battle);
            yield return new WaitForSeconds(0.5f);

            var view = Object.FindAnyObjectByType<BattleFieldView>();
            Assert.That((battle.StageNumber, view.Map.Id, view.Look != null ? view.Look.themeId : null, battle.Wallet.Coins),
                Is.EqualTo((3, "roof_a", "rooftop", 240)));
            Assert.That(battle.Deployment.Select("sword"), Is.EqualTo(SummonResult.NoTile));
            Assert.That(battle.Deployment.Phase, Is.EqualTo(DeployPhase.Idle));
            foreach (var icon in Object.FindObjectsByType<UnitBarIcon>(FindObjectsSortMode.None))
            {
                var body = (UnityEngine.UI.Graphic)typeof(UnitBarIcon).GetField("body", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(icon);
                var ground = battle.Units.All[icon.Slot].Tile == UnitTile.Ground;
                Assert.That(body.color.maxColorComponent < icon.JobColor.maxColorComponent * 0.95f, Is.EqualTo(ground),
                    $"{battle.Units.All[icon.Slot].Id} の札の明るさ（{body.color} / {icon.JobColor}）");
            }

            Assert.That(battle.Deployment.Select("archer"), Is.EqualTo(SummonResult.Summoned));
        }
    }
}
