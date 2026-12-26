using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnitySlotTower.Battle;
using UnitySlotTower.Core.Battle;
using UnitySlotTower.Core.Slot;
using UnitySlotTower.Slot;
using UnitySlotTower.Flow;

namespace UnitySlotTower.Tests.PlayMode.Flow
{
    [Description("spec 026 (AC-001〜AC-003): 一時停止中は暗幕と板が出て、再開・ヘルプ・タイトルへ・キーボードで操作でき、帯の一時停止ボタンも押せる")]
    public sealed class PauseScreenTests
    {
        private bool _runInBackground;
        private InputSettings.EditorInputBehaviorInPlayMode _editorBehavior;
        private InputSettings.BackgroundBehavior _backgroundBehavior;
        private readonly List<InputDevice> _disabled = new List<InputDevice>();
        private Keyboard _keyboard;
        private BattleController _battle;
        private PauseScreen _screen;
        private HelpScreen _help;
        private QuitToTitle _quit;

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
            yield return SceneManager.LoadSceneAsync("Game");
            _battle = Object.FindAnyObjectByType<BattleController>();
            _screen = Object.FindAnyObjectByType<PauseScreen>();
            _help = Object.FindAnyObjectByType<HelpScreen>();
            _quit = Object.FindAnyObjectByType<QuitToTitle>();
            for (var i = 0; i < 300 && (_battle == null || _battle.Run == null); i++)
            {
                yield return null;
            }

            Assert.That(_battle != null && _battle.Run != null && _screen != null && _help != null && _quit != null, Is.True,
                "Game シーンに一時停止中の画面・ヘルプ・確認がないか、ステージ1が始まらない");
            yield return StageTestUtil.WaitForIntro(_battle);
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            Application.runInBackground = _runInBackground;
            InputSystem.settings.editorInputBehaviorInPlayMode = _editorBehavior;
            InputSystem.settings.backgroundBehavior = _backgroundBehavior;
            InputSystem.RemoveDevice(_keyboard);
            foreach (var device in _disabled)
            {
                InputSystem.EnableDevice(device);
            }
        }

        [UnityTest]
        public IEnumerator Board_Shows_While_Paused_And_Resume_Button_Resumes()
        {
            Assert.That(_screen.IsShown, Is.False, "一時停止前に板が出ている");
            yield return Pause();
            Assert.That(_screen.IsShown, Is.True, "一時停止しても板が出ない");
            Assert.That(Time.timeScale, Is.Zero);

            _screen.ResumeButton.onClick.Invoke();
            yield return null;
            yield return null;
            Assert.That(_battle.IsPaused || _screen.IsShown, Is.False, "再開ボタンで再開しない");
            Assert.That(Time.timeScale, Is.GreaterThan(0f));

            yield return Pause();
            yield return Press(Key.Escape, () => !_battle.IsPaused);
            yield return null;
            Assert.That(_battle.IsPaused || _screen.IsShown, Is.False, "Esc で再開しない");
        }

        [UnityTest]
        public IEnumerator Band_Pause_Button_Stays_Clickable_Over_The_Shade()
        {
            yield return Pause();
            Canvas.ForceUpdateCanvases();
            var status = Object.FindAnyObjectByType<OperationBarStatus>().transform;
            var pause = (RectTransform)status.Find("Pause Button");
            var canvas = pause.GetComponentInParent<Canvas>().rootCanvas;
            var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            var pointer = new PointerEventData(EventSystem.current)
            {
                position = RectTransformUtility.WorldToScreenPoint(camera, pause.TransformPoint(pause.rect.center))
            };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, hits);
            Assert.That(hits, Is.Not.Empty);
            Assert.That(hits[0].gameObject.transform.IsChildOf(pause), Is.True,
                $"一時停止中に帯の一時停止ボタンを押せない（{hits[0].gameObject.name}）");

