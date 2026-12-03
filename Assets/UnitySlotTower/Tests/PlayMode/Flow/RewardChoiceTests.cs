using System.Collections;
using System.Collections.Generic;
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
    [Description("spec 019 FR-301・FR-303・FR-304 (AC-301, AC-304): ステージクリアの後に報酬の3択が出て、選ぶと効いて次のステージへ進む")]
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

        [UnityTest]
        [Description("AC-301・AC-304: クリックで選ぶと閉じて、報酬が効いた状態でステージ2が始まる")]
        public IEnumerator Clicking_A_Card_Applies_It_And_Starts_The_Next_Stage()
        {
            yield return ClearStageOneAndWaitForChoice();
            var screen = _run.RewardScreen;
            var cards = (RewardChoiceScreen.Card[])typeof(RewardChoiceScreen)
                .GetField("cards", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .GetValue(screen);

            cards[1].button.onClick.Invoke();
            yield return null;

            Assert.That(screen.IsOpen, Is.False);
            Assert.That(_run.State.StageIndex, Is.EqualTo(2));
            Assert.That(_battle.Run.Field.Effects.SymbolRate(SlotSymbol.Blue7), Is.EqualTo(1.25).Within(1e-9),
                "選んだ青7+1段がステージ2の効果に入っていない");
        }

        [UnityTest]
        [Description("AC-304: 左右で選び Enter で決められる")]
        public IEnumerator Keyboard_Selects_And_Confirms_A_Card()
        {
            yield return ClearStageOneAndWaitForChoice();
            var screen = _run.RewardScreen;
            yield return null; // 開いたフレームの Enter は受け付けない。

            yield return Press(Key.RightArrow, () => screen.Selected == 1);
            yield return Press(Key.RightArrow, () => screen.Selected == 2);
            yield return Press(Key.Enter, () => !screen.IsOpen);

            Assert.That(_run.State.StageIndex, Is.EqualTo(2));
            Assert.That(_run.State.Rewards.SymbolRate(SlotSymbol.Green7), Is.EqualTo(1.25).Within(1e-9));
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
