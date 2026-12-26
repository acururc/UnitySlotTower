using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnitySlotTower.Battle;
using UnitySlotTower.Core.Battle;

namespace UnitySlotTower.Tests.PlayMode.Battle
{
    [Description("spec 040 AC-004: 敵は画面の外から歩いてきて、出現の瞬間に出口のマスへ着く。着く前は戦闘にいない")]
    public sealed class EnemyEntranceTests
    {
        private bool _runInBackground;
        private BattleController _battle;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _runInBackground = Application.runInBackground;
            Application.runInBackground = true;
            SceneManager.sceneLoaded += StageTestUtil.UseShortWaves;
            try
            {
                yield return SceneManager.LoadSceneAsync("Game");
            }
            finally
            {
                SceneManager.sceneLoaded -= StageTestUtil.UseShortWaves;
            }

            _battle = Object.FindAnyObjectByType<BattleController>();
            for (var i = 0; i < 60 && _battle.Run == null; i++) yield return null;
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            Application.runInBackground = _runInBackground;
        }

        [UnityTest]
        public IEnumerator Enemies_Walk_In_From_Off_Screen_And_Reach_The_Exit_When_They_Spawn()
        {
            var actors = Object.FindAnyObjectByType<BattleActorsView>();
            var view = Object.FindAnyObjectByType<BattleFieldView>();
            var limit = Time.realtimeSinceStartup + 10f;
            while (actors.WalkerCount == 0 && Time.realtimeSinceStartup < limit) yield return null;
            Assert.That((actors.WalkerCount, _battle.IsInIntro, _battle.Field.Enemies.Count), Is.EqualTo((1, true, 0)),
                "開始の演出のうちに外から歩き始めない・もう戦闘にいる");

            var path = view.Map.FindPath("first_g1");
            Assert.That(actors.NearestWalkerCells, Is.EqualTo(view.EntryCells(path)).Within(0.3f), "画面の外から始まらない");
            var last = actors.NearestWalkerCells;
            while (_battle.Field.Enemies.Count == 0 && Time.realtimeSinceStartup < limit)
            {
                Assert.That(actors.NearestWalkerCells, Is.LessThanOrEqualTo(last + 0.001f), "後ろへ戻る");
                last = actors.NearestWalkerCells;
                yield return null;
            }

            yield return null;
            Assert.That((_battle.Field.Enemies.Count, actors.WalkerCount), Is.EqualTo((1, 0)), "出現した後も外の写しが残る・出現しない");
            Assert.That(last, Is.LessThan(0.35f), "出口に着く前に消えて跳ぶ");
            Assert.That(_battle.Field.Enemies[0].Hp, Is.EqualTo(_battle.Field.Enemies[0].MaxHp));
        }
    }
}
