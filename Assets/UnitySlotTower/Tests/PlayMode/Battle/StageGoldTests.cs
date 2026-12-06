using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnitySlotTower.Battle;
using UnitySlotTower.Core.Slot;
using UnitySlotTower.Flow;

namespace UnitySlotTower.Tests.PlayMode.Battle
{
    [Description("spec 021 変更5 FR-012・AC-008: お金の倍率が 1 より上の間は戦場が金色（明かり・光の粒・敵のきらめき）で、ステージの開始で元に戻る")]
    public sealed class StageGoldTests
    {
        [UnityTest]
        public IEnumerator Stage_Stays_Gold_While_The_Money_Rate_Is_Up_And_Resets_At_The_Next_Stage()
        {
            yield return SceneManager.LoadSceneAsync("Game");
            var battle = Object.FindAnyObjectByType<BattleController>();
            for (var i = 0; i < 300 && battle.Field == null; i++)
            {
                yield return null;
            }

            Assert.That(battle?.Field, Is.Not.Null, "Game シーンの戦闘が始まらない");
            yield return StageTestUtil.WaitForIntro(battle);
            var fountain = Object.FindAnyObjectByType<CoinFountainEffect>();
            yield return null;
            Assert.That((battle.Field.Effects.MoneyRate, fountain.StageGoldAlpha, fountain.MoteCount), Is.EqualTo((1d, 0f, 0)),
                "倍率が 1 なのに戦場が金色");

            // コインの効果を入れて待ちを進め、倍率を上げる（演出の流れは SlotCabinetEffectTests が見る）。
            battle.Field.ApplySlot(SlotSymbol.Coin);
            battle.Field.AdvanceEffectDelays(battle.Field.Effects.CoinDelaySteps + 1);
            Assert.That(battle.Field.Effects.MoneyRate, Is.GreaterThan(1d), "倍率が上がらない");
            var shimmers = fountain.ShimmerCount;
            var until = Time.realtimeSinceStartup + 5f;
            while (fountain.ShimmerCount == shimmers && Time.realtimeSinceStartup < until)
            {
                yield return null;
            }

            Assert.That((fountain.StageGoldAlpha > 0f, fountain.MoteCount > 0, fountain.ShimmerCount > shimmers),
                Is.EqualTo((true, true, true)), "倍率が上がっても戦場の金色・光の粒・敵のきらめきが出ない");
            yield return new WaitForSeconds(0.5f);
            Assert.That((fountain.StageGoldAlpha > 0f, fountain.MoteCount > 0), Is.EqualTo((true, true)), "戦場の金色が続かない");

            // 次のステージ（同じ番号で始め直す）で倍率が 1 に戻り、金色が消える。
            battle.BeginStage(Object.FindAnyObjectByType<RunController>().State);
            yield return null;
            yield return null;
            Assert.That((battle.Field.Effects.MoneyRate, fountain.StageGoldAlpha, fountain.MoteCount), Is.EqualTo((1d, 0f, 0)),
                "ステージの開始で戦場の金色が消えない");
        }
    }
}
