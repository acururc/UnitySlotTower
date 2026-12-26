using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using UnitySlotTower.Battle;
using UnitySlotTower.Core.Battle;
using UnitySlotTower.Core.Simulation;
using UnitySlotTower.Core.Slot;
using UnitySlotTower.Slot;

namespace UnitySlotTower.Tests.PlayMode.Battle
{
    [Description("AC-011 の一部: キーでスロットを回して揃えた効果が戦闘に届き、操作バーに出る（FR-042: バーで攻撃力の倍率が上がる）")]
    public sealed class SlotCabinetEffectTests
    {
        private Keyboard _keyboard;
        private readonly List<InputDevice> _disabled = new List<InputDevice>();
        private bool _runInBackground;
        private InputSettings.EditorInputBehaviorInPlayMode _editorBehavior;
        private InputSettings.BackgroundBehavior _backgroundBehavior;
        private BattleController _battle;
        private SlotCabinet _cabinet;
        private SlotReelView[] _reels;

        // ステージ1は spec 015 の2回目より前の出だし（中央のレーンに近接8体、見せ場は PlayModeTestSetup で飛ばす）。
        // 正本のウェーブ1（3レーン・24体）は見せ場の三重当たりで全滅する前提で、飛ばすと演出の途中でゲームオーバーになる。
        private const string OpeningWaves =
            "stage,wave,time,enemy_id,spawn,path_id,is_boss,count,interval\n" +
            "1,1,0,melee,S2,first_g2,0,8,0.4\n1,2,0,melee,S2,first_g2,0,1,0\n1,3,0,melee,S2,first_g2,0,2,0.6\n" +
            "1,4,0,melee,S2,first_g2,0,3,1.5\n1,5,0,melee,S2,first_g2,0,4,2.5\n1,5,11,ranged,S2,first_g2,0,2,3\n" +
            "2,1,0,melee,S1,battle_a_g1,0,1,0\n3,1,0,air,S1,roof_a_a1,0,1,0\n4,1,0,melee,S1,elite_a_g1,0,1,0\n" +
            "5,1,0,melee,S1,battle_c_g1,0,1,0\n6,1,0,melee,S1,battle_d_g1,0,1,0\n7,1,0,melee,S1,battle_e_g1,0,1,0\n" +
            "8,1,0,melee,S1,boss_a_g1,0,1,0\n";

