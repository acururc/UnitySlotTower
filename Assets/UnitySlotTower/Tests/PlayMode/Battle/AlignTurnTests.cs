using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnitySlotTower.Battle;
using UnitySlotTower.Core.Simulation;
using UnitySlotTower.Core.Slot;
using UnitySlotTower.Slot;

namespace UnitySlotTower.Tests.PlayMode.Battle
{
    [Description("spec 017: 揃うと戦闘を止めて演出を見るターン（リールの段→盤面の段）。賭け数で台の光が段階的に変わる")]
    public sealed class AlignTurnTests
    {
        private Keyboard _keyboard;
        private readonly List<InputDevice> _disabled = new List<InputDevice>();
        private bool _runInBackground;
        private InputSettings.EditorInputBehaviorInPlayMode _editorBehavior;
        private InputSettings.BackgroundBehavior _backgroundBehavior;
        private BattleController _battle;
        private SlotCabinet _cabinet;
        private SlotReelView[] _reels;

        // 中央のレーンに近接が途切れず出る（ターンの間に出現が止まるのを見る）。
        private const string Waves =
            "stage,wave,time,enemy_id,spawn,path_id,is_boss,count,interval\n" +
            "1,1,0,melee,S2,first_g2,0,30,0.5\n" +
            "2,1,0,melee,S1,battle_a_g1,0,1,0\n3,1,0,melee,S1,battle_b_g1,0,1,0\n4,1,0,melee,S1,elite_a_g1,0,1,0\n" +
            "5,1,0,melee,S1,battle_c_g1,0,1,0\n6,1,0,melee,S1,battle_d_g1,0,1,0\n7,1,0,melee,S1,battle_e_g1,0,1,0\n" +
            "8,1,0,melee,S1,boss_a_g1,0,1,0\n";

        private static void UseWaves(Scene scene, LoadSceneMode mode)
        {
            var battle = Object.FindAnyObjectByType<BattleController>();
            if (battle != null)
            {
                typeof(BattleController)
                    .GetField("wavesTable", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                    .SetValue(battle, new TextAsset(Waves));
            }
        }

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _runInBackground = Application.runInBackground;
            Application.runInBackground = true;
            _editorBehavior = InputSystem.settings.editorInputBehaviorInPlayMode;
            _backgroundBehavior = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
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

            SlotCabinet.RandomOverride = new SeededRandom(1);
            SceneManager.sceneLoaded -= UseWaves;
            SceneManager.sceneLoaded += UseWaves;
            yield return SceneManager.LoadSceneAsync("Game");
            _battle = Object.FindAnyObjectByType<BattleController>();
            _cabinet = Object.FindAnyObjectByType<SlotCabinet>();
            for (var i = 0; i < 300 && _battle.Field == null; i++)
            {
                yield return null;
            }

            Assert.That(_battle.Field, Is.Not.Null, "Game シーンの戦闘が始まらない");
            yield return StageTestUtil.WaitForIntro(_battle);
            yield return null;
            _reels = _cabinet.GetComponentsInChildren<SlotReelView>();
            _cabinet.Wallet.Add(20);
        }

