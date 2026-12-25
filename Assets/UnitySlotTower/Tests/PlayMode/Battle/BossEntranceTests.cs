using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using UnitySlotTower.Battle;
using UnitySlotTower.Core.Battle;
using UnitySlotTower.Core.Slot;
using UnitySlotTower.Flow;
using UnitySlotTower.Slot;

namespace UnitySlotTower.Tests.PlayMode.Battle
{
    [Description("spec 034 AC-001: ボスが出ると戦闘だけを止めて登場を1回見せる")]
    public sealed class BossEntranceTests
    {
        private const string Waves =
            "stage,wave,time,enemy_id,spawn,path_id,is_boss,count,interval\n" +
            "1,1,0,melee,S2,first_g2,0,1,0\n2,1,0,melee,S1,battle_a_g1,0,1,0\n3,1,0,air,S1,roof_a_a1,0,1,0\n" +
            "4,1,0,melee,S2,elite_a_g2,0,4,1\n4,1,1,mid_boss,S1,elite_a_g1,1,1,0\n" +
            "5,1,0,melee,S1,battle_c_g1,0,1,0\n6,1,0,melee,S1,battle_d_g1,0,1,0\n7,1,0,melee,S1,battle_e_g1,0,1,0\n" +
            "8,1,0,melee,S1,boss_a_g1,0,4,1\n8,1,1,final_boss,S2,boss_a_g2,1,1,0\n";

        private BattleController _battle;
        private RunController _run;
        private BossEntranceView _view;
        private BattleFieldView _field;
        private bool _runInBackground;

