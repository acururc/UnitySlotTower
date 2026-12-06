using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnitySlotTower.Battle;
using UnitySlotTower.Core.Battle;

namespace UnitySlotTower.Tests.PlayMode.Battle
{
    [Description("spec 021 変更5 FR-011・AC-007: 味方の体は画面の上でまっすぐ立って見え（視線に直角）、向きの印は体の前面から本当の向きを指す（spec 021 変更6）")]
    public sealed class UnitBodyTurnTests
    {
        [UnityTest]
        public IEnumerator Bodies_Stand_Upright_On_Screen_And_Nose_Keeps_The_Facing()
        {
            yield return SceneManager.LoadSceneAsync("Game");
            var battle = Object.FindAnyObjectByType<BattleController>();
            for (var i = 0; i < 300 && battle.Field == null; i++)
            {
                yield return null;
            }

            Assert.That(battle?.Field, Is.Not.Null, "Game シーンの戦闘が始まらない");
            yield return StageTestUtil.WaitForIntro(battle);
            var fieldView = Object.FindAnyObjectByType<BattleFieldView>();
            var map = fieldView.Map;
            var sword = battle.Units.Get("sword");
            var field = battle.Field;
            var placed = new List<(BattleUnit Unit, Facing Facing)>();
            var facings = (Facing[])System.Enum.GetValues(typeof(Facing));
            for (var y = 0; y < map.Height && placed.Count < facings.Length; y++)
            {
                for (var x = 0; x < map.Width && placed.Count < facings.Length; x++)
                {
                    var cell = new GridPoint(x, y);
                    if (UnitPlacement.CanPlace(map, cell, sword) && !Occupied(field, cell))
                    {
                        var facing = facings[placed.Count];
                        placed.Add((field.AddUnit(sword, cell, facing), facing));
                    }
                }
            }

            Assert.That(placed.Count, Is.EqualTo(facings.Length), "4つの向きで置けるマスが足りない");
            yield return null;
            yield return null;

            var actors = Object.FindAnyObjectByType<BattleActorsView>();
            var camera = (Camera)typeof(BattleActorsView)
                .GetField("battleCamera", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(actors);
            Assert.That(camera, Is.Not.Null, "戦闘カメラがない");
            foreach (var (unit, facing) in placed)
            {
                var root = GameObject.Find($"Unit {unit.Definition.Id} {unit.Cell.X},{unit.Cell.Y}");
                Assert.That(root, Is.Not.Null, $"{facing} の味方の表示がない");
                var body = root.transform.Find("Body");
                var nose = root.transform.Find("Nose").position - root.transform.Find("Body").position;
                nose.y = 0f;
                var facingDir = root.transform.forward;
                // 足元はマスの上（剣士は箱なので高さ＝大きさ）。体の上向きは視線に直角（真上から見えない）で、カメラの奥側へ倒れる。
                var height = body.localScale.y;
                var feet = body.position - body.up * (height * 0.5f);
                var sight = (feet - camera.transform.position).normalized;
                // 画面に写した体の縦の辺が画面の縦に揃う（傾いて見えない）。
                var screenFeet = camera.WorldToScreenPoint(feet);
                var screenHead = camera.WorldToScreenPoint(feet + body.up * height);
                var lean = Mathf.Atan2(Mathf.Abs(screenHead.x - screenFeet.x), screenHead.y - screenFeet.y) * Mathf.Rad2Deg;
                Assert.That((Vector3.Distance(feet, root.transform.position) < 0.01f, Mathf.Abs(Vector3.Dot(body.up, sight)) < 0.02f,
                        Vector3.Dot(body.up, fieldView.transform.forward) > 0.3f, lean < 1f, Vector3.Angle(nose, facingDir) < 5f),
                    Is.EqualTo((true, true, true, true, true)),
                    $"{facing}: 足元がずれる・上から見える（視線と直角でない）・奥へ倒れない・画面で {lean:0.0}°傾く、または向きの印が本当の向きを指さない");
            }
        }

        private static bool Occupied(Battlefield field, GridPoint cell)
        {
            foreach (var unit in field.Units)
            {
                if (unit.Cell.Equals(cell))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
