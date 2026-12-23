using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace UnitySlotTower.Editor.Setup
{
    /// <summary>
    /// spec 021 変更7（D-20、FR-012）: 戦闘モニターの黄金の縁の絵を描いて PNG の Sprite にする。
    /// 金色の結晶の塊が並ぶ帯（横につなげて繰り返せる、下が外側の結晶の根元、上が内側へとがる結晶の先。台は無く画面の端から直接生える、spec 031 FR-014）、
    /// 8本の光のきらめき。外部の素材は使わない。毎回同じ絵になる（後で素材に差し替えてよい）。
    /// </summary>
    internal static class GoldFrameTextures
    {
        private const string Folder = "Assets/UnitySlotTower/Art/VFX/GoldFrame";
        private const int StripWidth = 4096;
        private const int StripHeight = 160;
        private const float Root = -10f;
        private const int GlintSize = 128;

        private static readonly Color GoldDark = new Color(0.42f, 0.23f, 0.04f);
        private static readonly Color GoldMid = new Color(0.95f, 0.68f, 0.18f);
        private static readonly Color GoldBright = new Color(1f, 0.93f, 0.6f);
        private static readonly Color GoldLine = new Color(0.28f, 0.14f, 0.02f);
        private static readonly Color GoldRidge = new Color(1f, 0.97f, 0.82f);

        /// <summary>縁の絵だけを描き直す（シーンは触らない）。</summary>
        [MenuItem("Tools/UnitySlotTower/Setup/Redraw Gold Frame (spec 031)")]
        private static void Redraw()
        {
            CrystalStrip();
            InnerCorner();
            OuterCorner();
        }

        private struct Shard
        {
            public float X;
            public float Y;
            public float Height;
            public float Width;
            public float Sin;
            public float Cos;
            public float Shade;
        }

        /// <summary>結晶の帯（4096×160、横に繰り返す。縁の8本の線は別々の場所を使う、CoinFountainEffect.StripStarts）。
        /// 規則的に見えないよう（spec 031 FR-014）、量の多い所と少ない所の波をつけ、傾き・大きさ・間隔をばらばらにする。
        /// 帯の上端まで届くのは一部の大きい結晶だけ。</summary>
        internal static Sprite CrystalStrip()
        {
            var random = new System.Random(7031);
            var amount = Wave(random, 90f, 420f);
            var lean = Wave(random, 140f, 380f);
            var shards = new List<Shard>();
            // 奥: 根元を埋める、向きのばらばらな小さい結晶。高さは量の波に沿って上下する。
            for (var x = 0f; x < StripWidth; x += Range(random, 7f, 30f))
            {
                var mass = Mathf.Lerp(34f, 104f, At(amount, x));
                AddShard(shards, x, Range(random, -0.95f, 0.95f), mass * Range(random, 0.5f, 1f), Range(random, 14f, 56f), Range(random, 0.5f, 0.85f));
            }

            // 中: 量の多い所にだけ集まる。近くの結晶は同じ側へ傾きやすい。
            for (var x = 0f; x < StripWidth; x += Range(random, 10f, 80f))
            {
                var here = At(amount, x);
                if (random.NextDouble() > here + 0.1f)
                {
                    continue;
                }

                var angle = (At(lean, x) - 0.5f) * 1.7f + Range(random, -0.45f, 0.45f);
                AddShard(shards, x, angle, Range(random, 50f, 120f) * (0.55f + here * 0.6f), Range(random, 18f, 58f), Range(random, 0.65f, 1.05f));
            }

            // 大: 間隔は寄り添うものから大きく空くものまで。太く短いもの・細く長いもの・斜めに倒れたものが混ざる。
            for (var x = Range(random, 0f, 150f); x < StripWidth - 30f; x += 34f + 400f * Mathf.Pow((float)random.NextDouble(), 1.8f))
            {
                var angle = Mathf.Clamp((At(lean, x) - 0.5f) * 1.8f + Range(random, -0.55f, 0.55f), -1.05f, 1.05f);
                var height = Mathf.Min(Range(random, 78f, 215f), 164f / Mathf.Cos(angle));
                AddShard(shards, x, angle, height, Range(random, 30f, 60f) + height * Range(random, 0f, 0.28f), Range(random, 0.85f, 1.12f));
            }

            // 手前: かけら。数個ずつかたまって落ちている。
            for (var x = 0f; x < StripWidth; x += Range(random, 40f, 260f))
            {
                for (var i = random.Next(1, 5); i > 0; i--)
                {
                    AddShard(shards, x + Range(random, -34f, 34f), Range(random, -1.1f, 1.1f), Range(random, 22f, 58f), Range(random, 12f, 38f), Range(random, 0.8f, 1.12f));
                }
            }

            // 近くの結晶だけを調べる（64px ごとの組）。
            const int Cell = 64;
            const float Reach = 260f;
            var near = new List<Shard>[StripWidth / Cell];
            for (var i = 0; i < near.Length; i++)
            {
                var center = (i + 0.5f) * Cell;
                near[i] = shards.FindAll(shard => Mathf.Abs(Mathf.DeltaAngle(0f, (shard.X - center) / StripWidth * 360f)) / 360f * StripWidth < Reach);
            }

            return Build("Gold Crystal Strip", StripWidth, StripHeight, TextureWrapMode.Repeat, (x, y) => Shards(near[Mathf.Clamp((int)(x / Cell), 0, near.Length - 1)], x, y));
        }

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

        /// <summary>
        /// 内角（160×160、変更9）: 左下が角。結晶は下の辺から上へ、左の辺から右へ、角から斜めに伸びる。
        /// 2つの辺で本数・向き・大きさを変える（spec 031 FR-014）。
        /// </summary>
        internal static Sprite InnerCorner()
        {
            var random = new System.Random(919);
            var shards = new List<Shard>();
            for (var side = 0; side < 2; side++)
            {
                for (var x = Range(random, 0f, 14f); x < 170f; x += Range(random, 10f, 44f))
                {
                    var angle = Range(random, -0.75f, 0.75f);
                    var height = 34f + 105f * Mathf.Pow((float)random.NextDouble(), 1.7f);
                    var width = Range(random, 18f, 54f);
                    var shade = Range(random, 0.55f, 1.05f);
                    if (side == 0)
                    {
                        AddCornerShard(shards, x, Root, angle, height, width, shade);
                    }
                    else
                    {
                        AddCornerShard(shards, Root, x, Mathf.PI * 0.5f - angle, height, width, shade);
                    }
                }
            }

            AddCornerShard(shards, Root, Root, 1.02f, 150f, 58f, 0.85f);
            AddCornerShard(shards, Root + 6f, Root, 0.5f, 186f, 74f, 1.05f);
            AddCornerShard(shards, Root, Root + 4f, 0.86f, 84f, 48f, 0.95f);
            return Build("Gold Crystal Corner Inner", StripHeight, StripHeight, TextureWrapMode.Clamp, (x, y) =>
            {
                return Shards(shards, x, y);
            });
        }

        /// <summary>
        /// 外角（160×160、変更9）: 左下が角の点。結晶は角の点から扇に、不ぞろいな長さで広がる。
        /// </summary>
        internal static Sprite OuterCorner()
        {
            var random = new System.Random(4242);
            var shards = new List<Shard>();
            for (var angle = 0.04f; angle < Mathf.PI * 0.5f; angle += Range(random, 0.14f, 0.38f))
            {
                AddCornerShard(shards, 0f, 0f, angle, Range(random, 52f, 118f), Range(random, 22f, 50f), Range(random, 0.6f, 0.95f));
            }

            AddCornerShard(shards, 0f, 0f, 0.98f, 104f, 46f, 0.95f);
            AddCornerShard(shards, 0f, 0f, 0.42f, 150f, 58f, 1.05f);
            return Build("Gold Crystal Corner Outer", StripHeight, StripHeight, TextureWrapMode.Clamp, (x, y) =>
            {
                return Shards(shards, x, y);
            });
        }

        // 結晶1本（根元 (x, y)、向きは上から右へ angle）。
        private static void AddCornerShard(List<Shard> shards, float x, float y, float angle, float height, float width, float shade) => shards.Add(new Shard
        {
            X = x,
            Y = y,
            Height = height,
            Width = width,
            Sin = Mathf.Sin(angle),
            Cos = Mathf.Cos(angle),
            Shade = shade,
        });

        // 手前（後に足したもの）から順に、最初に当たった結晶の色。
        private static Color Shards(List<Shard> shards, float x, float y)
        {
            for (var i = shards.Count - 1; i >= 0; i--)
            {
                if (ShardColor(shards[i], x, y, out var color))
                {
                    return color;
                }
            }

            return Color.clear;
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

        private static void AddShard(List<Shard> shards, float x, float angle, float height, float width, float shade) =>
            AddCornerShard(shards, x, Root, angle, height, width, shade);

        private static float Range(System.Random random, float min, float max) => min + (float)random.NextDouble() * (max - min);

        // 結晶1本: 六角柱（左・正面・右の3面）の先が2面でとがる。左上からの光。
        private static bool ShardColor(in Shard shard, float x, float y, out Color color)
        {
            color = Color.clear;
            var dx = x - shard.X;
            dx -= StripWidth * Mathf.Round(dx / StripWidth);
            var dy = y - shard.Y;
            var t = dx * shard.Sin + dy * shard.Cos;
            var u = dx * shard.Cos - dy * shard.Sin;
            if (t < 0f || t > shard.Height)
            {
                return false;
            }

            var shoulder = shard.Height * 0.72f;
            var half = shard.Width * 0.5f * (t < shoulder ? 1f : (shard.Height - t) / (shard.Height - shoulder));
            if (Mathf.Abs(u) > half)
            {
                return false;
            }

            var third = shard.Width / 6f;
            float bright;
            float ridge;
            if (t < shoulder)
            {
                bright = u < -third ? 0.9f : u > third ? 0.5f : 1.15f;
                ridge = Mathf.Min(Mathf.Abs(u + third), Mathf.Abs(u - third));
            }
            else
            {
                bright = u < 0f ? 1.35f : 0.7f;
                ridge = Mathf.Min(Mathf.Abs(u), Mathf.Abs(t - shoulder));
            }

            color = Gold(Mathf.Clamp01((0.2f + 0.8f * t / shard.Height) * bright * shard.Shade));
            if (ridge < 1f)
            {
                color = Color.Lerp(color, GoldRidge, 0.55f * (1f - ridge));
            }

            if (half - Mathf.Abs(u) < 1.3f)
            {
                color = Color.Lerp(color, GoldLine, 0.75f);
            }

            if (t < shoulder && Mathf.Abs(u) < third)
            {
                // 正面の光沢: 中ほどの縦長のぼかした光。
                var s = (t - shard.Height * 0.45f) / (shard.Height * 0.15f);
                color = Color.Lerp(color, Color.white, Mathf.Exp(-s * s) * 0.55f * shard.Shade);
            }

            color.a = 1f;
            return true;
        }

        private static Color Gold(float level) => level < 0.5f
            ? Color.Lerp(GoldDark, GoldMid, level * 2f)
            : Color.Lerp(GoldMid, GoldBright, (level - 0.5f) * 2f);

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
            importer.mipmapEnabled = false;
            importer.maxTextureSize = Mathf.Max(width, height);
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
    }
}
