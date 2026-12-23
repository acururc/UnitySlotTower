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
        private const int StripWidth = 512;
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

        /// <summary>結晶の帯（512×160、横に繰り返す）。奥の高い結晶・手前の低い結晶・根元を埋める小さい結晶の順に重ねる。</summary>
        internal static Sprite CrystalStrip()
        {
            var random = new System.Random(2112);
            var shards = new List<Shard>();
            AddShards(shards, random, 10, new Vector2(100f, 158f), new Vector2(50f, 76f), 0.3f, 0.72f);
            AddShards(shards, random, 9, new Vector2(62f, 112f), new Vector2(40f, 62f), 0.4f, 1f);
            AddShards(shards, random, 16, new Vector2(32f, 58f), new Vector2(46f, 58f), 0.25f, 0.9f);
            return Build("Gold Crystal Strip", StripWidth, StripHeight, TextureWrapMode.Repeat, (x, y) =>
            {
                return Shards(shards, x, y);
            });
        }

        /// <summary>
        /// 内角（160×160、変更9）: 左下が角。結晶は下の辺から上へ、左の辺から右へ、角から斜めに伸びる。
        ///対角線で左右対称（回すだけで4つの向きに使える）。
        /// </summary>
        internal static Sprite InnerCorner()
        {
            var random = new System.Random(919);
            var shards = new List<Shard>();
            AddCornerShard(shards, Root, Root, Mathf.PI * 0.25f, 170f, 76f, 0.8f);
            for (var i = 0; i < 4; i++)
            {
                var x = 22f + i * 40f + Range(random, -8f, 8f);
                var lean = Range(random, -0.3f, 0.15f);
                var height = Range(random, 75f, 140f);
                var width = Range(random, 46f, 66f);
                var shade = Range(random, 0.6f, 1f);
                AddCornerShard(shards, x, Root, lean, height, width, shade);
                AddCornerShard(shards, Root, x, Mathf.PI * 0.5f - lean, height, width, shade);
            }

            for (var i = 0; i < 5; i++)
            {
                AddCornerShard(shards, 18f + i * 34f, Root, 0f, 46f, 52f, 0.9f);
                AddCornerShard(shards, Root, 18f + i * 34f, Mathf.PI * 0.5f, 46f, 52f, 0.9f);
            }

            AddCornerShard(shards, Root, Root, Mathf.PI * 0.25f, 105f, 58f, 1.05f);
            return Build("Gold Crystal Corner Inner", StripHeight, StripHeight, TextureWrapMode.Clamp, (x, y) =>
            {
                return Shards(shards, x, y);
            });
        }

        /// <summary>
        /// 外角（160×160、変更9）: 左下が角の点。結晶は角の点から扇に広がる。対角線で左右対称。
        /// </summary>
        internal static Sprite OuterCorner()
        {
            var random = new System.Random(4242);
            var shards = new List<Shard>();
            const int Pairs = 3;
            for (var i = 0; i < Pairs; i++)
            {
                var angle = Mathf.Lerp(0f, Mathf.PI * 0.25f, (i + Range(random, 0.2f, 0.8f)) / Pairs);
                var height = Range(random, 100f, 145f);
                var width = Range(random, 40f, 58f);
                var shade = Range(random, 0.6f, 1f);
                AddCornerShard(shards, 0f, 0f, angle, height, width, shade);
                AddCornerShard(shards, 0f, 0f, Mathf.PI * 0.5f - angle, height, width, shade);
            }

            AddCornerShard(shards, 0f, 0f, Mathf.PI * 0.25f, 152f, 62f, 1.05f);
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

        private static void AddShards(List<Shard> shards, System.Random random, int count, Vector2 height, Vector2 width, float lean, float shade)
        {
            for (var i = 0; i < count; i++)
            {
                var angle = Range(random, -lean, lean);
                shards.Add(new Shard
                {
                    X = (i + Range(random, 0f, 1f)) * StripWidth / count,
                    Y = Root,
                    Height = Range(random, height.x, height.y),
                    Width = Range(random, width.x, width.y),
                    Sin = Mathf.Sin(angle),
                    Cos = Mathf.Cos(angle),
                    Shade = shade * Range(random, 0.85f, 1.1f),
                });
            }
        }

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
            importer.mipmapEnabled = false;
            importer.maxTextureSize = Mathf.Max(width, height);
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
    }
}
