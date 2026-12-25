using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnitySlotTower.Battle;
using UnitySlotTower.Core.Slot;
using UnitySlotTower.Flow;

namespace UnitySlotTower.Tests.PlayMode.Flow
{
    [Description("spec 019 FR-301・FR-303・FR-304 (AC-301, AC-304): ステージクリアの後に図柄の重みの3択（spec 028）が出て、選ぶと効いて次のステージへ進む")]
    public sealed class RewardChoiceTests
    {
        private bool _runInBackground;
        private InputSettings.EditorInputBehaviorInPlayMode _editorBehavior;
        private InputSettings.BackgroundBehavior _backgroundBehavior;
        private readonly List<InputDevice> _disabled = new List<InputDevice>();
        private Keyboard _keyboard;
        private RunController _run;
        private BattleController _battle;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _runInBackground = Application.runInBackground;
            Application.runInBackground = true;
            // 実機のフォーカスに左右されず、テストのキーボードがゲームに届くようにする（ほかのキーボードのテストと同じ）。
            _editorBehavior = InputSystem.settings.editorInputBehaviorInPlayMode;
            _backgroundBehavior = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            RunController.SkipRewardChoice = false;
            _disabled.Clear();
            foreach (var device in InputSystem.devices)
            {
                if (device.enabled) _disabled.Add(device);
            }

            foreach (var device in _disabled)
            {
                InputSystem.DisableDevice(device);
            }

            _keyboard = InputSystem.AddDevice<Keyboard>("Test Keyboard");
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
            for (var i = 0; i < 60 && (_battle == null || _battle.Run == null); i++)
            {
                yield return null;
            }

            Assert.That(_run != null && _run.RewardScreen != null && _battle.Run != null, Is.True,
                "Game シーンに RunController・報酬の3択がないか、ステージ1が始まらない");
        }

        [TearDown]
        public void TearDown()
        {
            RunController.SkipRewardChoice = true;
            Time.timeScale = 1f;
            Application.runInBackground = _runInBackground;
            InputSystem.settings.editorInputBehaviorInPlayMode = _editorBehavior;
            InputSystem.settings.backgroundBehavior = _backgroundBehavior;
            InputSystem.RemoveDevice(_keyboard);
            foreach (var device in _disabled)
            {
                InputSystem.EnableDevice(device);
            }

            _disabled.Clear();
        }

        private IEnumerator ClearStageOneAndWaitForChoice()
        {
            yield return StageTestUtil.ClearStage(_battle);
            yield return StageTestUtil.WaitForVictory(_battle);
            var screen = _run.RewardScreen;
            for (var i = 0; i < 30 && !screen.IsOpen; i++)
            {
                yield return null;
            }

            Assert.That(screen.IsOpen, Is.True, "ステージ1のクリア後に3択が出ない");
            Assert.That((_run.State.StageIndex, screen.Choices.Count), Is.EqualTo((1, 3)), "選ぶ前に次のステージへ進んだ");
            // 乱数は先頭固定（FirstChoiceRandom）: 上げは赤7、下げは下げられる図柄の先頭から順に（同じ組は並べない）。
            Assert.That(new[] { screen.Choices[0].Id, screen.Choices[1].Id, screen.Choices[2].Id },
                Is.EqualTo(new[] { "shift:red7>blue7", "shift:red7>green7", "shift:red7>yellow7" }));
        }