        private static void UseOpeningWaves(Scene scene, LoadSceneMode mode)
        {
            var battle = Object.FindAnyObjectByType<BattleController>();
            if (battle != null)
            {
                typeof(BattleController)
                    .GetField("wavesTable", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                    .SetValue(battle, new TextAsset(OpeningWaves));
            }
        }

        [SetUp]
        public void SetUp()
        {
            // Editor が非フォーカスでもフレームと入力が進むようにし、実機のデバイスは止める（後で戻す）。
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
        }

        [TearDown]
        public void TearDown()
        {
            SceneManager.sceneLoaded -= UseOpeningWaves;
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
        // 操作バーの攻撃力の印の横にバーの倍率を出す（T349、plan 16.8）。
        public IEnumerator Aligning_Bar_Raises_The_Attack_Rate_Of_The_Battle_And_Shows_It()
        {
            yield return LoadGame();
            var status = Object.FindAnyObjectByType<OperationBarStatus>();
            var attack = status.AttackRateRect;
            var rate = attack.Find("Value").GetComponent<TMP_Text>();
            Assert.That((rate.text, attack.GetComponent<CanvasGroup>().alpha), Is.EqualTo(("×1.0", 0f)),
                "倍率がないときは左上の欄に出ない（spec 021 FR-002）");

            var power = Object.FindAnyObjectByType<BarPowerEffect>();
            var bursts = power.BurstCount;
            yield return SpinAndStopAll();
            // 攻撃力アップは闘気が爆発する瞬間から（spec 007 FR-003）。
            Assert.That(_battle.Field.Effects.AttackRate, Is.EqualTo(1d), "揃った瞬間に攻撃力が上がる");
            yield return WaitForBarBurst(power, bursts);

            var tick = _battle.Field.Tick;
            Assert.That(_battle.Field.Effects.AttackRate, Is.EqualTo(1 + _cabinet.Rules.BarAttackStep).Within(1e-9));
            yield return null;
            yield return null;

            Assert.That(rate.text, Is.EqualTo("×" + (1 + _cabinet.Rules.BarAttackStep).ToString("0.0",
                System.Globalization.CultureInfo.InvariantCulture)));
            yield return new WaitForSecondsRealtime(0.3f); // 欄に出る動き（spec 021、0.15 秒）
            Assert.That(attack.GetComponent<CanvasGroup>().alpha, Is.EqualTo(1f));

            // 揃いのターン（spec 017）が終われば戦闘が進む。
            // 戦闘は実時間の 1/60 秒ごとに進むため、フレームが速いと2フレームでは tick が増えない。実時間で待つ。
            var turnUntil = Time.realtimeSinceStartup + 10f;
            while (_battle.IsAlignTurn && Time.realtimeSinceStartup < turnUntil)
            {
                yield return null;
            }

            yield return new WaitForSeconds(0.1f);
            Assert.That(_battle.Field.Tick, Is.GreaterThan(tick), "スロットのあとも戦闘が進む");

            // 攻撃力アップの間は味方ごとにオーラが付き、攻撃ごとに火花が出て、切れるとオーラが消えて部品が残らない（spec 007 AC-003）。
            var attacks = 0;
            var field = _battle.Field;
            void Count(BattleUnit unit, BattleEnemy enemy) => attacks++;
            field.UnitAttacked += Count;
            var sparks = power.SparkCount;
            var fades = power.FadeCount;
            var until = Time.realtimeSinceStartup + _cabinet.Rules.BarSeconds + 3f;
            while (field.Effects.IsAttackUp && Time.realtimeSinceStartup < until)
            {
                Assert.That(power.AuraCount, Is.EqualTo(AliveUnits()), "オーラの数が味方の数と合わない");
                yield return null;
            }

            field.UnitAttacked -= Count;
            yield return null;
            Assert.That((field.Effects.IsAttackUp, power.AuraCount, power.FadeCount, power.SparkCount - sparks >= attacks),
                Is.EqualTo((false, 0, fades + 1, true)), $"攻撃力アップが切れない・オーラが残る・消えない・火花が攻撃の数（{attacks}）より少ない");
            yield return WaitForPowerEnd(power);
        }

        [UnityTest]
        [Description("AC-046・spec 017 AC-001: 揃いで効果の行き先へ光が飛ぶ。演出中は戦闘が止まり、レバーを引けない")]
        public IEnumerator Aligning_Plays_The_Effect_Toward_Its_Target_While_The_Battle_Waits()
        {
            yield return LoadGame();
            var effect = Object.FindAnyObjectByType<SlotAlignEffect>();
            Assert.That(effect, Is.Not.Null, "Game シーンに揃った時の演出がない（Build Slot Align Effect (T366)）");
            var status = Object.FindAnyObjectByType<OperationBarStatus>();
            var board = Object.FindAnyObjectByType<SlotBoardEffect>();
            Assert.That(board, Is.Not.Null, "Game シーンに盤面全体の演出がない（Build Slot Board Effect (T613)）");

            // バー → 攻撃力の倍率。盤面全体の演出の代わりに足元の輪が縮まり、待ち時間の後に闘気が爆発する（spec 007）。
            // 演出中は揃いのターンで戦闘が止まり、レバーを引けない（spec 017）。
            var power = Object.FindAnyObjectByType<BarPowerEffect>();
            Assert.That(power, Is.Not.Null, "Game シーンにバーの闘気の演出がない（Build Bar Power Effect (spec 007)）");
            _cabinet.Wallet.Add(1);
            var attackScale = status.AttackRateRect.localScale;
            var barBursts = power.BurstCount;
            yield return SpinAndStopAll();
            Assert.That((effect.PlayCount, effect.LastSymbol, effect.LastTarget),
                Is.EqualTo((1, (SlotSymbol?)SlotSymbol.Bar, status.AttackRateRect)));
            Assert.That(effect.IsPlaying, Is.True, "止まり終えたら演出が始まる");
            yield return null;
            Assert.That((power.PlayCount, power.IsCharging, board.PlayCount, power.BurstCount, _battle.Field.Effects.AttackRate),
                Is.EqualTo((1, true, 0, barBursts, 1d)), "バーで輪が縮まらない・盤面全体の演出が出る・すぐ攻撃力が上がる");
            Assert.That(power.RingCount, Is.EqualTo(AliveUnits()), "味方の足元に輪が出ない");
            // 揃いのターン（spec 017 FR-001・FR-002）: 演出中は戦闘が止まり、レバーを引けない。効果の待ちは進む。
            var tick = _battle.Field.Tick;
            Assert.That(_battle.IsAlignTurn, Is.True, "揃っても揃いのターンにならない");
            var spins = _cabinet.SpinCount;
            yield return Tap(Key.Space);
            Assert.That(_cabinet.SpinCount, Is.EqualTo(spins), "演出中にレバーを引けてしまう");
            yield return new WaitForSeconds(0.1f);
            Assert.That(_battle.Field.Tick, Is.EqualTo(tick), "演出中に戦闘が進む");
            yield return WaitForBarBurst(power, barBursts);

            // 爆発の瞬間: 弱く揺れ、ヒットストップはしない（spec 007 FR-002）。
            Assert.That((_battle.IsHitStopping, power.IsShaking, power.IsCharging, _battle.Field.Effects.IsAttackUp),
                Is.EqualTo((false, true, false, true)), "爆発して揺れない・ヒットストップする・輪が止まらない・攻撃力が上がらない");
            yield return null;
            Assert.That(status.AttackRingFill, Is.GreaterThan(0f).And.LessThanOrEqualTo(1f), "攻撃力の残り時間の円が出ない（T611）");
            Assert.That(power.AuraCount, Is.EqualTo(AliveUnits()), "攻撃力アップの間の味方にオーラが付かない");
            yield return WaitForStop();
            yield return WaitForEffect(effect);
            Assert.That(status.AttackRateRect.localScale, Is.EqualTo(attackScale), "行き先の大きさが元に戻る");

            // コイン → 所持金の倍率。盤面全体の演出の代わりに台から金貨が噴き出して弱く揺れ、待ち時間の後に所持金の表示に吸い込まれて
            // 倍率が上がり、倍率の文字が弾む（spec 009）。溜めの間に引いたレバーの揃いでコインが出ていることがあるので、ここからの回数と倍率で比べる。
            var fountain = Object.FindAnyObjectByType<CoinFountainEffect>();
            Assert.That(fountain, Is.Not.Null, "Game シーンにコインの噴水の演出がない（Build Coin Fountain Effect (spec 009)）");
            yield return WaitForBoard(board);
            yield return WaitForFountainOnly(fountain);
            var coinBoardCount = board.PlayCount;
            var fountainPlays = fountain.PlayCount;
            var gains = fountain.GainCount;
            var rate = _battle.Field.Effects.MoneyRate;
            var rateSteps = _battle.Field.Effects.MoneySteps;
            var rateTextScale = status.MoneyRateTextRect.localScale;
            Select(SlotSymbol.Coin);
            yield return SpinAndStopAll();
            Assert.That((effect.LastSymbol, effect.LastTarget), Is.EqualTo(((SlotSymbol?)SlotSymbol.Coin, status.MoneyRateRect)));
            yield return null;
            Assert.That((fountain.PlayCount, board.PlayCount, fountain.GainCount, _battle.Field.Effects.MoneyRate),
                Is.EqualTo((fountainPlays + 1, coinBoardCount, gains, rate)), "コインで噴水が出ない・盤面全体の演出が出る・すぐ倍率が上がる");
            Assert.That((fountain.ActiveFountainCoinCount > 0, fountain.ActiveFountainCoinCount <= 5, fountain.IsShaking),
                Is.EqualTo((true, true, true)), "金貨が噴き出さない・数枚より多い（spec 021 FR-008）・揺れない");
            // spec 021 変更6 FR-008: 金貨は黄金の縁の伸びる先へ吸い込まれ、倍率が上がる瞬間に縁が1段伸びて場の敵が金色に光る。
            var actors = Object.FindAnyObjectByType<BattleActorsView>();
            var goldFlashes = actors.GoldFlashCount;
            var enemies = _battle.Field.Enemies.Count;
            var frameStage = fountain.FrameStage;
            var gainUntil = Time.realtimeSinceStartup + 10f;
            while (fountain.GainCount == gains && Time.realtimeSinceStartup < gainUntil)
            {
                yield return null;
            }

            Assert.That(fountain.GainCount, Is.EqualTo(gains + 1), "倍率が上がらない");
            yield return null;
            Assert.That((fountain.FrameStage, actors.GoldFlashCount - goldFlashes >= System.Math.Min(1, enemies)),
                Is.EqualTo((System.Math.Min(4, frameStage + 1), true)), "倍率が上がっても縁が1段伸びない・敵が金色に光らない");

            // 吸い込みの瞬間: 倍率が1段上がって表示が弾み、ヒットストップはしない（spec 009 FR-002・FR-003）。
            Assert.That((_battle.IsHitStopping, fountain.IsPunching, _battle.Field.Effects.MoneyRate),
                Is.EqualTo((false, true, System.Math.Round(_cabinet.Rules.CoinRateAt(rateSteps + 1), 6))), "吸い込みで弾まない・ヒットストップする・倍率が上がらない");
            yield return null;
            Assert.That(fountain.SparkleCount, Is.GreaterThan(0), "倍率が上がっても倍率の表示がきらめかない");
            yield return WaitForFountainOnly(fountain);
            Assert.That((fountain.ActiveFountainCoinCount, status.MoneyRateTextRect.localScale), Is.EqualTo((0, rateTextScale)),
                "噴水の金貨が残る・倍率の文字の大きさが戻らない");
            // 揃いの演出は終わり、縁は残ってクリックを通す（spec 021 変更6 FR-012、段ごとの広さは StageGoldTests が見る）。
            Assert.That((fountain.IsFrameBottomShown, fountain.FrameBlocksClicks), Is.EqualTo((true, false)), "縁が残らない・縁がクリックを受ける");
            yield return WaitForEffect(effect);

            // 白7 → 停止のアイコン、黄7 → 毒のアイコン（T611、上端の帯）。発動中はアイコンが濃く、残り時間の円が出る。
            _cabinet.Wallet.Add(3);
            Assert.That((status.IsStopEffectShown, status.StopRingFill), Is.EqualTo((false, 0f)), "揃う前から停止のアイコンが発動中");
            // 白7は盤面全体の演出の代わりに冷気が出て、待ち時間の後に凍りついて停止が始まる（spec 004）。
            var freeze = Object.FindAnyObjectByType<White7FreezeEffect>();
            Assert.That(freeze, Is.Not.Null, "Game シーンに白7の凍結の演出がない（Build White7 Freeze Effect (spec 004)）");
            var blueBoardCount = board.PlayCount;
            var freezes = freeze.FreezeCount;
            Select(SlotSymbol.White7);
            yield return SpinAndStopAll();
            yield return null;
            Assert.That((effect.LastSymbol, effect.LastTarget), Is.EqualTo(((SlotSymbol?)SlotSymbol.White7, status.StopEffectRect)));
            Assert.That((freeze.PlayCount, freeze.IsChilling, board.PlayCount, freeze.FreezeCount, _battle.Field.Effects.IsStopped),
                Is.EqualTo((1, true, blueBoardCount, freezes, false)), "白7で冷気が始まらない・盤面全体の演出が出る・すぐ止まる");
            Assert.That(freeze.ActiveParticleCount, Is.GreaterThan(0), "予兆の粒が出ない");
            yield return WaitForFreeze(freeze, freezes);

            // 凍結の瞬間に戦闘だけが一瞬止まる（spec 004 AC-004）。揃いのターン中なのでレバーは引けない（spec 017 FR-002）。
            Assert.That((_battle.IsHitStopping, freeze.IsShaking, freeze.IsChilling, _battle.Field.Effects.IsStopped),
                Is.EqualTo((true, true, false, true)), "凍結で戦闘が止まらない・揺れない・冷気が止まらない・停止が始まらない");
            var frozenTick = _battle.Field.Tick;
            var spinsBeforeFreezeLever = _cabinet.SpinCount;
            _cabinet.Wallet.Add(1);
            Select(SlotSymbol.Coin);
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.Space));
            yield return null;
            if (_battle.IsHitStopping)
            {
                Assert.That(_battle.Field.Tick, Is.EqualTo(frozenTick), "ヒットストップ中に戦闘が進む");
            }

            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            yield return null;
            Assert.That((_battle.IsAlignTurn, _cabinet.SpinCount), Is.EqualTo((true, spinsBeforeFreezeLever)),
                "凍結の直後（揃いのターン中）にレバーを引けてしまう");
            Assert.That((status.IsStopEffectShown, status.StopRingFill > 0f && status.StopRingFill <= 1f), Is.EqualTo((true, true)),
                "停止のアイコンと残り時間の円が出ない");

            // 停止中は生きている敵ごとに氷の塊が付き、停止が切れると砕けて消える（spec 004 AC-005）。
            // 前のフレームの数なので、その間に倒された1体ぶんのずれは許す。
            Assert.That(freeze.IceCount, Is.EqualTo(AliveEnemies()).Within(1), "停止中の敵に氷の塊が付かない");
            var shatters = freeze.ShatterCount;
            yield return WaitForStop();
            yield return WaitForEffect(effect);
            yield return WaitForBoard(board);
            var until = Time.realtimeSinceStartup + 8f;
            while (_battle.Field.Effects.IsStopped && Time.realtimeSinceStartup < until)
            {
                yield return null;
            }

            yield return null;
            Assert.That((_battle.Field.Effects.IsStopped, freeze.IceCount, freeze.ShatterCount), Is.EqualTo((false, 0, shatters + 1)),
                "停止が切れない・氷が残る・砕けない");
            yield return WaitForFreezeEnd(freeze);

            // 黄7は盤面全体の演出の代わりに毒の沼が湧き、待ち時間の後に弾けて毒が始まる（spec 006）。
            var poison = Object.FindAnyObjectByType<Yellow7PoisonEffect>();
            Assert.That(poison, Is.Not.Null, "Game シーンに黄7の毒の演出がない（Build Yellow7 Poison Effect (spec 006)）");
            var yellowBoardCount = board.PlayCount;
            var bursts = poison.BurstCount;
            Select(SlotSymbol.Yellow7);
            yield return SpinAndStopAll();
            yield return null;
            Assert.That((effect.LastSymbol, effect.LastTarget), Is.EqualTo(((SlotSymbol?)SlotSymbol.Yellow7, status.PoisonEffectRect)));
            Assert.That((poison.PlayCount, poison.IsBubbling, board.PlayCount, poison.BurstCount, _battle.Field.Effects.IsPoisoned),
                Is.EqualTo((1, true, yellowBoardCount, bursts, false)), "黄7で沼が湧かない・盤面全体の演出が出る・すぐ毒が始まる");
            Assert.That(poison.ActiveParticleCount, Is.GreaterThan(0), "沼の粒が出ない");
            // 敵の足元にも沼が湧く（前のフレームの数なので1体ぶんのずれは許す）。
            Assert.That(poison.EnemySwampCount, Is.EqualTo(AliveEnemies()).Within(1), "敵の足元に沼が湧かない");
            yield return WaitForBurst(poison, bursts);

            // 弾ける瞬間: 弱く揺れ、ヒットストップはしない（spec 006 FR-002）。
            Assert.That((_battle.IsHitStopping, poison.IsShaking, poison.IsBubbling, _battle.Field.Effects.IsPoisoned),
                Is.EqualTo((false, true, false, true)), "弾けて揺れない・ヒットストップする・沼が止まらない・毒が始まらない");
            yield return null;
            Assert.That((status.IsPoisonEffectShown, status.PoisonRingFill > 0f && status.PoisonRingFill <= 1f), Is.EqualTo((true, true)),
                "毒のアイコンと残り時間の円が出ない");

            // 毒の間は生きている敵ごとにオーラが付き、ダメージごとに点滅し、毒が切れると消える（spec 006 AC-003）。
            Assert.That(poison.AuraCount, Is.EqualTo(AliveEnemies()).Within(1), "毒の間の敵にオーラが付かない");
            var flashes = poison.FlashCount;
            var fades = poison.FadeCount;
            var flashUntil = Time.realtimeSinceStartup + 3f;
            while (poison.FlashCount == flashes && Time.realtimeSinceStartup < flashUntil)
            {
                yield return null;
            }

            Assert.That(poison.FlashCount, Is.GreaterThan(flashes), "毒のダメージでオーラが点滅しない");
            var poisonUntil = Time.realtimeSinceStartup + 8f;
            while (_battle.Field.Effects.IsPoisoned && Time.realtimeSinceStartup < poisonUntil)
            {
                yield return null;
            }

            yield return null;
            Assert.That((_battle.Field.Effects.IsPoisoned, poison.AuraCount, poison.FadeCount), Is.EqualTo((false, 0, fades + 1)),
                "毒が切れない・オーラが残る・消えない");
            yield return WaitForEffect(effect);
            yield return WaitForPoisonEnd(poison);

            // 赤7 → その場の効果なので帯に行き先はない。盤面全体の演出の代わりに息吹が出て、待ち時間の後に爆発する（spec 003）。
            var breath = Object.FindAnyObjectByType<Red7BreathEffect>();
            Assert.That(breath, Is.Not.Null, "Game シーンに赤7の息吹の演出がない（Build Red7 Breath Effect (spec 003)）");
            var boardCount = board.PlayCount;
            var strikes = breath.StrikeCount;
            Select(SlotSymbol.Red7);
            yield return SpinAndStopAll();
            Assert.That((effect.LastSymbol, effect.LastTarget), Is.EqualTo(((SlotSymbol?)SlotSymbol.Red7, (RectTransform)null)));
            Assert.That((breath.PlayCount, breath.IsBreathing, board.PlayCount, breath.StrikeCount),
                Is.EqualTo((1, true, boardCount, strikes)), "赤7で息吹が始まらない・盤面全体の演出が出る・すぐ爆発する");
            yield return null;
            Assert.That(breath.ActiveParticleCount, Is.GreaterThan(0), "予兆の粒が出ない");
            yield return WaitForStrike(breath, strikes);

            // 爆発の瞬間に戦闘だけが一瞬止まる（spec 003 AC-006）。揃いのターン中なのでレバーは引けない（spec 017 FR-002）。
            Assert.That((_battle.IsHitStopping, breath.IsShaking, breath.IsBreathing), Is.EqualTo((true, true, false)),
                "爆発で戦闘が止まらない・揺れない・息吹が止まらない");
            var struckTick = _battle.Field.Tick;
            _cabinet.Wallet.Add(1);
            Select(SlotSymbol.Coin);
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.Space));
            yield return null;
            if (_battle.IsHitStopping)
            {
                Assert.That(_battle.Field.Tick, Is.EqualTo(struckTick), "ヒットストップ中に戦闘が進む");
            }

            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            yield return null;
            Assert.That((_battle.IsAlignTurn, _cabinet.IsSpinning), Is.EqualTo((true, false)),
                "爆発の直後（揃いのターン中）にレバーを引けてしまう（spec 017 FR-002）");
            var turnUntil = Time.realtimeSinceStartup + 10f;
            while (_battle.IsAlignTurn && Time.realtimeSinceStartup < turnUntil)
            {
                yield return null;
            }