        [TearDown]
        public void TearDown()
        {
            SceneManager.sceneLoaded -= UseWaves;
            SlotCabinet.RandomOverride = null;
            InputSystem.RemoveDevice(_keyboard);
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
        [Description("AC-001〜003: 3ライン揃いで戦闘が止まり、リールの段が中段→上段→下段、その後に盤面の段が同じ順。ターン中はレバー・BET が効かず、終わると戦闘が進む")]
        public IEnumerator Three_Lines_Stop_The_Battle_Sweep_The_Reels_Then_The_Board()
        {
            var sweep = Object.FindAnyObjectByType<ReelSweepEffect>();
            Assert.That(sweep, Is.Not.Null, "Game シーンにリールの上の演出がない（Build Reel Sweep Effect (017)）");
            _cabinet.SetBet(3);
            var log = new List<string>();
            void OnSwept(SlotLineHit hit, int index) => log.Add($"reel{hit.Row}");
            void OnAligned(SlotSymbol symbol) => log.Add($"board{_cabinet.LastAlignedRow}");
            _cabinet.LineSwept += OnSwept;
            _cabinet.Aligned += OnAligned;
            try
            {
                _cabinet.ForcedHits = new[]
                {
                    new SlotLineHit(0, SlotSymbol.Red7), new SlotLineHit(-1, SlotSymbol.Green7), new SlotLineHit(1, SlotSymbol.Coin),
                };
                yield return Spin();
                yield return WaitUntil(() => _battle.IsAlignTurn, 5f, "揃っても揃いのターンにならない");

                // ターン中: 戦闘のステップと出現が進まず、レバー・BET が効かない。
                var tick = _battle.Field.Tick;
                var enemies = _battle.Field.Enemies.Count;
                var spins = _cabinet.SpinCount;
                var bet = _cabinet.SelectedBet;
                yield return new WaitForSeconds(0.3f);
                yield return Tap(Key.Space);
                _cabinet.CycleBet();
                Assert.That((_battle.Field.Tick, _battle.Field.Enemies.Count, _cabinet.SpinCount, _cabinet.SelectedBet),
                    Is.EqualTo((tick, enemies, spins, bet)), "ターン中に戦闘が進む・敵が出る・レバーか BET が効く");

                yield return WaitUntil(() => !_battle.IsAlignTurn, 15f, "揃いのターンが終わらない");
                Assert.That(log, Is.EqualTo(new[] { "reel0", "reel-1", "reel1", "board0", "board-1", "board1" }),
                    "リールの段→盤面の段の順になっていない");
                Assert.That((_battle.Field.Tick, _battle.Field.HasPendingSlotEffects), Is.EqualTo((tick, false)),
                    "ターンが終わる前に戦闘が進んだ・効果が入りきっていない");
                Assert.That((sweep.PlayCount, sweep.LastPower), Is.EqualTo((3, 3)));
                Assert.That(sweep.OrbArrivedCount, Is.EqualTo(3), "3本ぶんの玉が戦闘モニターへ飛ばない");

                yield return new WaitForSeconds(0.2f);
                Assert.That(_battle.Field.Tick, Is.GreaterThan(tick), "ターンが終わっても戦闘が進まない");
                yield return Tap(Key.Space);
                Assert.That(_cabinet.SpinCount, Is.EqualTo(spins + 1), "ターンが終わってもレバーが効かない");

                // リールの上の演出は粒が消えて図柄の大きさが戻る。
                yield return WaitUntil(() => !sweep.IsPlaying, 5f, "リールの上の演出が終わらない");
                for (var reel = 0; reel < SlotMachine.ReelCount; reel++)
                {
                    Assert.That(_cabinet.ReelCell(reel, 0).localScale, Is.EqualTo(Vector3.one), "図柄の大きさが戻らない");
                }
            }
            finally
            {
                _cabinet.LineSwept -= OnSwept;
                _cabinet.Aligned -= OnAligned;
            }
        }

        [UnityTest]
        [Description("AC-001: ハズレでは戦闘を止めない")]
        public IEnumerator A_Miss_Does_Not_Stop_The_Battle()
        {
            _cabinet.ForcedHits = System.Array.Empty<SlotLineHit>();
            yield return Spin();
            var until = Time.realtimeSinceStartup + 4f;
            while (_cabinet.IsSpinning && Time.realtimeSinceStartup < until)
            {
                Assert.That(_battle.IsAlignTurn, Is.False);
                yield return null;
            }

            var tick = _battle.Field.Tick;
            yield return new WaitForSeconds(0.2f);
            Assert.That((_battle.IsAlignTurn, _battle.Field.Tick > tick), Is.EqualTo((false, true)));
        }

        [UnityTest]
        [Description("AC-006: ターン中に一時停止するとターンも止まり、解除で続いて終わる")]
        public IEnumerator Pausing_Holds_The_Turn()
        {
            _cabinet.ForcedHits = new[] { new SlotLineHit(0, SlotSymbol.Red7) };
            yield return Spin();
            yield return WaitUntil(() => _battle.IsAlignTurn, 5f, "揃っても揃いのターンにならない");
            _battle.SetPaused(true);
            var pending = _battle.Field.PendingRedStrikes;
            var aligned = _cabinet.IsSpinning;
            yield return new WaitForSecondsRealtime(3f);
            Assert.That((_battle.IsAlignTurn, _cabinet.IsSpinning, _battle.Field.PendingRedStrikes), Is.EqualTo((true, aligned, pending)),
                "一時停止中にターンが進んだ");
            _battle.SetPaused(false);
            yield return WaitUntil(() => !_battle.IsAlignTurn, 10f, "一時停止を解いてもターンが終わらない");
            Assert.That(_battle.Field.PendingRedStrikes, Is.Zero);
        }

        [UnityTest]
        [Description("AC-005: 賭け数1→2→3で台の光の段階・明るさ・追いかけが上がる（回す前から）")]
        public IEnumerator Cabinet_Lights_Step_Up_With_The_Bet()
        {
            var lights = Object.FindAnyObjectByType<SlotCabinetLights>();
            Assert.That(lights, Is.Not.Null);
            var tiers = new float[3];
            var levels = new float[3];
            var chases = new float[3];
            for (var bet = 1; bet <= 3; bet++)
            {
                _cabinet.SetBet(bet);
                yield return new WaitForSecondsRealtime(0.6f);
                tiers[bet - 1] = lights.BetTier;
                levels[bet - 1] = lights.IdleLevelNow;
                chases[bet - 1] = lights.ChaseNow;
            }

            Assert.That(tiers, Is.EqualTo(new[] { 0f, 1f, 2f }).Within(1e-4f));
            Assert.That((levels[0] < levels[1] && levels[1] < levels[2], chases[0] == 0f && chases[1] < chases[2]), Is.EqualTo((true, true)),
                $"明るさ {string.Join(",", levels)}・追いかけ {string.Join(",", chases)} が段階的に上がらない");
        }

        [UnityTest]
        [Description("spec 018 AC-004 / AC-001: 二重はリールの段で溜めて最後に ×1.2 を一度だけ出し、盤面の段はその後、ターンの後に消える。3枚賭けでも一重なら出ず、効果の倍率は 1")]
        public IEnumerator Multi_Hit_Shows_Its_Rate_And_Single_Hit_Does_Not()
        {
            var label = Object.FindAnyObjectByType<MultiHitLabel>();
            Assert.That(label, Is.Not.Null, "Game シーンに倍率の数字がない（Multi Hit Label (018)）");
            _cabinet.SetBet(3);

            _cabinet.ForcedHits = new[] { new SlotLineHit(0, SlotSymbol.Red7), new SlotLineHit(-1, SlotSymbol.Coin) };
            yield return Spin();
            yield return WaitUntil(() => _battle.IsAlignTurn, 5f, "揃っても揃いのターンにならない");
            // 溜め: リールの段では縁が熱くなるだけで、数字はまだ出ない。
            var bangs = label.BangCount;
            yield return WaitUntil(() => label.FrameLevel >= 1, 5f, "揃ってもリール窓の縁が熱くならない");
            var hiddenWhileBuilding = label.ShownText.Length == 0;
            // ドン: 最後の1本の後に一度だけ出す。盤面の段はその後。
            yield return WaitUntil(() => label.BangCount > bangs, 5f, "二重なのに倍率の数字が出ない");
            var during = label.ShownText;
            var boardWaited = _cabinet.LastAlignedIndex < 1;
            yield return WaitUntil(() => _cabinet.LastAlignedIndex >= 1, 5f, "揃いの通知が来ない");
            var slammed = hiddenWhileBuilding && boardWaited && label.BangCount == bangs + 1;
            var doubleRate = _cabinet.LastAlignedRate;
            yield return WaitUntil(() => !_battle.IsAlignTurn, 10f, "揃いのターンが終わらない");
            yield return new WaitForSecondsRealtime(0.5f);
            var after = label.ShownText;

            _cabinet.ForcedHits = new[] { new SlotLineHit(0, SlotSymbol.Red7) };
            yield return Spin();
            yield return WaitUntil(() => _battle.IsAlignTurn, 5f, "揃っても揃いのターンにならない");
            yield return WaitUntil(() => _cabinet.LastAlignedIndex == 1 && _cabinet.LastAlignedRow == 0, 5f, "揃いの通知が来ない");
            var single = (label.ShownText, _cabinet.LastAlignedRate);
            yield return WaitUntil(() => !_battle.IsAlignTurn, 10f, "揃いのターンが終わらない");

            Assert.That((during, doubleRate, slammed, after, single), Is.EqualTo(("×1.2", 1.2, true, string.Empty, (string.Empty, 1.0))));
        }

        private IEnumerator Spin()
        {
            yield return Tap(Key.Space);
            for (var i = 0; i < 180 && !_reels[0].IsSpinning; i++)
            {
                yield return null;
            }

            Assert.That(_reels[0].IsSpinning, Is.True, "Space でリールが回らない");
        }

        private static IEnumerator WaitUntil(System.Func<bool> condition, float seconds, string message)
        {
            var until = Time.realtimeSinceStartup + seconds;
            while (!condition() && Time.realtimeSinceStartup < until)
            {
                yield return null;
            }

            Assert.That(condition(), Is.True, message);
        }

        private IEnumerator Tap(Key key)
        {
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(key));
            yield return null;
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            yield return null;
        }
    }
}