            // 盤面はクリックを止める。
            var field = (RectTransform)_screen.transform;
            pointer.position = RectTransformUtility.WorldToScreenPoint(camera, field.TransformPoint(new Vector3(0f, field.rect.yMin + field.rect.height * 0.15f)));
            hits.Clear();
            EventSystem.current.RaycastAll(pointer, hits);
            Assert.That(hits, Is.Not.Empty);
            Assert.That(hits[0].gameObject.transform.IsChildOf(_screen.transform), Is.True, $"板の外の盤面を押せる（{hits[0].gameObject.name}）");
        }

        [UnityTest]
        public IEnumerator Help_And_Quit_Hide_The_Board_And_Return_To_It()
        {
            yield return Pause();
            _help.OpenButton.onClick.Invoke();
            yield return null;
            yield return null;
            Assert.That(_help.IsOpen, Is.True);
            Assert.That(_screen.IsShown, Is.False, "ヘルプの間も板が出ている");
            _help.Close();
            yield return null;
            yield return null;
            Assert.That(_screen.IsShown && _battle.IsPaused, Is.True, "ヘルプを閉じても板に戻らない");

            _quit.HomeButton.onClick.Invoke();
            yield return null;
            yield return null;
            Assert.That(_quit.IsConfirmOpen, Is.True);
            Assert.That(_screen.IsShown, Is.False, "確認の間も板が出ている");
            _quit.CancelButton.onClick.Invoke();
            yield return null;
            yield return null;
            Assert.That(_screen.IsShown && _battle.IsPaused, Is.True, "いいえで板に戻らない");
        }

        [UnityTest]
        public IEnumerator Keyboard_Moves_Between_Buttons_And_Presses_Them()
        {
            yield return Pause();
            Assert.That(_screen.Selected, Is.Zero, "開いたときに再開を選んでいない");
            yield return Press(Key.DownArrow, () => _screen.Selected == 1);
            Assert.That(_screen.Selected, Is.EqualTo(1));
            yield return Press(Key.RightArrow, () => _screen.Selected == 2);
            Assert.That(_screen.Selected, Is.EqualTo(2));
            yield return Press(Key.RightArrow, () => _screen.Selected == 3);
            Assert.That(_screen.Selected, Is.EqualTo(3));
            yield return Press(Key.LeftArrow, () => _screen.Selected == 2);
            yield return Press(Key.LeftArrow, () => _screen.Selected == 1);
            Assert.That(_screen.Selected, Is.EqualTo(1));
            yield return Press(Key.Enter, () => _help.IsOpen);
            Assert.That(_help.IsOpen, Is.True, "Enter でヘルプが開かない");
            _help.Close();
            yield return null;
            yield return null;

            Assert.That(_screen.Selected, Is.Zero, "板に戻ったときに再開を選んでいない");
            yield return Press(Key.DownArrow, () => _screen.Selected == 1);
            yield return Press(Key.RightArrow, () => _screen.Selected == 2);
            yield return Press(Key.RightArrow, () => _screen.Selected == 3);
            yield return Press(Key.Enter, () => _quit.IsConfirmOpen);
            Assert.That(_quit.IsConfirmOpen, Is.True, "Enter でタイトルへの確認が出ない");
            _quit.CancelButton.onClick.Invoke();
            yield return null;
            yield return null;

            yield return Press(Key.Enter, () => !_battle.IsPaused);
            Assert.That(_battle.IsPaused, Is.False, "Enter で再開しない");
        }

        [UnityTest]
        [Description("2026-12-26 ユーザー: 一時停止画面の やり直し で、いまのステージが開始時の所持金・コイン・強化で始まる。スロットが回っていても止まり、効果は出ない")]
        public IEnumerator Retry_Restarts_The_Stage_Even_While_The_Reels_Spin()
        {
            var run = Object.FindAnyObjectByType<RunController>();
            var cabinet = Object.FindAnyObjectByType<SlotCabinet>();
            var state = run.State;
            var start = (state.Life, state.Money.Coins, state.Coins.Coins, state.Upgrades.Level("sword"));
            state.Money.Add(1000);
            Assert.That(state.Upgrades.TryUpgrade("sword"), Is.EqualTo(UpgradeResult.Upgraded));
            state.Coins.TrySpend(1);
            cabinet.InputLocked = false;
            cabinet.ForcedHits = new[] { new SlotLineHit(0, SlotSymbol.Red7) };
            cabinet.LeverRect.GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
            yield return null;
            Assert.That(cabinet.IsSpinning, Is.True, "回り始めない");
            var aligned = 0;
            cabinet.Aligned += _ => aligned++;

            yield return Pause();
            var old = _battle.Run;
            _screen.RetryButton.onClick.Invoke();
            yield return null;
            yield return null;
            Assert.That((_battle.Run != old, _battle.StageNumber, _battle.IsPaused, _screen.IsShown, cabinet.IsSpinning),
                Is.EqualTo((true, 1, false, false, false)));
            Assert.That((state.Life, state.Money.Coins, state.Coins.Coins, state.Upgrades.Level("sword")), Is.EqualTo(start));
            Assert.That((_battle.Field.Units.Count, _battle.Field.Enemies.Count), Is.EqualTo((0, 0)));
            Assert.That(Time.timeScale, Is.GreaterThan(0f));

            yield return new WaitForSeconds(3f);
            Assert.That(aligned, Is.Zero, "やめた回転の揃いが後から出た");
        }

        private IEnumerator Pause()
        {
            _battle.SetPaused(true);
            yield return null;
            yield return null;
        }

        // 1フレームだけ押すと取りこぼすことがあるので、効果が出るまで押し続けて離す（RewardChoiceTests と同じ）。
        private IEnumerator Press(Key key, System.Func<bool> done)
        {
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(key));
            for (var i = 0; i < 60; i++)
            {
                yield return null;
                if (done()) break;
            }

            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            yield return null;
            yield return null;
        }
    }
}
