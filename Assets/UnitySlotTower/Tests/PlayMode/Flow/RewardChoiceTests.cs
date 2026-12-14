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
    [Description("spec 019 FR-301・FR-303・FR-304 (AC-301, AC-304): ステージクリアの後に図柄の強化の3択が出て、選ぶと効いて次のステージへ進む")]
    public sealed class RewardChoiceTests
    {
        private bool _runInBackground;
        private readonly List<InputDevice> _disabled = new List<InputDevice>();
        private Keyboard _keyboard;
        private RunController _run;
        private BattleController _battle;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _runInBackground = Application.runInBackground;
            Application.runInBackground = true;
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
            // 乱数は先頭固定（FirstChoiceRandom）: run_rewards.csv の先頭3つ。
            Assert.That(new[] { screen.Choices[0].Id, screen.Choices[1].Id, screen.Choices[2].Id },
                Is.EqualTo(new[] { "red_up", "blue_up", "green_up" }));
        }

        private static RewardChoiceScreen.Card[] Cards(RewardChoiceScreen screen) =>
            (RewardChoiceScreen.Card[])typeof(RewardChoiceScreen)
                .GetField("cards", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .GetValue(screen);

        [UnityTest]
        [Description("AC-304 (G-11)・spec 025 AC-001: 札は図柄の絵・揃う割合（いま→後の %）・段の印（いま→後）。最大2段なので印は2つずつ")]
        public IEnumerator Cards_Show_The_Symbol_And_Level_Pips()
        {
            _run.State.ApplyReward(_run.State.RewardTable.Get("red_up"));
            yield return ClearStageOneAndWaitForChoice();
            var screen = _run.RewardScreen;
            var cards = Cards(screen);

            Assert.That((screen.LevelOf(0), screen.LevelOf(1)), Is.EqualTo((1, 0)), "取った段が札に出ない");
            for (var i = 0; i < 3; i++)
            {
                Assert.That(cards[i].icon.enabled && cards[i].icon.sprite != null, Is.True, $"札{i + 1}に図柄の絵がない");
                Assert.That(cards[i].nowPips.Count(p => p.gameObject.activeSelf), Is.EqualTo(2));
                Assert.That(cards[i].afterPips.Count(p => p.gameObject.activeSelf), Is.EqualTo(2));
                Assert.That(cards[i].button.GetComponentsInChildren<TMPro.TMP_Text>(),
                    Is.EquivalentTo(new[] { cards[i].nowShare, cards[i].afterShare }), "札に % 以外の文字がある");
            }

            // spec 025 FR-002: 赤7は1段取って重み5/全体22 → 選ぶと 7/24。青7は 3/22 → 5/24。
            Assert.That((screen.NowPercentOf(0), screen.AfterPercentOf(0)), Is.EqualTo((23, 29)));
            Assert.That((screen.NowPercentOf(1), screen.AfterPercentOf(1)), Is.EqualTo((14, 21)));
            Assert.That((cards[0].nowShare.text, cards[0].afterShare.text), Is.EqualTo(("23%", "29%")));
            Assert.That(cards[1].afterShare.color, Is.Not.EqualTo(cards[1].nowShare.color), "増える側の色");

            Assert.That(cards[0].icon.sprite.name, Is.EqualTo("red7"));
            // 赤7: いま ●○、後 ●●（2つ目は増える段の色）。青7: いま ○○、後 ●○。
            Assert.That(cards[0].nowPips[0].color, Is.Not.EqualTo(cards[0].nowPips[1].color));
            Assert.That(cards[0].afterPips[1].color, Is.Not.EqualTo(cards[0].afterPips[0].color));
            Assert.That(cards[1].nowPips[0].color, Is.EqualTo(cards[1].nowPips[1].color));
            Assert.That(cards[1].afterPips[0].color, Is.EqualTo(cards[0].afterPips[1].color));
        }

        [UnityTest]
        [Description("spec 027 AC-002: バー・コインの札にも図柄の絵と、重みから計算した割合が出る。選ぶと重みが +2")]
        public IEnumerator Bar_And_Coin_Cards_Show_Art_And_Share()
        {
            // 赤・青・緑・黄の7を2段ずつ取る（全体の重み 20+16=36）。残る候補は白7・バー・コイン。
            var table = _run.State.RewardTable;
            foreach (var id in new[] { "red_up", "blue_up", "green_up", "yellow_up" })
            {
                _run.State.ApplyReward(table.Get(id));
                _run.State.ApplyReward(table.Get(id));
            }

            yield return StageTestUtil.ClearStage(_battle);
            yield return StageTestUtil.WaitForVictory(_battle);
            var screen = _run.RewardScreen;
            for (var i = 0; i < 30 && !screen.IsOpen; i++) yield return null;
            Assert.That(screen.IsOpen, Is.True, "ステージ1のクリア後に3択が出ない");
            Assert.That(screen.Choices.Select(c => c.Id).ToArray(), Is.EqualTo(new[] { "white_up", "bar_up", "coin_up" }));

            var cards = Cards(screen);
            Assert.That((cards[1].icon.sprite.name, cards[2].icon.sprite.name), Is.EqualTo(("bar", "coin")));
            // バー 3/36 → 5/38、コイン 2/36 → 4/38。
            Assert.That((screen.NowPercentOf(1), screen.AfterPercentOf(1)), Is.EqualTo((8, 13)));
            Assert.That((screen.NowPercentOf(2), screen.AfterPercentOf(2)), Is.EqualTo((6, 11)));
            Assert.That((cards[2].nowShare.text, cards[2].afterShare.text), Is.EqualTo(("6%", "11%")));

            screen.Choose(2);
            yield return null;
            Assert.That((_run.State.StageIndex, Object.FindAnyObjectByType<UnitySlotTower.Slot.SlotCabinet>().DrawWeight(SlotSymbol.Coin)),
                Is.EqualTo((2, 4)), "選んだコイン+1段が抽選の重み（2→4）に入っていない");
        }

        [UnityTest]
        [Description("AC-301: ステージ1〜7のクリアごとに3択が出て、ステージ8のクリアでは出ずにリザルトへ進む")]
        public IEnumerator Choice_Appears_After_Stages_One_To_Seven_But_Not_Eight()
        {
            var screen = _run.RewardScreen;
            for (var stage = 1; stage <= 7; stage++)
            {
                yield return StageTestUtil.ClearStage(_battle);
                yield return StageTestUtil.WaitForVictory(_battle);
                for (var i = 0; i < 30 && !screen.IsOpen; i++) yield return null;
                Assert.That((screen.IsOpen, _run.State.StageIndex), Is.EqualTo((true, stage)), $"ステージ{stage}のクリア後に3択が出ない");
                Assert.That(screen.Choices.Count, Is.GreaterThan(0));
                screen.Choose(0);
                yield return null;
                Assert.That(_run.State.StageIndex, Is.EqualTo(stage + 1));
            }

            yield return StageTestUtil.FinishStage(_battle);
            for (var i = 0; i < 10; i++) yield return null;
            Assert.That((_battle.IsFinished, _battle.Run.IsRunCleared, screen.IsOpen), Is.EqualTo((true, true, false)),
                "ステージ8のクリアで3択が出たか、リザルトへ進まない");
            // 先頭固定の乱数で赤7・赤7・青7・青7・緑7・緑7・黄7 の順に取る（最大段で候補から外れる）。
            Assert.That(_run.State.Rewards.WeightBonus(SlotSymbol.Red7), Is.EqualTo(4));
            Assert.That(_run.State.Rewards.WeightBonus(SlotSymbol.Yellow7), Is.EqualTo(2));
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
            Assert.That((Object.FindAnyObjectByType<UnitySlotTower.Slot.SlotCabinet>().DrawWeight(SlotSymbol.Blue7), _battle.Run.Field.Effects.SymbolRate(SlotSymbol.Blue7)), Is.EqualTo((5, 1d)),
                "選んだ青7+1段が抽選の重み（3→5）に入っていないか、効果の強さが変わった");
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
            Assert.That(_run.State.Rewards.WeightBonus(SlotSymbol.Green7), Is.EqualTo(2));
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
