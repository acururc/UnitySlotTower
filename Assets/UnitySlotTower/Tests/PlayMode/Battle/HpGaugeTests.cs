using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnitySlotTower.Battle;
using UnitySlotTower.Core.Battle;

namespace UnitySlotTower.Tests.PlayMode.Battle
{
    [Description("spec 015 FR-042: 減った HP ゲージの残りの色が、盤面のどのマスでも黒い下地に隠れず見える（2026-12-26 の不具合）")]
    public sealed class HpGaugeTests
    {
        [UnityTest]
        public IEnumerator Remaining_Hp_Is_Drawn_Over_The_Back_On_Every_Cell()
        {
            yield return SceneManager.LoadSceneAsync("Game");
            var battle = Object.FindAnyObjectByType<BattleController>();
            for (var i = 0; i < 300 && battle.Field == null; i++)
            {
                yield return null;
            }

            Assert.That(battle?.Field, Is.Not.Null, "Game シーンの戦闘が始まらない");
            yield return StageTestUtil.WaitForIntro(battle);
            var map = Object.FindAnyObjectByType<BattleFieldView>().Map;
            var sword = battle.Units.Get("sword");
            var archer = battle.Units.Get("archer");
            var placed = new List<BattleUnit>();
            for (var y = 0; y < map.Height; y++)
            {
                for (var x = 0; x < map.Width; x++)
                {
                    var cell = new GridPoint(x, y);
                    var definition = UnitPlacement.CanPlace(map, cell, sword) ? sword : UnitPlacement.CanPlace(map, cell, archer) ? archer : null;
                    if (definition != null)
                    {
                        placed.Add(battle.Field.AddUnit(definition, cell, Facing.Right));
                    }
                }
            }

            var hp = typeof(BattleUnit).GetProperty("Hp");
            foreach (var unit in placed)
            {
                hp.SetValue(unit, Mathf.Max(1, Mathf.RoundToInt(unit.MaxHp * 0.3f)));
            }

            yield return null;
            yield return null;

            var actors = Object.FindAnyObjectByType<BattleActorsView>();
            var camera = (Camera)typeof(BattleActorsView)
                .GetField("battleCamera", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(actors);
            var before = camera.targetTexture;
            var target = new RenderTexture(1440, 1440, 24);
            var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            var hidden = new List<string>();
            try
            {
                // 画面の一部だけに写すカメラなので、写す範囲と縦横比は元のまま画素の位置だけ合わせる。
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                image.Apply();
                foreach (var unit in placed)
                {
                    var fill = GameObject.Find($"Unit {unit.Definition.Id} {unit.Cell.X},{unit.Cell.Y}").transform.Find("HP Gauge/Fill");
                    var point = camera.WorldToScreenPoint(fill.position);
                    if (image.GetPixel((int)point.x, (int)point.y).maxColorComponent < 0.35f)
                    {
                        hidden.Add($"{unit.Cell.X},{unit.Cell.Y}");
                    }
                }
            }
            finally
            {
                RenderTexture.active = null;
                camera.targetTexture = before;
                Object.Destroy(image);
                Object.Destroy(target);
            }

            Assert.That(placed.Count, Is.GreaterThan(5), "置けるマスが少なすぎて確かめられない");
            Assert.That(hidden, Is.Empty, $"{placed.Count} マス中、ゲージの残りが見えないマス");
        }
    }
}