            yield return new WaitForSeconds(0.3f);
            Assert.That((_battle.IsHitStopping, _battle.Field.Tick > struckTick), Is.EqualTo((false, true)), "ヒットストップとターンの後に戦闘が進まない");
            yield return WaitForStop();
            yield return WaitForEffect(effect);
            yield return WaitForBreath(breath);

            // 緑7 → その場の効果で帯に行き先はない。盤面全体の演出の代わりに光が降り、待ち時間の後に光の柱が立って回復する（spec 005）。
            var heal = Object.FindAnyObjectByType<Green7HealEffect>();
            Assert.That(heal, Is.Not.Null, "Game シーンに緑7の回復の演出がない（Build Green7 Heal Effect (spec 005)）");
            var greenBoardCount = board.PlayCount;
            for (var round = 0; round < 2; round++)
            {
                // 続けて揃えても同じように出て、部品が残らない（AC-003）。
                var heals = heal.HealCount;
                _cabinet.Wallet.Add(1);
                Select(SlotSymbol.Green7);
                yield return SpinAndStopAll();
                yield return null;
                Assert.That((effect.LastSymbol, effect.LastTarget), Is.EqualTo(((SlotSymbol?)SlotSymbol.Green7, (RectTransform)null)));
                Assert.That((heal.PlayCount, heal.IsShowering, board.PlayCount, heal.HealCount),
                    Is.EqualTo((round + 1, true, greenBoardCount, heals)), "緑7で光が降り始めない・盤面全体の演出が出る・すぐ回復する");
                Assert.That(heal.ActiveParticleCount, Is.GreaterThan(0), "予兆の粒が出ない");
                Assert.That(heal.IsCircleShown, Is.True, "待ちの間に盤面全体の魔法陣が出ない（spec 008 FR-003）");
                var circleFlashes = heal.CircleFlashCount;
                yield return WaitForHeal(heal, heals);

                // 柱の瞬間: 生きている味方ごとに柱が立ち、戦闘は止まらない（FR-003）。魔法陣は強く光って消えていく（spec 008）。
                Assert.That((heal.PillarCount, heal.IsShowering, _battle.IsHitStopping), Is.EqualTo((AliveUnits(), false, false)),
                    "味方ごとに光の柱が立たない・光が降り止まない・ヒットストップする");
                Assert.That((heal.CircleFlashCount, heal.IsCircleShown), Is.EqualTo((circleFlashes + 1, false)),
                    "回復の瞬間に魔法陣が光らない・残る");
                yield return WaitForStop();
                yield return WaitForEffect(effect);
                yield return WaitForHealEnd(heal);
            }