        private static void UseWaves(Scene scene, LoadSceneMode mode)
        {
            var battle = Object.FindAnyObjectByType<BattleController>();
            if (battle == null) return;
            typeof(BattleController).GetField("wavesTable", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(battle, new TextAsset(Waves));
        }

        [SetUp]
        public void SetUp()
        {
            _runInBackground = Application.runInBackground;
            Application.runInBackground = true;
            SceneManager.sceneLoaded -= UseWaves;
            SceneManager.sceneLoaded += UseWaves;
        }

        [TearDown]
        public void TearDown()
        {
            SceneManager.sceneLoaded -= UseWaves;
            Application.runInBackground = _runInBackground;
            Time.timeScale = 1f;
        }

        private IEnumerator EnterBoss(int stage)
        {
            yield return SceneManager.LoadSceneAsync("Game");
            _battle = Object.FindAnyObjectByType<BattleController>();
            _run = Object.FindAnyObjectByType<RunController>();
            _field = Object.FindAnyObjectByType<BattleFieldView>();
            yield return Until(() => _battle.Field != null, 10f, "戦闘が始まらない");
            _view = Object.FindAnyObjectByType<BossEntranceView>();
            while (_run.State.StageIndex < stage) _run.State.AdvanceStage();
            _battle.BeginStage(_run.State);
            yield return StageTestUtil.WaitForIntro(_battle);
            yield return Until(() => _battle.EnteringBoss != null, 5f, "ボスが出ても登場の演出が始まらない");
        }

        [UnityTest]
        [Description("FR-001〜FR-004・FR-006: 演出中は敵が動かず、帯・道・ボスが順に出て、終わると続きから動いて何も残らない。演出の絵はクリックを受けない")]
        public IEnumerator The_Battle_Stops_While_The_Boss_Enters([Values(4, 8)] int stage)
        {
            yield return EnterBoss(stage);
            var boss = _battle.EnteringBoss;
            var path = boss.Path.Id;
            var tick = _battle.Field.Tick;
            yield return null;
            var body = GameObject.Find($"Enemy {boss.Definition.Id}");
            Assert.That((body == null, _view.IsShowing, _view.IsBandVisible), Is.EqualTo((true, true, false)), "警告の間にボスか帯が見えている");
            Assert.That(_battle.EdgeFlash.Alpha, Is.GreaterThan(0f), "画面の縁が赤くならない");

            yield return Until(() => _view.IsBandVisible, 2f, "帯が出ない");
            yield return null;
            Assert.That(_field.IsPathVisible(path), Is.True, "ボスの道が灯らない");
            var band = _view.GetComponentInParent<Canvas>().GetComponentsInChildren<Image>(true)
                .Where(i => i.name.StartsWith("Boss ") || (i.transform.parent != null && i.transform.parent.name == "Boss Band")).ToArray();
            Assert.That(band.Length, Is.GreaterThanOrEqualTo(6));
            Assert.That(band.Any(i => i.raycastTarget), Is.False, "演出の絵がクリックを止める");

            yield return Until(() => _battle.BossEntranceTime >= BattlePresentationTiming.BossNotice + 0.05f, 3f, "登場まで進まない");
            yield return null;
            body = GameObject.Find($"Enemy {boss.Definition.Id}");
            Assert.That(body, Is.Not.Null, "登場でボスが現れない");
            Assert.That((body.transform.localScale.x > 1f, _view.IsBandVisible, _battle.Field.Tick), Is.EqualTo((true, false, tick)));

            yield return Until(() => _battle.EnteringBoss == null, 3f, "演出が終わらない");
            yield return new WaitForSeconds(0.6f);
            Assert.That((_battle.Field.Tick > tick, body.transform.localScale, _view.IsShowing, _battle.EdgeFlash.Alpha, _field.IsPathVisible(path)),
                Is.EqualTo((true, Vector3.one, false, 0f, false)), "演出のあとに戦闘が動かないか、表示が残る");
            Assert.That(_view.PlayCount, Is.EqualTo(1), "2回見せた");
        }

        [UnityTest]
        [Description("FR-001: 演出中もスロットを回せて味方を置ける。一時停止中は演出も止まる")]
        public IEnumerator Slot_And_Placement_Work_And_Pause_Holds_The_Entrance()
        {
            yield return EnterBoss(4);
            var cabinet = Object.FindAnyObjectByType<SlotCabinet>();
            cabinet.Wallet.Add(6);
            _run.State.Money.Add(1000);
            cabinet.ForcedHits = System.Array.Empty<SlotLineHit>();
            var spins = cabinet.SpinCount;
            cabinet.LeverRect.GetComponent<Button>().onClick.Invoke();
            Assert.That(cabinet.SpinCount, Is.EqualTo(spins + 1), "演出中にレバーが効かない");

            Assert.That(_battle.IsInputBlocked, Is.False);
            var units = _battle.Field.Units.Count;
            Assert.That(_battle.Deployment.Select("sword"), Is.EqualTo(SummonResult.Summoned));
            var map = _field.Map;
            for (var y = 0; y < map.Height && !_battle.Deployment.CanPlace(_battle.Deployment.Cursor); y++)
            for (var x = 0; x < map.Width && !_battle.Deployment.CanPlace(_battle.Deployment.Cursor); x++)
                _battle.Deployment.SetCursor(new GridPoint(x, y));
            Assert.That(_battle.Deployment.ChooseCell(), Is.True);
            _battle.Deployment.Confirm();
            Assert.That((_battle.Field.Units.Count, _battle.EnteringBoss != null), Is.EqualTo((units + 1, true)), "演出中に置けない");

            _battle.SetPaused(true);
            yield return null;
            var time = _battle.BossEntranceTime;
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.That(_battle.BossEntranceTime, Is.EqualTo(time), "一時停止中に演出が進む");
            _battle.SetPaused(false);
            yield return Until(() => _battle.EnteringBoss == null, 4f, "一時停止を解いても終わらない");
        }

        [UnityTest]
        [Description("FR-006: 演出中に揃っても、揃いのターンと演出の両方が終わるまで戦闘は動かず、そのあと動く")]
        public IEnumerator An_Align_During_The_Entrance_Keeps_The_Battle_Stopped()
        {
            yield return EnterBoss(4);
            var cabinet = Object.FindAnyObjectByType<SlotCabinet>();
            cabinet.Wallet.Add(6);
            cabinet.ForcedHits = new[] { new SlotLineHit(0, SlotSymbol.Green7) };
            var tick = _battle.Field.Tick;
            cabinet.LeverRect.GetComponent<Button>().onClick.Invoke();
            var until = Time.realtimeSinceStartup + 15f;
            while ((_battle.EnteringBoss != null || _battle.IsAlignTurn) && Time.realtimeSinceStartup < until)
            {
                Assert.That(_battle.Field.Tick, Is.EqualTo(tick), "演出か揃いのターンの間に戦闘が動いた");
                yield return null;
            }

            yield return Until(() => _battle.Field.Tick > tick, 2f, "終わっても戦闘が動かない");
        }

        [UnityTest]
        [Description("FR-007: ステージをやり直すと、もう一度見せる。3倍速でも同じ長さ")]
        public IEnumerator Retrying_Shows_It_Again_At_Any_Speed()
        {
            yield return EnterBoss(4);
            yield return Until(() => _battle.EnteringBoss == null, 4f, "1回目が終わらない");
            _run.RetryStage();
            yield return StageTestUtil.WaitForIntro(_battle);
            _battle.CycleBattleSpeed();
            _battle.CycleBattleSpeed();
            yield return Until(() => _battle.EnteringBoss != null, 5f, "やり直しで演出が出ない");
            var from = Time.realtimeSinceStartup;
            yield return Until(() => _battle.EnteringBoss == null, 4f, "2回目が終わらない");
            Assert.That((_view.PlayCount, Time.realtimeSinceStartup - from > BattlePresentationTiming.BossEntrance - 0.2f), Is.EqualTo((2, true)));
        }

        private static IEnumerator Until(System.Func<bool> condition, float seconds, string message)
        {
            var until = Time.realtimeSinceStartup + seconds;
            while (!condition() && Time.realtimeSinceStartup < until) yield return null;
            Assert.That(condition(), Is.True, message);
        }
    }
}
