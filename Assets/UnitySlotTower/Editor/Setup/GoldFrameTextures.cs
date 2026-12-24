using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace UnitySlotTower.Editor.Setup
{
    /// <summary>
    /// spec 021 変更7（D-20、FR-012）: 戦闘モニターの黄金の縁の絵を描いて PNG の Sprite にする。
    /// 割れた金色の結晶が積み重なる帯（横につなげて繰り返せる、下が画面の端。台は無い、spec 031 FR-014）、
    /// 8本の光のきらめき。外部の素材は使わない。毎回同じ絵になる（後で素材に差し替えてよい）。
    /// </summary>
    internal static class GoldFrameTextures
    {
        private const string Folder = "Assets/UnitySlotTower/Art/VFX/GoldFrame";
        private const int StripWidth = 4096;
        private const int StripHeight = 160;
        private const int GlintSize = 128;

        // 暗い割れ目 → 琥珀 → 金 → 白い光。
        private static readonly Color[] Ramp =
        {
            new Color(0.16f, 0.07f, 0.01f), new Color(0.56f, 0.28f, 0.03f), new Color(0.96f, 0.63f, 0.08f),
            new Color(1f, 0.87f, 0.36f), new Color(1f, 0.99f, 0.88f),
        };

        private static readonly float[] RampAt = { 0f, 0.2f, 0.42f, 0.72f, 1f };

        /// <summary>縁の絵だけを描き直す（シーンは触らない）。</summary>
        [MenuItem("Tools/UnitySlotTower/Setup/Redraw Gold Frame (spec 031)")]
        private static void Redraw()
        {
            CrystalStrip();
            InnerCorner();
            OuterCorner();
        }

        // 結晶の1つの面: 中心からの距離 Distance の平面。Level は面の明るさ、Slope は面の中の明るさの傾き。
        private struct Facet
        {
            public Vector3 Normal;
            public float Distance;
            public float Level;
            public Vector2 Slope;
        }

        // 割れた結晶1個。形は1個ずつ違う（同じ形の使い回し・拡大・回転はしない、spec 031 FR-014）。
        private sealed class Gem
        {
            public Vector3 Center;
            public float Reach;
            public float Tone;
            public Facet[] Facets;
        }

        /// <summary>結晶の帯（4096×160、横に繰り返す。縁の8本の線は別々の場所を使う、CoinFountainEffect.StripStarts）。
        /// 形の違う割れた結晶を、量の多い所と少ない所をつけて積む。</summary>
        internal static Sprite CrystalStrip()
        {
            var random = new System.Random(7031);
            var amount = Wave(random, 70f, 330f);
            var gems = new List<Gem>();
            // 土台: 細かい破片を量の波の高さまで積む。
            for (var x = 0f; x < StripWidth; x += Range(random, 9f, 24f))
            {
                var top = 16f + At(amount, x) * 66f;
                for (var y = Range(random, -6f, 12f); y < top; y += Range(random, 18f, 42f))
                {
                    gems.Add(NewGem(random, x + Range(random, -10f, 10f), y, Range(random, -30f, 10f) - y * 0.12f, Range(random, 17f, 34f), Range(random, 0.7f, 1.05f)));
                }
            }

            // 中くらいの結晶、まばらな大きい結晶、手前の小さい破片。
            for (var x = 0f; x < StripWidth; x += Range(random, 20f, 75f))
            {
                gems.Add(NewGem(random, x, Range(random, 0f, 18f + At(amount, x) * 78f), Range(random, 0f, 26f), Range(random, 26f, 46f), Range(random, 0.8f, 1.1f)));
            }

            for (var x = Range(random, 0f, 120f); x < StripWidth; x += 40f + 330f * Mathf.Pow((float)random.NextDouble(), 1.6f))
            {
                gems.Add(NewGem(random, x, Range(random, 2f, 18f + At(amount, x) * 62f), Range(random, 10f, 34f), Range(random, 42f, 62f), Range(random, 0.95f, 1.15f)));
            }

            for (var x = 0f; x < StripWidth; x += Range(random, 20f, 90f))
            {
                gems.Add(NewGem(random, x, Range(random, 0f, 14f + At(amount, x) * 70f), Range(random, 20f, 40f), Range(random, 10f, 20f), Range(random, 1f, 1.35f)));
            }

            // 近くの結晶だけを調べる（64px ごとの組）。
            const int Cell = 64;
            var near = new List<Gem>[StripWidth / Cell];
            for (var i = 0; i < near.Length; i++)
            {
                var center = (i + 0.5f) * Cell;
                near[i] = gems.FindAll(gem => Mathf.Abs(Around(gem.Center.x - center)) < gem.Reach + Cell * 0.5f);
            }

            return Build("Gold Crystal Strip", StripWidth, StripHeight, TextureWrapMode.Repeat, (x, y) => Paint(near[Mathf.Clamp((int)(x / Cell), 0, near.Length - 1)], x, y));
        }

        // 帯の横のつながりを考えた差（帯の両端は隣り合う）。
        private static float Around(float dx) => dx - StripWidth * Mathf.Round(dx / StripWidth);

        // 不ぞろいな間隔の点を通るなめらかな波（0〜1、帯の両端がつながる）。
        private static List<Vector2> Wave(System.Random random, float minGap, float maxGap)
        {
            var points = new List<Vector2>();
            for (var x = 0f; x < StripWidth - minGap; x += Range(random, minGap, maxGap))
            {
                points.Add(new Vector2(x, (float)random.NextDouble()));
            }

            points.Add(new Vector2(StripWidth, points[0].y));
            return points;
        }

        private static float At(List<Vector2> wave, float x)
        {
            for (var i = 1; i < wave.Count; i++)
            {
                if (x <= wave[i].x)
                {
                    return Mathf.SmoothStep(wave[i - 1].y, wave[i].y, Mathf.InverseLerp(wave[i - 1].x, wave[i].x, x));
                }
            }

            return wave[0].y;
        }

        /// <summary>内角（160×160、変更9）: 左下が角。下の辺と左の辺に沿って積もり、角の近くほど厚い。</summary>
        internal static Sprite InnerCorner() => Corner("Gold Crystal Corner Inner", 919, (x, y) =>
            Mathf.Min(x, y) < 38f + 38f * Mathf.PerlinNoise(x * 0.03f + 3f, y * 0.03f) + 30f * Mathf.Clamp01(1f - (x + y) / 160f));

        /// <summary>外角（160×160、変更9）: 左下が角の点。角の点を中心に丸く積もる。</summary>
        internal static Sprite OuterCorner() => Corner("Gold Crystal Corner Outer", 4242, (x, y) =>
            new Vector2(x, y).magnitude < 66f + 40f * Mathf.PerlinNoise(x * 0.04f, y * 0.04f + 7f));

        // 角の絵: inside の範囲に結晶を積む。
        private static Sprite Corner(string name, int seed, Func<float, float, bool> inside)
        {
            var random = new System.Random(seed);
            var gems = new List<Gem>();
            for (var i = 0; i < 260; i++)
            {
                var x = Range(random, -8f, StripHeight + 8f);
                var y = Range(random, -8f, StripHeight + 8f);
                if (inside(Mathf.Max(0f, x), Mathf.Max(0f, y)))
                {
                    var small = i % 4 != 0;
                    gems.Add(NewGem(random, x, y, Range(random, -30f, small ? 14f : 28f), small ? Range(random, 16f, 33f) : Range(random, 28f, 52f), Range(random, 0.72f, 1.1f)));
                }
            }

            return Build(name, StripHeight, StripHeight, TextureWrapMode.Clamp, (x, y) => Paint(gems, x, y, false));
        }

        // ばらばらの向きの平面 6〜10枚で切り出した立体。細長さと向きも1個ずつ違う。
        private static Gem NewGem(System.Random random, float x, float y, float z, float size, float tone)
        {
            var stretch = new Vector3(Range(random, 0.5f, 0.95f), Range(random, 0.9f, 1.75f), Range(random, 0.55f, 1f));
            var turn = Range(random, 0f, Mathf.PI * 2f);
            var cos = Mathf.Cos(turn);
            var sin = Mathf.Sin(turn);
            var facets = new Facet[random.Next(6, 11)];
            for (var i = 0; i < facets.Length; i++)
            {
                // 球の上にほぼ均等に散らした向きを、ずらして使う（立体が必ず閉じる）。
                var up = Mathf.Clamp(1f - 2f * (i + 0.5f) / facets.Length + Range(random, -0.18f, 0.18f), -0.98f, 0.98f);
                var ring = Mathf.Sqrt(1f - up * up);
                var angle = i * 2.39996f + Range(random, -0.55f, 0.55f);
                var u = ring * Mathf.Cos(angle) / stretch.x;
                var v = ring * Mathf.Sin(angle) / stretch.y;
                var raw = new Vector3(u * cos - v * sin, u * sin + v * cos, up / stretch.z);
                var normal = raw.normalized;
                facets[i] = new Facet
                {
                    Normal = normal,
                    Distance = size * Range(random, 0.42f, 0.95f) / raw.magnitude,
                    Level = Mathf.Min(size > 38f ? 1f : 1.6f, FacetLevel(random, Mathf.Max(0f, Vector3.Dot(normal, new Vector3(-0.45f, 0.6f, 0.66f))))), // 大きい面は真っ白に飛ばさない
                    Slope = new Vector2(Range(random, -1f, 1f), Range(random, -1f, 1f)),
                };
            }

            return new Gem { Center = new Vector3(x, y, z), Reach = size * 2.1f, Tone = tone, Facets = facets };
        }

        // 面の明るさ: 左上からの光に、真っ暗な面と白く光る面をまぜる（宝石の照り返し）。
        private static float FacetLevel(System.Random random, float lit)
        {
            var pick = random.NextDouble();
            return pick < 0.21d ? Range(random, 0.02f, 0.16f)
                : pick > 0.83d ? Range(random, 1.05f, 1.5f)
                : 0.2f + 0.5f * lit * lit + 0.55f * (float)(random.NextDouble() * random.NextDouble());
        }

        // 点 (x, y) で一番手前の結晶の色。
        private static Color Paint(List<Gem> gems, float x, float y, bool wrap = true)
        {
            var nearest = float.MinValue;
            var color = Color.clear;
            foreach (var gem in gems)
            {
                var dx = x - gem.Center.x;
                if (wrap)
                {
                    dx = Around(dx);
                }

                var dy = y - gem.Center.y;
                if (dx * dx + dy * dy > gem.Reach * gem.Reach)
                {
                    continue;
                }

                // 手前を向く面のうち一番奥が見える面、奥を向く面のうち一番手前が裏の面。
                float front = float.MaxValue, second = float.MaxValue, behind = float.MinValue;
                int frontFace = -1, backFace = -1;
                for (var i = 0; i < gem.Facets.Length; i++)
                {
                    ref readonly var facet = ref gem.Facets[i];
                    var z = (facet.Distance - facet.Normal.x * dx - facet.Normal.y * dy) / facet.Normal.z;
                    if (facet.Normal.z <= 0f)
                    {
                        if (z > behind)
                        {
                            behind = z;
                            backFace = i;
                        }
                    }
                    else if (z < front)
                    {
                        second = front;
                        front = z;
                        frontFace = i;
                    }
                    else if (z < second)
                    {
                        second = z;
                    }
                }

                var depth = gem.Center.z + front;
                if (frontFace < 0 || front <= behind || depth <= nearest)
                {
                    continue;
                }

                nearest = depth;
                ref readonly var face = ref gem.Facets[frontFace];
                var inner = backFace < 0 ? face.Level : gem.Facets[backFace].Level;
                // 面の明るさ + 奥の面の透け + 面の中のむら。奥の結晶ほど暗い。
                var level = face.Level * 0.74f + Mathf.Min(1f, inner) * 0.26f + (face.Slope.x * dx + face.Slope.y * dy) / gem.Reach * 0.42f;
                level *= gem.Tone * (0.62f + 0.38f * Mathf.Clamp01((depth + 34f) / 60f));
                var edge = second - front;
                if (edge < 1.6f)
                {
                    level += 0.3f * (1f - edge / 1.6f) * gem.Tone;
                }

                var rim = front - behind;
                if (rim < 2.2f)
                {
                    level *= 0.45f + 0.25f * rim;
                }

                color = Gold(level);
            }

            return color;
        }

        /// <summary>きらめき（128×128）。縦横の長い光と斜めの短い光、真ん中の丸い光。</summary>
        internal static Sprite Glint() => Build("Gold Glint", GlintSize, GlintSize, TextureWrapMode.Clamp, (px, py) =>
        {
            var x = px / GlintSize * 2f - 1f;
            var y = py / GlintSize * 2f - 1f;
            var a = Mathf.Max(Ray(x, y, 1f, 0.07f), Ray(y, x, 1f, 0.07f));
            var d1 = (x + y) * 0.7071f;
            var d2 = (x - y) * 0.7071f;
            a = Mathf.Max(a, Mathf.Max(Ray(d1, d2, 0.5f, 0.05f), Ray(d2, d1, 0.5f, 0.05f)) * 0.8f);
            a = Mathf.Max(a, Mathf.Exp(-(x * x + y * y) * 30f));
            return new Color(1f, 0.97f, 0.86f, Mathf.Clamp01(a));
        });

        // 長さ length、根元の太さ width の、先へ細くなる光の筋（u 方向）。
        private static float Ray(float u, float v, float length, float width)
        {
            var t = Mathf.Abs(u) / length;
            if (t >= 1f)
            {
                return 0f;
            }

            var half = width * (1f - t);
            return Mathf.Clamp01(1f - Mathf.Abs(v) / Mathf.Max(0.001f, half)) * (1f - t);
        }

        private static float Range(System.Random random, float min, float max) => min + (float)random.NextDouble() * (max - min);

        private static Color Gold(float level)
        {
            level = Mathf.Clamp01(level);
            var i = 1;
            while (i < Ramp.Length - 1 && level > RampAt[i])
            {
                i++;
            }

            return Color.Lerp(Ramp[i - 1], Ramp[i], Mathf.InverseLerp(RampAt[i - 1], RampAt[i], level));
        }

        // ピクセル座標（左下 0、ピクセルの中心が +0.5）で塗る。1ピクセルを4点で取って縁をなめらかにする。
        private static Sprite Build(string name, int width, int height, TextureWrapMode wrap, Func<float, float, Color> paint)
        {
            var path = $"{Folder}/{name}.png";
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            var pixels = new Color[width * height];
            for (var py = 0; py < height; py++)
            {
                for (var px = 0; px < width; px++)
                {
                    var sum = Vector4.zero;
                    for (var s = 0; s < 4; s++)
                    {
                        var c = paint(px + 0.25f + 0.5f * (s & 1), py + 0.25f + 0.5f * (s >> 1));
                        sum += new Vector4(c.r * c.a, c.g * c.a, c.b * c.a, c.a);
                    }

                    sum *= 0.25f;
                    pixels[py * width + px] = sum.w > 0f ? new Color(sum.x / sum.w, sum.y / sum.w, sum.z / sum.w, sum.w) : Color.clear;
                }
            }

            texture.SetPixels(pixels);
            texture.Apply(false);
            Directory.CreateDirectory(Folder);
            File.WriteAllBytes(path, texture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(texture);

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = true;
            importer.wrapMode = wrap;
            // 繰り返すのは横だけ。縦も繰り返すと、根元の金色が帯の上端に線としてにじむ。
            importer.wrapModeV = TextureWrapMode.Clamp;
            // 画面では絵の半分以下の大きさで描くので、縮小のざらつきを防ぐ。
            importer.mipmapEnabled = true;
            importer.maxTextureSize = Mathf.Max(width, height);
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
    }
}
