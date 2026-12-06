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
    [Description("spec 021 変更6・変更7 FR-012・AC-008: お金の倍率の段ごとに黄金の縁が下の中央→下の辺→左右の辺へ広がり、宝石飾りときらめきが増え、クリックを通し、ステージの開始で消える")]
    public sealed class StageGoldTests
    {
        [UnityTest]
        public IEnumerator Gold_Frame_Grows_With_The_Money_Rate_And_Resets_At_The_Next_Stage()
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
            Assert.That((battle.Field.Effects.MoneyRate, fountain.FrameStage, fountain.IsFrameBottomShown, fountain.IsFrameSideShown),
                Is.EqualTo((1d, 0, false, false)), "倍率が 1 なのに縁が出る");

            var widths = new float[5];
            var sides = new float[5];
            var ornaments = new int[5];
            var glints = new int[5];
            for (var stage = 1; stage <= 4; stage++)
            {
                // コインの効果を入れて待ちを進め、倍率を1段上げる（演出の流れは SlotCabinetEffectTests が見る）。
                battle.Field.ApplySlot(SlotSymbol.Coin);
                battle.Field.AdvanceEffectDelays(battle.Field.Effects.CoinDelaySteps + 1);
                yield return new WaitForSeconds(1f);
                widths[stage] = fountain.FrameBottomWidth;
                sides[stage] = fountain.FrameSideLength;
                Assert.That((fountain.FrameStage, fountain.IsFrameBottomShown, fountain.IsFrameSideShown == stage >= 3, fountain.FrameBlocksClicks),
                    Is.EqualTo((stage, true, true, false)), $"{stage}段目: 段が違う・下の縁が出ない・左右の縁が出る段が違う・縁がクリックを受ける");
                // 変更7: 宝石飾りは1段目で下の中央、2段目から下の両角も。きらめきは段ごとに増える。
                ornaments[stage] = fountain.FrameOrnamentCount;
                glints[stage] = fountain.FrameGlintCount;
            }

            // 1段目は下の中央だけ、2段目で下の辺すべて（以後は同じ）、3段目で左右の下半分、4段目で左右の上まで。
            Assert.That((widths[1] < widths[2] * 0.5f, Mathf.Approximately(widths[2], widths[4]), sides[3] > 0f, sides[4] > sides[3] * 1.8f),
                Is.EqualTo((true, true, true, true)),
                $"縁の広がりが段と合わない（下の幅 {widths[1]:0}/{widths[2]:0}/{widths[4]:0}、左右の長さ {sides[3]:0}/{sides[4]:0}）");
            Assert.That((ornaments[1], ornaments[2], ornaments[4], glints[1] > 0, glints[4] > glints[1]), Is.EqualTo((1, 3, 3, true, true)),
                $"宝石飾り（{ornaments[1]}/{ornaments[2]}/{ornaments[4]}）・きらめき（{glints[1]}/{glints[4]}）の数が段と合わない");

            // 次のステージ（同じ番号で始め直す）で倍率が 1 に戻り、縁が消える。
            battle.BeginStage(Object.FindAnyObjectByType<RunController>().State);
            yield return null;
            yield return null;
            Assert.That((battle.Field.Effects.MoneyRate, fountain.FrameStage, fountain.IsFrameBottomShown, fountain.IsFrameSideShown),
                Is.EqualTo((1d, 0, false, false)), "ステージの開始で縁が消えない");
            Assert.That((fountain.FrameOrnamentCount, fountain.FrameGlintCount), Is.EqualTo((0, 0)), "ステージの開始で宝石飾り・きらめきが消えない");
        }
    }
}
