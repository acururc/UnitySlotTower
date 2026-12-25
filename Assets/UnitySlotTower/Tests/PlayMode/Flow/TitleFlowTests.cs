using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnitySlotTower.Flow;
using UnitySlotTower.Slot;
using UnitySlotTower.Battle;

namespace UnitySlotTower.Tests.PlayMode.Flow
{
    [Description("AC-004 の一部: タイトルの ▶ ですぐ Game のステージ1が始まる（FR-005, T401, spec 002 E-18）")]
    public sealed class TitleFlowTests
    {
        private Keyboard _keyboard;
        private Mouse _mouse;
        private readonly List<InputDevice> _disabled = new List<InputDevice>();
        private bool _runInBackground;
        private InputSettings.EditorInputBehaviorInPlayMode _editorBehavior;
        private InputSettings.BackgroundBehavior _backgroundBehavior;
        private TitleScreen _title;
        [UnitySetUp]
        public IEnumerator SetUp()
        {
            // Editor が非フォーカスでもフレームと入力が進むようにする（後で戻す）。
            _runInBackground = Application.runInBackground;
            Application.runInBackground = true;
            _editorBehavior = InputSystem.settings.editorInputBehaviorInPlayMode;
            _backgroundBehavior = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            // 実機の入力（ゲームパッドを含む）は UI のナビゲーションや決定に混ざるので、全部止める。
            foreach (var device in InputSystem.devices)
            {
                if (device.enabled)
                {
                    _disabled.Add(device);
                }
            }

            foreach (var device in _disabled)
            {
                InputSystem.DisableDevice(device);
            }

            _keyboard = InputSystem.AddDevice<Keyboard>("Test Keyboard");
            _mouse = InputSystem.AddDevice<Mouse>("Test Mouse");

            yield return SceneManager.LoadSceneAsync(GameSession.TitleScene);
            _title = Object.FindAnyObjectByType<TitleScreen>();
            Assert.That(_title, Is.Not.Null, "Title シーンにタイトル画面がない");
            yield return null;
        }

        [TearDown]
        public void TearDown()
        {
            InputSystem.RemoveDevice(_keyboard);
            InputSystem.RemoveDevice(_mouse);
            foreach (var device in _disabled)
            {
                InputSystem.EnableDevice(device);
            }

            _disabled.Clear();
            InputSystem.settings.editorInputBehaviorInPlayMode = _editorBehavior;
            InputSystem.settings.backgroundBehavior = _backgroundBehavior;
            Application.runInBackground = _runInBackground;
        }

        [UnityTest]
        public IEnumerator Keyboard_Enter_Starts_The_Game_At_Stage_One()
        {
            Assert.That(IsSelected("Start Button"), Is.True, "タイトルの初期選択が ▶ ではない");
            Assert.That(GameObject.Find("Difficulty Panel"), Is.Null, "難易度選択の画面が残っている（spec 002 E-18）");

            yield return Press(Key.Enter, () => SceneManager.GetActiveScene().name == GameSession.GameScene);
            yield return WaitForStageOne();
        }

        [UnityTest]
        [Description("spec 029 AC-002: タイトルのリールは回り続けるが、抽選・コインを持つ筐体はなく、Game の抽選の乱数にも触らない")]
        public IEnumerator Title_Reels_Keep_Turning_Without_A_Slot_Machine()
        {
            var reels = Object.FindObjectsByType<SlotReelView>(FindObjectsSortMode.None);
            Assert.That((reels.Length, Object.FindAnyObjectByType<SlotCabinet>() == null), Is.EqualTo((3, true)),
                "リールが3本でない／抽選をする筐体がタイトルにある");
            var before = System.Array.ConvertAll(reels, r => r.PressPosition);
            var limit = Time.realtimeSinceStartup + 6f;
            while (System.Linq.Enumerable.Any(System.Linq.Enumerable.Range(0, 3), i => reels[i].PressPosition == before[i]) &&
                   Time.realtimeSinceStartup < limit) yield return null;
            for (var i = 0; i < reels.Length; i++)
                Assert.That((reels[i].IsSpinning, reels[i].PressPosition != before[i]), Is.EqualTo((true, true)), $"リール {i} が回っていない");
            Assert.That(Object.FindAnyObjectByType<SlotCabinetLights>().HasMood, Is.True, "筐体の光が待ち受けの見た目にならない");
        }

        [UnityTest]
        [Description("spec 029 AC-002: ロゴ右下の隠しボタンが残っていて、押すと文字あり版に切り替わる")]
        public IEnumerator Hidden_Button_On_The_Logo_Still_Switches_Text_Mode()
        {
            var before = GameSession.TextMode;
            yield return Click(_title.TextModeButton.name);
            var after = GameSession.TextMode;
            GameSession.SetTextMode(before);
            Assert.That(after, Is.EqualTo(!before), "隠しボタンで切り替わらない");
        }

        [UnityTest]
        public IEnumerator Mouse_Click_On_Start_Starts_The_Game_At_Stage_One()
        {
            yield return Click("Start Button");
            yield return WaitForStageOne();
        }

