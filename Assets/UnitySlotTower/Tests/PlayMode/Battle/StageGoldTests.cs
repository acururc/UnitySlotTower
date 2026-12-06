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
    [Description("spec 021 変更6〜8 FR-012・AC-008: お金の倍率の段ごとに黄金の縁がつまみの周り→札の上→左右の辺へ広がり、きらめきが増え、札・つまみに重ならず HUD の後ろに描かれ、クリックを通し、ステージの開始で消える")]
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
            // 変更9: 発動中のスキルの欄は、縁が出ていなくても左の縁の内側にある。
            Assert.That(fountain.SkillTrayClearance, Is.GreaterThanOrEqualTo(-0.5f), "縁が無いとき、スキルの欄が左の縁の場所に重なる");

            var widths = new float[5];
            var sides = new float[5];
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
                // 変更7: きらめきは段ごとに増える。変更8: 下の縁は札の列・つまみに重ならない。
                glints[stage] = fountain.FrameGlintCount;
                Assert.That(fountain.FrameHudOverlap(), Is.EqualTo(0f).Within(0.01f), $"{stage}段目: 縁が札の列・つまみに重なる");
            }

            // 1段目は下の中央だけ、2段目で下の辺すべて（以後は同じ）、3段目で左右の下半分、4段目で左右の上まで。
            Assert.That((widths[1] < widths[2] * 0.75f, Mathf.Approximately(widths[2], widths[4]), sides[3] > 0f, sides[4] > sides[3] * 1.8f),
                Is.EqualTo((true, true, true, true)),
                $"縁の広がりが段と合わない（下の幅 {widths[1]:0}/{widths[2]:0}/{widths[4]:0}、左右の長さ {sides[3]:0}/{sides[4]:0}）");
            Assert.That((glints[1] > 0, glints[4] > glints[1], fountain.FrameBehindHud), Is.EqualTo((true, true, true)),
                $"きらめき（{glints[1]}/{glints[4]}）の数が段と合わない・縁が HUD より手前に描かれる");
            // 変更9: 4段目は角が片側3つ（つまみの上の外角、つまみの下・モニターの下の内角）出て、帯と角が重ならない。スキルの欄は縁の内側。
            // 変更11: つまみが縁の太さより低いと、つまみの横の角2つずつは出ない。
            Assert.That((fountain.FrameJointCount, fountain.FrameSeamOverlap() < 0.01f, fountain.SkillTrayClearance >= -0.5f), Is.EqualTo((fountain.IsFrameTabStepped ? 6 : 2, true, true)),
                $"角の数・継ぎ目の重なり（{fountain.FrameSeamOverlap():0}）・スキルの欄の位置（{fountain.SkillTrayClearance:0}）が違う");

            // 札を閉じると下の縁は戦闘モニターの下端へ下がり、つまみの上を回り込む（重ならない）。
            var drawer = Object.FindAnyObjectByType<CardDrawer>();
            var openWidth = fountain.FrameBottomWidth;
            drawer.Snap(false);
            yield return null;
            yield return null;
            Assert.That((fountain.IsFrameBottomShown, fountain.FrameHudOverlap() < 0.01f, fountain.FrameSideLength > sides[4], fountain.FrameSeamOverlap() < 0.01f),
                Is.EqualTo((true, true, true, true)), $"札を閉じたとき縁が下がらない・つまみに重なる（下の幅 {openWidth:0}→{fountain.FrameBottomWidth:0}）");
            drawer.Snap(true);

            // 次のステージ（同じ番号で始め直す）で倍率が 1 に戻り、縁が消える。
            battle.BeginStage(Object.FindAnyObjectByType<RunController>().State);
            yield return null;
            yield return null;
            Assert.That((battle.Field.Effects.MoneyRate, fountain.FrameStage, fountain.IsFrameBottomShown, fountain.IsFrameSideShown),
                Is.EqualTo((1d, 0, false, false)), "ステージの開始で縁が消えない");
            Assert.That(fountain.FrameGlintCount, Is.EqualTo(0), "ステージの開始できらめきが消えない");
        }
    }
}