        private static RewardChoiceScreen.Card[] Cards(RewardChoiceScreen screen) =>
            (RewardChoiceScreen.Card[])typeof(RewardChoiceScreen)
                .GetField("cards", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .GetValue(screen);

        private static void AssertInsideAndApart(RewardChoiceScreen.Card card, TMPro.TMP_Text now, TMPro.TMP_Text after, string side)
        {
            var root = (RectTransform)card.button.transform;
            var nowBounds = RectTransformUtility.CalculateRelativeRectTransformBounds(root, now.transform);
            var afterBounds = RectTransformUtility.CalculateRelativeRectTransformBounds(root, after.transform);
            var rect = root.rect;
            var left = nowBounds.min.x - rect.xMin;
            var right = rect.xMax - afterBounds.max.x;
            // spec 032: いまの割合は左に小さく、後の割合は右に大きく置く（中央ぞろえではない）。
            Assert.That(Mathf.Min(left, right), Is.GreaterThan(rect.width * 0.02f), $"{side}の割合が枠に触れそう");
            var apart = nowBounds.max.x <= afterBounds.min.x || nowBounds.min.y >= afterBounds.max.y;
            Assert.That(apart, Is.True, $"{side}のいまと後の割合が重なる: {nowBounds} / {afterBounds}");
        }

        private void TakeShift(SlotSymbol up, SlotSymbol down) =>
            _run.State.ApplyReward(Core.Run.RunReward.Shift(_run.State.RewardTable.All[0], up, down));

        [UnityTest]
        [Description("spec 028 AC-003: 札は上げる図柄と下げる図柄の絵、それぞれの揃う割合（いま→後の %）。文字は % だけ")]
        public IEnumerator Cards_Show_Up_And_Down_Symbols_With_Shares()
        {
            TakeShift(SlotSymbol.Red7, SlotSymbol.Coin);
            yield return ClearStageOneAndWaitForChoice();
            var screen = _run.RewardScreen;
            var cards = Cards(screen);

            for (var i = 0; i < 3; i++)
            {
                Assert.That(cards[i].icon.enabled && cards[i].icon.sprite != null, Is.True, $"札{i + 1}に上げる図柄の絵がない");
                Assert.That(cards[i].downRow.activeSelf && cards[i].downIcon.enabled && cards[i].downIcon.sprite != null, Is.True,
                    $"札{i + 1}に下げる図柄の絵がない");
                Assert.That(cards[i].button.GetComponentsInChildren<TMPro.TMP_Text>(),
                    Is.EquivalentTo(new[] { cards[i].nowShare, cards[i].afterShare, cards[i].downNowShare, cards[i].downAfterShare }),
                    "札に % 以外の文字がある");
            }

            Assert.That((cards[0].icon.sprite.name, cards[0].downIcon.sprite.name), Is.EqualTo(("red7", "blue7")));
            // 赤7は 5/21 → 7/21、青7は 3/21 → 1/21（合計 21 のまま）。
            Assert.That((screen.NowPercentOf(0), screen.AfterPercentOf(0)), Is.EqualTo((24, 33)));
            Assert.That((screen.DownNowPercentOf(0), screen.DownAfterPercentOf(0)), Is.EqualTo((14, 5)));
            Assert.That((cards[0].nowShare.text, cards[0].afterShare.text, cards[0].downNowShare.text, cards[0].downAfterShare.text),
                Is.EqualTo(("24%", "33%", "14%", "5%")));
            Assert.That(cards[0].afterShare.color, Is.Not.EqualTo(cards[0].nowShare.color), "増える側の色");
            Assert.That(cards[0].downAfterShare.color, Is.Not.EqualTo(cards[0].downNowShare.color), "減る側の色");
            Assert.That(cards[0].downAfterShare.color, Is.Not.EqualTo(cards[0].afterShare.color), "増える・減るが同じ色");
            // D6: 絵の後ろの光は上げる図柄（赤7）の色。割合は枠に触れず、いまと後が重ならない。
            var glow = cards[0].glow.color;
            Assert.That(cards[0].glow.enabled && glow.a > 0f && glow.r > glow.g + 0.3f && glow.r > glow.b + 0.3f, Is.True,
                $"赤7の光が赤くない: {glow}");
            Canvas.ForceUpdateCanvases();
            AssertInsideAndApart(cards[0], cards[0].nowShare, cards[0].afterShare, "上げ");
            AssertInsideAndApart(cards[0], cards[0].downNowShare, cards[0].downAfterShare, "下げ");
            // FR-006: 選んでいる札（最初は左）だけ光って上へ浮く。
            Assert.That((cards[0].frame.activeSelf, cards[1].frame.activeSelf), Is.EqualTo((true, false)));
            Assert.That(((RectTransform)cards[0].button.transform).anchoredPosition.y,
                Is.GreaterThan(((RectTransform)cards[1].button.transform).anchoredPosition.y), "選んでいる札が浮かない");
        }

        [UnityTest]
        [Description("spec 028 AC-002・AC-003: 重み 1 の図柄は下げに出ない。コインの札にも絵と割合が出て、選ぶと上げ +2・下げ -2")]
        public IEnumerator Weight_One_Symbols_Are_Skipped_And_Coin_Can_Be_Lowered()
        {
            // 青・緑・黄の7を 1 まで下げる（赤7は 9）。下げられるのはバー・コイン・白7だけ。
            foreach (var down in new[] { SlotSymbol.Blue7, SlotSymbol.Green7, SlotSymbol.Yellow7 })
            {
                TakeShift(SlotSymbol.Red7, down);
            }

            yield return StageTestUtil.ClearStage(_battle);
            yield return StageTestUtil.WaitForVictory(_battle);
            var screen = _run.RewardScreen;
            for (var i = 0; i < 30 && !screen.IsOpen; i++) yield return null;
            Assert.That(screen.IsOpen, Is.True, "ステージ1のクリア後に3択が出ない");
            Assert.That(screen.Choices.Select(c => c.Id).ToArray(),
                Is.EqualTo(new[] { "shift:red7>bar", "shift:red7>coin", "shift:red7>white7" }));

            var cards = Cards(screen);
            Assert.That((cards[1].icon.sprite.name, cards[1].downIcon.sprite.name), Is.EqualTo(("red7", "coin")));
            // 赤7 9/21 → 11/21、コイン 3/21 → 1/21。
            Assert.That((screen.NowPercentOf(1), screen.AfterPercentOf(1), screen.DownNowPercentOf(1), screen.DownAfterPercentOf(1)),
                Is.EqualTo((43, 52, 14, 5)));

            screen.Choose(1);
            yield return null;
            var cabinet = Object.FindAnyObjectByType<UnitySlotTower.Slot.SlotCabinet>();
            Assert.That((_run.State.StageIndex, cabinet.DrawWeight(SlotSymbol.Red7), cabinet.DrawWeight(SlotSymbol.Coin)),
                Is.EqualTo((2, 11, 1)), "選んだ札（赤7 +2・コイン -2）が抽選の重みに入っていない");
        }

        [UnityTest]
        [Description("AC-301: ステージ1〜7のクリアごとに3択が出て、ステージ8のクリアでは出ずにリザルトへ進む")]
        public IEnumerator Choice_Appears_After_Stages_One_To_Seven_But_Not_Eight()
        {
            // 先頭固定の乱数では赤7ばかり上がり、下げられる図柄が先に尽きる。ここだけ実際の乱数で通す。
            var fixedRandom = RunController.RandomOverride;
            RunController.RandomOverride = new Core.Simulation.SeededRandom(1);
            SceneManager.sceneLoaded += StageTestUtil.UseShortWaves;
            try
            {
                yield return SceneManager.LoadSceneAsync("Game");
                yield return null;
            }
            finally
            {
                SceneManager.sceneLoaded -= StageTestUtil.UseShortWaves;
                RunController.RandomOverride = fixedRandom;
            }

            _run = Object.FindAnyObjectByType<RunController>();
            _battle = Object.FindAnyObjectByType<BattleController>();
            var screen = _run.RewardScreen;
            for (var stage = 1; stage <= 7; stage++)
            {
                yield return StageTestUtil.ClearStage(_battle);
                yield return StageTestUtil.WaitForVictory(_battle);
                for (var i = 0; i < 30 && !screen.IsOpen; i++) yield return null;
                Assert.That((screen.IsOpen, _run.State.StageIndex), Is.EqualTo((true, stage)), $"ステージ{stage}のクリア後に3択が出ない");
                Assert.That(screen.Choices.Count, Is.EqualTo(3));
                screen.Choose(0);
                yield return null;
                Assert.That(_run.State.StageIndex, Is.EqualTo(stage + 1));
            }

            yield return StageTestUtil.FinishStage(_battle);
            for (var i = 0; i < 10; i++) yield return null;
            Assert.That((_battle.IsFinished, _battle.Run.IsRunCleared, screen.IsOpen), Is.EqualTo((true, true, false)),
                "ステージ8のクリアで3択が出たか、リザルトへ進まない");
            var bonuses = Enumerable.Range(0, SlotSymbols.Count).Select(s => _run.State.Rewards.WeightBonus((SlotSymbol)s)).ToArray();
            Assert.That(bonuses.Sum(), Is.Zero, "重みの合計が変わった");
            Assert.That(bonuses.All(b => b >= -2) && bonuses.Any(b => b > 0), Is.True, "7回の札が重みに入っていないか、下限を割った");
        }

        [UnityTest]
        [Description("AC-301・AC-304: クリックで選ぶと閉じて、報酬が効いた状態でステージ2が始まる")]
        public IEnumerator Clicking_A_Card_Applies_It_And_Starts_The_Next_Stage()
        {
            yield return ClearStageOneAndWaitForChoice();
            var screen = _run.RewardScreen;
            var cards = Cards(screen);

            cards[1].button.onClick.Invoke();
            yield return null;

            Assert.That(screen.IsOpen, Is.False);
            Assert.That(_run.State.StageIndex, Is.EqualTo(2));
            var cabinet = Object.FindAnyObjectByType<UnitySlotTower.Slot.SlotCabinet>();
            Assert.That((cabinet.DrawWeight(SlotSymbol.Red7), cabinet.DrawWeight(SlotSymbol.Green7), _battle.Run.Field.Effects.SymbolRate(SlotSymbol.Red7)),
                Is.EqualTo((5, 1, 1d)), "選んだ札（赤7 +2・緑7 -2）が抽選の重みに入っていないか、効果の強さが変わった");
        }

        [UnityTest]
        [Description("AC-304: 左右で選び Enter で決められる")]
        public IEnumerator Keyboard_Selects_And_Confirms_A_Card()
        {
            yield return ClearStageOneAndWaitForChoice();
            var screen = _run.RewardScreen;
            yield return null; // 開いたフレームの Enter は受け付けない。

            yield return Press(Key.RightArrow, () => screen.Selected == 1);
            Assert.That(screen.Selected, Is.EqualTo(1), "右で札が動かない");
            yield return Press(Key.RightArrow, () => screen.Selected == 2);
            Assert.That(screen.Selected, Is.EqualTo(2), "右で札が動かない");
            yield return Press(Key.Enter, () => !screen.IsOpen);
            Assert.That(screen.IsOpen, Is.False, "Enter で決まらない");

            Assert.That(_run.State.StageIndex, Is.EqualTo(2));
            Assert.That((_run.State.Rewards.WeightBonus(SlotSymbol.Red7), _run.State.Rewards.WeightBonus(SlotSymbol.Yellow7)), Is.EqualTo((2, -2)));
        }

        // 1フレームだけ押すと取りこぼすことがあるので、効果が出るまで押し続けて離す（ResultFlowTests と同じ）。
        private IEnumerator Press(Key key, System.Func<bool> done)
        {
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(key));
            for (var i = 0; i < 60; i++)
            {
                yield return null;
                if (done())
                {
                    break;
                }
            }

            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            yield return null;
            yield return null;
        }
    }
}
