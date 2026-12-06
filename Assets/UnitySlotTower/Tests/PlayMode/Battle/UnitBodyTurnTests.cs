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
    [Description("spec 021 変更4 FR-011・AC-007: 味方の体は本当の向きのまま横の軸でカメラ側へ倒し、向きの印は本当の向きを指す")]
    public sealed class UnitBodyTurnTests
    {
        [UnityTest]
        public IEnumerator Bodies_Tilt_Toward_The_Camera_And_Nose_Keeps_The_Facing()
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

            var toCamera = -fieldView.transform.forward;
            var right = fieldView.transform.right;
            foreach (var (unit, facing) in placed)
            {
                var root = GameObject.Find($"Unit {unit.Definition.Id} {unit.Cell.X},{unit.Cell.Y}");
                Assert.That(root, Is.Not.Null, $"{facing} の味方の表示がない");
                var body = root.transform.Find("Body");
                var nose = root.transform.Find("Nose").position - root.transform.position;
                nose.y = 0f;
                var facingDir = root.transform.forward;
                // 縦の軸では回さない: 体の前を床へ写すと本当の向き。上は横の軸でカメラ側へ約30°倒れる。足元はマスの上（剣士は箱なので高さ＝大きさ）。
                var flatForward = Vector3.ProjectOnPlane(body.forward, Vector3.up);
                var feet = body.position - body.up * (body.localScale.y * 0.5f);
                Assert.That((Mathf.Round(Vector3.Angle(body.up, Vector3.up)), Vector3.Dot(body.up, toCamera) > 0.4f,
                        Mathf.Abs(Vector3.Dot(body.up, right)) < 0.01f, Vector3.Angle(flatForward, facingDir) < 1f,
                        Vector3.Distance(feet, root.transform.position) < 0.01f, Vector3.Angle(nose, facingDir) < 1f),
                    Is.EqualTo((30f, true, true, true, true, true)),
                    $"{facing}: 体が横の軸でカメラ側へ約30°倒れていない・縦の軸で回っている・足元がずれる、または向きの印が本当の向きを指さない");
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