            Assert.That(board.ActivePieceCount, Is.EqualTo(0), "盤面全体の演出の部品が残る");
        }

        [UnityTest]
        [Description("AC-110（T614、FR-116）: 中身は外枠の内側に縮み、LED は普段落ち着いて光り、揃うとリール窓から出目の色の波が広がって普段に戻る")]
        public IEnumerator Cabinet_Frame_Lights_Flow_And_Flash_On_Align()
        {
            yield return LoadGame();
            var lights = Object.FindAnyObjectByType<SlotCabinetLights>();
            Assert.That(lights, Is.Not.Null, "Game シーンに外枠の LED がない（Build Cabinet Frame (T614)）");
            Assert.That(lights.LightCount, Is.GreaterThan(40), "LED が少ない");
            Assert.That(lights.WindowLightCount, Is.GreaterThan(20), "リール窓まわりの LED が少ない");
            var root = (RectTransform)GameObject.Find("Portrait Root").transform;
            var scale = (float)UnitySlotTower.Core.Layout.PortraitLayout.ContentScale;
            Assert.That(new[] { root.rect.width, root.rect.height }, Is.EqualTo(new[] { 1440f * scale, 1920f * scale }).Within(0.01f),
                "中身が外枠の内側に縮んでいない");
            foreach (var graphic in lights.GetComponentsInChildren<Graphic>(true))
            {
                Assert.That(graphic.raycastTarget, Is.False, $"外枠の {graphic.name} がクリックを受ける");
            }

            // 普段: 実時間でゆっくり明るさが揺れる（どれかの LED の色が変わる）。
            var before = new Color[lights.LightCount];
            var windowBefore = new Color[lights.WindowLightCount];
            for (var i = 0; i < before.Length; i++) before[i] = lights.LightColor(i);
            for (var i = 0; i < windowBefore.Length; i++) windowBefore[i] = lights.WindowLightColor(i);
            yield return new WaitForSecondsRealtime(0.3f);
            var changed = false;
            var windowChanged = false;
            for (var i = 0; i < before.Length && !changed; i++) changed = lights.LightColor(i) != before[i];
            for (var i = 0; i < windowBefore.Length && !windowChanged; i++) windowChanged = lights.WindowLightColor(i) != windowBefore[i];
            Assert.That((changed, windowChanged, lights.IsFlashing), Is.EqualTo((true, true, false)), "普段の LED が流れない");

            // 揃うと出目の色で点滅し、しばらくして流れに戻る。
            _cabinet.Wallet.Add(1);
            Select(SlotSymbol.Green7);
            yield return SpinAndStopAll();
            Assert.That((lights.IsFlashing, lights.FlashSymbol), Is.EqualTo((true, (SlotSymbol?)SlotSymbol.Green7)),
                "揃っても LED が出目の色で光らない");
            // 波はリール窓から広がる: 窓の LED のほうが外枠の LED より中心に近い。
            var nearestWindow = float.MaxValue;
            var nearestFrame = float.MaxValue;
            for (var i = 0; i < lights.WindowLightCount; i++) nearestWindow = Mathf.Min(nearestWindow, lights.WindowLightDistance(i));
            for (var i = 0; i < lights.LightCount; i++) nearestFrame = Mathf.Min(nearestFrame, lights.LightDistance(i));
            Assert.That(nearestWindow, Is.LessThan(nearestFrame), "光の波がリール窓から広がらない");
            var until = Time.realtimeSinceStartup + 5f;
            while (lights.IsFlashing && Time.realtimeSinceStartup < until)
            {
                yield return null;
            }

            Assert.That((lights.IsFlashing, lights.FlashSymbol), Is.EqualTo((false, (SlotSymbol?)null)), "LED の点滅が終わらない");
        }

        [UnityTest]
        [Description("spec 009 AC-003・AC-006: 倒した敵の所持金はお札（1枚＋倍率で増える）が所持金へ、コインは枚数分が台のコインの数へ飛び、着くまで表示に入らない。同時の上限を超えた分は飛ばさずすぐ表示に入る。倍率の表示がきらめく")]
        public IEnumerator Defeated_Enemies_Throw_Bills_And_Coins_To_Their_Displays()
        {
            yield return LoadGame();
            var fountain = Object.FindAnyObjectByType<CoinFountainEffect>();
            Assert.That(fountain, Is.Not.Null, "Game シーンにコインの噴水の演出がない（Build Coin Fountain Effect (spec 009)）");
            var status = Object.FindAnyObjectByType<OperationBarStatus>();
            var until = Time.realtimeSinceStartup + 10f;
            while (_battle.Field.Enemies.Count == 0 && Time.realtimeSinceStartup < until)
            {
                yield return null;
            }

            Assert.That(_battle.Field.Enemies.Count, Is.GreaterThan(0), "敵が出てこない");
            var enemy = _battle.Field.Enemies[0];
            var money = _battle.Run.Wallet.Coins;
            var credit = _cabinet.Wallet.Coins;

            // 倍率 1: お札1枚とコイン2枚。飛んでいる間は表示に入らない（FR-009）。
            fountain.ShowDefeated(enemy, 30, 2);
            Assert.That((fountain.BillCount, fountain.KillCoinCount, status.MoneyHeldBack, _cabinet.CreditHeldBack), Is.EqualTo((1, 3, 30, 2)),
                "倍率 1 でお札1枚・コイン2枚が飛ばない");
            yield return null;
            Assert.That((status.ShownMoney, _cabinet.ShownCredit, fountain.SparkleCount),
                Is.EqualTo((Mathf.Max(0, money - 30), Mathf.Max(0, credit - 2), 0)), "飛んでいる分が表示に入っている・倍率 1 できらめく");
            yield return WaitForFountainEnd(fountain);
            yield return null;
            Assert.That((status.MoneyHeldBack, _cabinet.CreditHeldBack, status.ShownMoney, _cabinet.ShownCredit),
                Is.EqualTo((0, 0, money, credit)), "着いても表示が実際の値にそろわない");

            // 倍率 1.2: お札は3枚に分かれる。倍率の表示のきらめきは2つ。
            // 倍率をちょうど 1.2 にする（slot_rules.csv の coin_rates 1.1→1.3 のちょうど間）。
            _battle.Field.Effects.AddCoin(1.5);
            fountain.ShowDefeated(enemy, 30, 0);
            Assert.That((fountain.BillCount, status.MoneyHeldBack), Is.EqualTo((4, 30)), "倍率 1.2 でお札が3枚にならない");
            yield return null;
            Assert.That(fountain.SparkleCount, Is.EqualTo(2), "倍率 1.2 で倍率の表示のきらめきが2つでない");
            yield return WaitForFountainEnd(fountain);

            // 上限（2.0倍、お札11枚）で20体を一度に倒すと、お札220枚とコイン20枚が全部同時に飛ぶ（大量に飛んでよい、spec 021 D-25）。
            for (var i = 0; i < 3; i++)
            {
                _battle.Field.Effects.AddCoin();
            }

            for (var i = 0; i < 20; i++)
            {
                fountain.ShowDefeated(enemy, 60, 1);
            }

            Assert.That((fountain.ActiveKillCoinCount, status.MoneyHeldBack, _cabinet.CreditHeldBack), Is.EqualTo((20 * 12, 20 * 60, 20)),
                "20体ぶんのお札・コインが全部は飛ばない");
            // 安全の上限を超える分だけは飛ばさずすぐ表示に入る。
            for (var i = 0; i < 20; i++)
            {
                fountain.ShowDefeated(enemy, 60, 1);
            }

            Assert.That((fountain.ActiveKillCoinCount, status.MoneyHeldBack < 40 * 60), Is.EqualTo((fountain.MaxKillCoins, true)),
                "安全の上限を超えて飛ぶ・飛ばない分まで表示から外している");
            yield return WaitForFountainEnd(fountain);
            yield return null;
            Assert.That((fountain.ActiveKillCoinCount, status.MoneyHeldBack, _cabinet.CreditHeldBack, status.ShownMoney, _cabinet.ShownCredit),
                Is.EqualTo((0, 0, 0, money, credit)), "お札・コインが残る・表示が実際の値にそろわない");
        }

        // 赤7の爆発を待つ（待ち時間は slot_rules.csv の red_delay_seconds、戦闘の時間）。
        private static IEnumerator WaitForStrike(Red7BreathEffect breath, int strikes)
        {
            var until = Time.realtimeSinceStartup + 5f;
            while (breath.StrikeCount == strikes && Time.realtimeSinceStartup < until)
            {
                yield return null;
            }

            Assert.That(breath.StrikeCount, Is.EqualTo(strikes + 1), "赤7の息吹が爆発しない");
        }

        // 息吹・揺れ・粒がすべて終わる（部品が残らない、spec 003 AC-002）。
        private static IEnumerator WaitForBreath(Red7BreathEffect breath)
        {
            var until = Time.realtimeSinceStartup + 6f;
            while (breath.IsPlaying && Time.realtimeSinceStartup < until)
            {
                yield return null;
            }

            Assert.That((breath.IsPlaying, breath.ActiveParticleCount), Is.EqualTo((false, 0)), "赤7の息吹の演出が終わらない・粒が残る");
        }

        // 白7の凍結を待つ（待ち時間は slot_rules.csv の white_delay_seconds、戦闘の時間）。
        private static IEnumerator WaitForFreeze(White7FreezeEffect freeze, int freezes)
        {
            var until = Time.realtimeSinceStartup + 5f;
            while (freeze.FreezeCount == freezes && Time.realtimeSinceStartup < until)
            {
                yield return null;
            }

            Assert.That(freeze.FreezeCount, Is.EqualTo(freezes + 1), "白7で盤面が凍りつかない");
        }

        // 冷気・氷・揺れ・粒がすべて終わる（部品が残らない、spec 004 AC-005）。
        private static IEnumerator WaitForFreezeEnd(White7FreezeEffect freeze)
        {
            var until = Time.realtimeSinceStartup + 6f;
            while (freeze.IsPlaying && Time.realtimeSinceStartup < until)
            {
                yield return null;
            }

            Assert.That((freeze.IsPlaying, freeze.ActiveParticleCount), Is.EqualTo((false, 0)), "白7の凍結の演出が終わらない・粒が残る");
        }

        [UnityTest]
        [Description("spec 024 AC-001・AC-002: 青7で風の筋 → 竜巻で攻撃速度アップ → 体の青い縁・残像（spec 040 AC-002）と攻撃ごとの筋 → 切れて消え、部品が残らない。盤面の仮の矢印は出ない")]
        public IEnumerator Aligning_Blue7_Plays_The_Gale_And_Speeds_Up_Attacks()
        {
            yield return LoadGame();
            var gale = Object.FindAnyObjectByType<Blue7GaleEffect>();
            Assert.That(gale, Is.Not.Null, "Game シーンに青7の疾風の演出がない（Build Blue7 Gale Effect (spec 024)）");
            var board = Object.FindAnyObjectByType<SlotBoardEffect>();
            var boardCount = board.PlayCount;
            var whirls = gale.WhirlCount;
            Select(SlotSymbol.Blue7);
            yield return SpinAndStopAll();
            yield return null;
            Assert.That((gale.PlayCount, gale.IsGusting, board.PlayCount, gale.WhirlCount, _battle.Field.Effects.SpeedRate),
                Is.EqualTo((1, true, boardCount, whirls, 1d)), "青7で風が吹かない・盤面の矢印が出る・すぐ攻撃速度が上がる");

            var until = Time.realtimeSinceStartup + 5f;
            while (gale.WhirlCount == whirls && Time.realtimeSinceStartup < until)
            {
                yield return null;
            }

            Assert.That((gale.WhirlCount, _battle.Field.Effects.IsSpeedUp), Is.EqualTo((whirls + 1, true)), "竜巻が来ない・攻撃速度が上がらない");
            yield return null;
            Assert.That((gale.IsGusting, gale.MarkCount), Is.EqualTo((false, AliveUnits())), "竜巻の後も風の筋が続く・味方に目印が付かない");

            // 効果の間は味方ごとに目印、攻撃ごとに筋。切れると目印が消え、部品が残らない（AC-002）。
            Select(null);
            var attacks = 0;
            var field = _battle.Field;
            void Count(BattleUnit unit, BattleEnemy enemy) => attacks++;
            field.UnitAttacked += Count;
            var afterimages = gale.AfterimageCount;
            var fades = gale.FadeCount;
            until = Time.realtimeSinceStartup + (float)_cabinet.Rules.BlueSpeedSeconds + 15f;
            while (field.Effects.IsSpeedUp && Time.realtimeSinceStartup < until)
            {
                Assert.That(gale.MarkCount, Is.EqualTo(AliveUnits()), "目印の数が味方の数と合わない");
                yield return null;
            }

            field.UnitAttacked -= Count;
            yield return null;
            Assert.That((field.Effects.IsSpeedUp, gale.MarkCount, gale.FadeCount, gale.AfterimageCount - afterimages >= attacks),
                Is.EqualTo((false, 0, fades + 1, true)), $"攻撃速度アップが切れない・目印が残る・消えない・残像が攻撃の数（{attacks}）より少ない");
            until = Time.realtimeSinceStartup + 6f;
            while (gale.IsPlaying && Time.realtimeSinceStartup < until)
            {
                yield return null;
            }

            Assert.That((gale.IsPlaying, gale.ActiveParticleCount), Is.EqualTo((false, 0)), "青7の疾風の演出が終わらない・粒が残る");
        }

        // バーの闘気が爆発するのを待つ（待ち時間は slot_rules.csv の bar_delay_seconds、戦闘の時間）。
        private static IEnumerator WaitForBarBurst(BarPowerEffect power, int bursts)
        {
            var until = Time.realtimeSinceStartup + 5f;
            while (power.BurstCount == bursts && Time.realtimeSinceStartup < until)
            {
                yield return null;
            }

            Assert.That(power.BurstCount, Is.EqualTo(bursts + 1), "バーの闘気が爆発しない");
        }

        // 輪・オーラ・揺れ・粒がすべて終わる（部品が残らない、spec 007 AC-003）。
        private static IEnumerator WaitForPowerEnd(BarPowerEffect power)
        {
            var until = Time.realtimeSinceStartup + 6f;
            while (power.IsPlaying && Time.realtimeSinceStartup < until)
            {
                yield return null;
            }

            Assert.That((power.IsPlaying, power.ActiveParticleCount), Is.EqualTo((false, 0)), "バーの闘気の演出が終わらない・粒が残る");
        }

        // 黄7の沼が弾けるのを待つ（待ち時間は slot_rules.csv の yellow_delay_seconds、戦闘の時間）。
        private static IEnumerator WaitForBurst(Yellow7PoisonEffect poison, int bursts)
        {
            var until = Time.realtimeSinceStartup + 5f;
            while (poison.BurstCount == bursts && Time.realtimeSinceStartup < until)
            {
                yield return null;
            }

            Assert.That(poison.BurstCount, Is.EqualTo(bursts + 1), "黄7の沼が弾けない");
        }

        // 沼・オーラ・揺れ・粒がすべて終わる（部品が残らない、spec 006 AC-003）。
        private static IEnumerator WaitForPoisonEnd(Yellow7PoisonEffect poison)
        {
            var until = Time.realtimeSinceStartup + 6f;
            while (poison.IsPlaying && Time.realtimeSinceStartup < until)
            {
                yield return null;
            }

            Assert.That((poison.IsPlaying, poison.ActiveParticleCount), Is.EqualTo((false, 0)), "黄7の毒の演出が終わらない・粒が残る");
        }

        // 緑7の光の柱を待つ（待ち時間は slot_rules.csv の green_delay_seconds、戦闘の時間）。
        private static IEnumerator WaitForHeal(Green7HealEffect heal, int heals)
        {
            var until = Time.realtimeSinceStartup + 5f;
            while (heal.HealCount == heals && Time.realtimeSinceStartup < until)
            {
                yield return null;
            }

            Assert.That(heal.HealCount, Is.EqualTo(heals + 1), "緑7の光の柱が立たない");
        }

        // 降る光・柱・粒がすべて終わる（部品が残らない、spec 005 AC-003）。
        private static IEnumerator WaitForHealEnd(Green7HealEffect heal)
        {
            var until = Time.realtimeSinceStartup + 6f;
            while (heal.IsPlaying && Time.realtimeSinceStartup < until)
            {
                yield return null;
            }

            Assert.That((heal.IsPlaying, heal.ActiveParticleCount), Is.EqualTo((false, 0)), "緑7の回復の演出が終わらない・粒が残る");
        }

        [UnityTest]
        [Description("spec 021 AC-002・AC-006（変更3 D-09）: 左上の欄は発動中のスキルだけを発動した順に上から縦に出し、発動していない部品は次に入る場所に隠して置く。終われば消える")]
        public IEnumerator Skill_Tray_Shows_Only_Active_Skills()
        {
            yield return LoadGame();
            var status = Object.FindAnyObjectByType<OperationBarStatus>();
            var tray = Object.FindAnyObjectByType<SlotSkillTray>();
            Assert.That(tray, Is.Not.Null, "Game シーンに発動中のスキルの欄がない（Battle HUD Layout (spec 021)）");
            yield return null;
            Assert.That((tray.ActiveCount, status.AttackRateRect.GetComponent<CanvasGroup>().alpha), Is.EqualTo((0, 0f)),
                "何も発動していないのに欄に出る");

            var power = Object.FindAnyObjectByType<BarPowerEffect>();
            var bursts = power.BurstCount;
            yield return SpinAndStopAll();
            yield return WaitForBarBurst(power, bursts);
            yield return new WaitForSecondsRealtime(0.4f);
            var attack = status.AttackRateRect;
            var stop = status.StopEffectRect;
            Assert.That((tray.ActiveCount, tray.IsActive(SlotSkillTray.Attack), tray.SlotOf(SlotSkillTray.Attack),
                    attack.GetComponent<CanvasGroup>().alpha, tray.SlotOf(SlotSkillTray.Stop), stop.GetComponent<CanvasGroup>().alpha),
                Is.EqualTo((1, true, 0, 1f, 1, 0f)), "攻撃力が上端に出ない・停止が出る・次の場所にない");
            // 枠はアイコンより縦に長く、間隔を負にして詰めている（2026-12-13）ので、枠の高さではなく位置の上下だけを見る。
            Assert.That((stop.anchoredPosition.y < attack.anchoredPosition.y - attack.rect.height * 0.5f,
                    Mathf.Approximately(stop.anchoredPosition.x, attack.anchoredPosition.x)), Is.EqualTo((true, true)),
                "発動していない部品が、発動中の部品の下（次に入る場所）に左を揃えてない");

            // 変更10 D-23: お金の倍率は欄に並ばず、つまみ（所持金）の中にあって倍率が 1 の間は隠れている。
            var money = status.MoneyRateRect;
            var drawer = Object.FindAnyObjectByType<CardDrawer>();
            Assert.That((tray.Holds(SlotSkillTray.Money), money.IsChildOf(drawer.TabRect), money.GetComponent<CanvasGroup>().alpha),
                Is.EqualTo((false, true, 0f)), "お金の倍率が欄にある・所持金の隣にない・倍率 1 で出ている");

            var until = Time.realtimeSinceStartup + _cabinet.Rules.BarSeconds + 3f;
            while (tray.IsActive(SlotSkillTray.Attack) && Time.realtimeSinceStartup < until)
            {
                yield return null;
            }

            yield return WaitForPowerEnd(power);
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.That((tray.ActiveCount, attack.GetComponent<CanvasGroup>().alpha), Is.EqualTo((0, 0f)), "効果が切れても欄に残る");
        }

        [UnityTest]
        [Description("spec 021 AC-003・AC-006（変更2 D-08・変更3 D-10）: 札は開いて始まり、札を押せる。配置中も開いたまま。つまみのクリックで閉じ、もう一度で開く。矢印は動く向きを指す")]
        public IEnumerator Card_Drawer_Toggles_With_The_Tab()
        {
            yield return LoadGame();
            var drawer = Object.FindAnyObjectByType<CardDrawer>();
            Assert.That(drawer, Is.Not.Null, "Game シーンに開閉式の札がない（Battle HUD Layout (spec 021)）");
            var icon = Object.FindObjectsByType<UnitBarIcon>(FindObjectsSortMode.None)[0];
            var tabRect = (RectTransform)drawer.transform.Find("Tab");
            var arrow = tabRect.GetComponentInChildren<TriangleGraphic>();
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.That((drawer.IsOpen, HitsCard(icon, ScreenCenter((RectTransform)icon.transform)), arrow.Pointing),
                Is.EqualTo((true, true, TriangleGraphic.Direction.Down)), "開いて始まらない・開いているのに札を押せない・矢印が下でない");
            var bar = (RectTransform)icon.transform.parent;
            Assert.That((bar.anchoredPosition.y, bar.anchorMin.y), Is.EqualTo((0f, 0f)), "開いた札の列が枠の下端にない");
            // つまみのクリックは UI に当たる（盤面の押下にならない）。
            Assert.That(HitsTarget(drawer.TabButton.transform, ScreenCenter(tabRect)), Is.True, "つまみの上のクリックがつまみに当たらない");

            // 配置中も自動では閉じない（FR-006）。
            _battle.Run.Wallet.Add(1000);
            Object.FindAnyObjectByType<UnitPlacementInput>().SelectSlot(0);
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.That((_battle.Deployment.Phase != DeployPhase.Idle, drawer.IsOpen), Is.EqualTo((true, true)), "配置にならない・配置中に閉じる");

            drawer.TabButton.onClick.Invoke();
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.That((drawer.OpenAmount, HitsCard(icon, ScreenCenter((RectTransform)icon.transform)), arrow.Pointing),
                Is.EqualTo((0f, false, TriangleGraphic.Direction.Up)), "クリックで閉じない・閉じているのに札を押せる・矢印が上でない");

            drawer.TabButton.onClick.Invoke();
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.That((drawer.IsOpen, arrow.Pointing), Is.EqualTo((true, TriangleGraphic.Direction.Down)), "もう一度クリックしても開かない");
        }

        // その位置の UI のレイキャストの一番上が target（の子）か。
        private static bool HitsTarget(Transform target, Vector2 screen)
        {
            var events = UnityEngine.EventSystems.EventSystem.current;
            var hits = new List<UnityEngine.EventSystems.RaycastResult>();
            events.RaycastAll(new UnityEngine.EventSystems.PointerEventData(events) { position = screen }, hits);
            return hits.Count > 0 && hits[0].gameObject.transform.IsChildOf(target);
        }

        // 倍率の表示（小数1桁、四捨五入）と同じ丸め。
        private static string Tenths(double rate) =>
            (System.Math.Round(rate * 10, System.MidpointRounding.AwayFromZero) / 10).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);

        private static Vector2 ScreenCenter(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return RectTransformUtility.WorldToScreenPoint(null, (corners[0] + corners[2]) * 0.5f);
        }

        // その位置の UI のレイキャストが札（の子）に当たるか。
        private static bool HitsCard(UnitBarIcon icon, Vector2 screen)
        {
            var events = UnityEngine.EventSystems.EventSystem.current;
            var hits = new List<UnityEngine.EventSystems.RaycastResult>();
            events.RaycastAll(new UnityEngine.EventSystems.PointerEventData(events) { position = screen }, hits);
            return hits.Count > 0 && hits[0].gameObject.transform.IsChildOf(icon.transform);
        }

        private int AliveUnits()
        {
            var count = 0;
            foreach (var unit in _battle.Field.Units)
            {
                if (unit.IsAlive) count++;
            }

            return count;
        }

        private int AliveEnemies()
        {
            var count = 0;
            foreach (var enemy in _battle.Field.Enemies)
            {
                if (enemy.IsAlive) count++;
            }

            return count;
        }

        // コインの金貨が吸い込まれて倍率が上がるのを待つ（待ち時間は slot_rules.csv の coin_delay_seconds、戦闘の時間）。
        // 噴水だけを待つ（倒した敵のお札・コインは待たない。戦闘が続いていると途切れないため）。
        private static IEnumerator WaitForFountainOnly(CoinFountainEffect fountain)
        {
            var until = Time.realtimeSinceStartup + 5f;
            while (fountain.IsFountainPlaying && Time.realtimeSinceStartup < until)
            {
                yield return null;
            }

            Assert.That((fountain.IsFountainPlaying, fountain.ActiveFountainCoinCount), Is.EqualTo((false, 0)), "コインの噴水の演出が終わらない");
        }

        private static IEnumerator WaitForFountainEnd(CoinFountainEffect fountain)
        {
            var until = Time.realtimeSinceStartup + 5f;
            while (fountain.IsPlaying && Time.realtimeSinceStartup < until)
            {
                yield return null;
            }

            Assert.That((fountain.IsPlaying, fountain.ActiveCoinCount), Is.EqualTo((false, 0)), "コインの噴水の演出が終わらない");
        }

        private static IEnumerator WaitForBoard(SlotBoardEffect board)
        {
            var until = Time.realtimeSinceStartup + 5f;
            while (board.IsPlaying && Time.realtimeSinceStartup < until)
            {
                yield return null;
            }

            Assert.That(board.IsPlaying, Is.False, "盤面全体の演出が終わらない");
        }

        // 次に回すときの揃い（null はハズレ）。回すたびに決め打ちで渡す（spec 011 の ForcedHits）。
        private SlotSymbol? _selected;

        private IEnumerator LoadGame()
        {
            SlotCabinet.RandomOverride = new SeededRandom(1);
            SceneManager.sceneLoaded -= UseOpeningWaves;
            SceneManager.sceneLoaded += UseOpeningWaves;
            yield return SceneManager.LoadSceneAsync("Game");
            _battle = Object.FindAnyObjectByType<BattleController>();
            _cabinet = Object.FindAnyObjectByType<SlotCabinet>();
            for (var i = 0; i < 300 && _battle.Field == null; i++)
            {
                yield return null;
            }

            Assert.That(_battle.Field, Is.Not.Null, "Game シーンの戦闘が始まらない");
            yield return StageTestUtil.WaitForIntro(_battle);
            Select(SlotSymbol.Bar);
            yield return null;
            _reels = _cabinet.GetComponentsInChildren<SlotReelView>();
        }

        // 次の回を中段のその出目（null はハズレ）にする。
        private void Select(SlotSymbol? outcome)
        {
            _selected = outcome;
            _cabinet.ForcedHits = outcome.HasValue
                ? new[] { new SlotLineHit(0, outcome.Value) }
                : System.Array.Empty<SlotLineHit>();
        }

        private IEnumerator WaitForStop()
        {
            var until = Time.realtimeSinceStartup + 5f;
            while (_cabinet.IsSpinning && Time.realtimeSinceStartup < until)
            {
                yield return null;
            }

            Assert.That(_cabinet.IsSpinning, Is.False, "リールが止まらない");
        }

        private static IEnumerator WaitForEffect(SlotAlignEffect effect)
        {
            var until = Time.realtimeSinceStartup + 5f;
            while (effect.IsPlaying && Time.realtimeSinceStartup < until)
            {
                yield return null;
            }

            Assert.That(effect.IsPlaying, Is.False, "演出が終わらない");
        }

        // Space で回し、リールが自動で止まるまで実時間で待つ。
        private IEnumerator SpinAndStopAll()
        {
            // 前の揃いのターン（spec 017）が終わるまでレバーは効かない。
            var turnUntil = Time.realtimeSinceStartup + 15f;
            while (_battle.IsAlignTurn && Time.realtimeSinceStartup < turnUntil)
            {
                yield return null;
            }

            Assert.That(_battle.IsAlignTurn, Is.False, "揃いのターンが終わらない");
            Select(_selected);
            yield return Tap(Key.Space);
            for (var i = 0; i < 180 && !_reels[0].IsSpinning; i++)
            {
                yield return null;
            }

            Assert.That(_reels[0].IsSpinning, Is.True, "Space でリールが回らない");
            var until = Time.realtimeSinceStartup + 5f;
            while (_cabinet.IsSpinning && Time.realtimeSinceStartup < until)
            {
                yield return null;
            }

            Assert.That(_cabinet.IsSpinning, Is.False, "リールが止まらない");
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