        [UnityTest]
        [Description("spec 036 AC-003: キーボードだけで開いて閉じられ、閉じると「i」に戻る")]
        public IEnumerator Credits_Open_And_Close_With_The_Keyboard()
        {
            var credits = Object.FindAnyObjectByType<CreditsScreen>();
            Assert.That((IsSelected("Start Button"), credits.IsOpen), Is.EqualTo((true, false)), "最初の選択が ▶ ではない／最初から開いている");
            yield return Press(Key.DownArrow, () => IsSelected("Credits Button"));
            yield return Press(Key.Enter, () => credits.IsOpen);
            Assert.That((credits.IsOpen, IsSelected("Close Button")), Is.EqualTo((true, true)), "Enter で開かない／× が選ばれない");

            // 開いている間は、矢印でも後ろのボタンへ移れない。
            yield return Press(Key.UpArrow, () => !IsSelected("Close Button"));
            Assert.That(IsSelected("Close Button"), Is.True, "後ろのボタンへ移った");

            yield return Press(Key.Escape, () => !credits.IsOpen);
            Assert.That((credits.IsOpen, IsSelected("Credits Button")), Is.EqualTo((false, true)), "Esc で閉じない／「i」に戻らない");

            yield return Press(Key.Enter, () => credits.IsOpen);
            yield return Press(Key.Enter, () => !credits.IsOpen);
            Assert.That((credits.IsOpen, IsSelected("Credits Button")), Is.EqualTo((false, true)), "× の Enter で閉じない");
        }

        [UnityTest]
        [Description("spec 036 AC-003: マウスで開閉でき、開いている間は後ろの ▶ と隠しボタンが反応しない")]
        public IEnumerator Credits_Block_The_Title_Behind_Them()
        {
            var credits = Object.FindAnyObjectByType<CreditsScreen>();
            var textMode = GameSession.TextMode;
            yield return Click("Credits Button");
            Assert.That(credits.IsOpen, Is.True, "クリックで開かない");

            yield return Click("Start Button");
            yield return Click(_title.TextModeButton.name);
            yield return new WaitForSecondsRealtime(0.3f);
            var changed = GameSession.TextMode != textMode;
            GameSession.SetTextMode(textMode);
            Assert.That((SceneManager.GetActiveScene().name, changed, credits.IsOpen, IsSelected("Close Button")),
                Is.EqualTo((GameSession.TitleScene, false, true, true)), "後ろのボタンが反応した／選択が × から外れた");

            yield return Click("Close Button");
            Assert.That((credits.IsOpen, IsSelected("Credits Button")), Is.EqualTo((false, true)), "× で閉じない／「i」に戻らない");
        }

        [UnityTest]
        [Description("spec 036 AC-002: CC BY 3.0 の表示に必要な作者・サイト・ライセンス・変更の記載があり、枠からはみ出さない")]
        public IEnumerator Credits_Name_Every_Icon_Author_And_The_License()
        {
            var credits = Object.FindAnyObjectByType<CreditsScreen>();
            yield return Click("Credits Button");
            var labels = credits.Panel.GetComponentsInChildren<TMPro.TMP_Text>();
            var all = string.Join("\n", System.Linq.Enumerable.Select(labels, l => l.text));
            foreach (var needed in new[] { "Lorc", "Delapouite", "Skoll", "Sbed", "Guard13007", "game-icons.net", "CC BY 3.0", "creativecommons.org/licenses/by/3.0", "Modified" })
                Assert.That(all, Does.Contain(needed));
            foreach (var label in labels)
                Assert.That(label.preferredWidth, Is.LessThanOrEqualTo(label.rectTransform.rect.width), $"'{label.text}' が枠からはみ出す");
        }

        // Game シーンに移り、ステージ1が始まる（難易度の選択を通らない: spec 002 FR-101）。
        private static IEnumerator WaitForStageOne()
        {
            yield return WaitForGame();
            BattleController battle = null;
            for (var i = 0; i < 120 && (battle == null || battle.Run == null); i++)
            {
                battle = Object.FindAnyObjectByType<BattleController>();
                yield return null;
            }

            Assert.That(battle != null && battle.Run != null, Is.True, "ステージ1が始まらない");
            Assert.That(battle.StageNumber, Is.EqualTo(1));
        }

        private static IEnumerator WaitForGame()
        {
            for (var i = 0; i < 300 && SceneManager.GetActiveScene().name != GameSession.GameScene; i++)
            {
                yield return null;
            }

            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(GameSession.GameScene), "Game シーンに移らない");
            yield return null;
        }

        private static bool IsSelected(string buttonName)
        {
            var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            return selected != null && selected.name == buttonName;
        }

        // 1フレームだけ押すと、Editor のフレーム時間しだいで取りこぼしや（遅いフレームでの）ナビゲーションのリピートが起きる。
        // 効果が出るまで押し続け、出たらすぐ離す。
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

        private IEnumerator Click(string buttonName)
        {
            var button = GameObject.Find(buttonName);
            Assert.That(button, Is.Not.Null, $"{buttonName} が表示されていない");
            var rect = (RectTransform)button.transform;
            Vector2 position = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center));
            InputSystem.QueueStateEvent(_mouse, new MouseState { position = position });
            yield return null;
            InputSystem.QueueStateEvent(_mouse, new MouseState { position = position }.WithButton(MouseButton.Left));
            yield return null;
            InputSystem.QueueStateEvent(_mouse, new MouseState { position = position });
            yield return null;
        }
    }
}
