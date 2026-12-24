using UnityEngine;
using UnityEngine.UI;

namespace UnitySlotTower.Ui
{
    /// <summary>
    /// 光る線の枠（spec 026 D4、形は spec 032 FR-004）。左上と右下の角を切った板の内側の地（color）、縁の線（lineColor）、
    /// 線の外と内へぼけて消える光を1枚で描く。外の光は RectTransform の外へはみ出す。
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class NeonFrame : MaskableGraphic
    {
        // 縁の階段状のぎざぎざを消す、透明へのぼかしの幅。
        private const float Feather = 1.6f;
        private const float GlossPortion = 0.42f;

        [Tooltip("左上と右下の角を斜めに切る大きさ（px）。")]
        [SerializeField] private float radius = 28f;
        [Tooltip("切る角。")]
        [SerializeField] private UiPanel.Corners corners = UiPanel.Corners.TopLeft | UiPanel.Corners.BottomRight;
        [Tooltip("四隅を内側へ寄せる幅（px、左上・右上・右下・左下）。斜めのランプや台形の枠に使う。")]
        [SerializeField] private Vector4 lean;
        [Tooltip("地の下端の色（color に掛ける）。上端は color のまま。")]
        [SerializeField] private Color bottomShade = Color.white;
        [Tooltip("地の上の部分に重ねる白い照りの濃さ。")]
        [SerializeField, Range(0f, 1f)] private float gloss;
        [SerializeField] private float lineWidth = 6f;
        [SerializeField] private Color lineColor = new Color(0.373f, 0.816f, 1f, 1f);
        [Tooltip("線の外へ光が届く幅（px）。")]
        [SerializeField] private float outerGlow = 28f;
        [SerializeField, Range(0f, 1f)] private float outerGlowAlpha = 0.6f;
        [Tooltip("線の内へ光が届く幅（px）。")]
        [SerializeField] private float innerGlow = 0f;
        [SerializeField, Range(0f, 1f)] private float innerGlowAlpha = 0.25f;

        // 外側の形の頂点（左上から時計回り、多くて8つ）と、線を1px内へ動かすときの頂点の動き。
        private readonly Vector2[] _shape = new Vector2[8];
        private readonly Vector2[] _inward = new Vector2[8];
        private readonly Vector2[] _a = new Vector2[8];
        private readonly Vector2[] _b = new Vector2[8];
        private readonly Vector2[] _clip = new Vector2[10];
        private int _count;

        public float Cut => radius;

        /// <summary>線と光の色。</summary>
        public Color LineColor
        {
            get => lineColor;
            set
            {
                if (lineColor == value) return;
                lineColor = value;
                SetVerticesDirty();
            }
        }

        /// <summary>切る角と、四隅を内側へ寄せる幅（左上・右上・右下・左下）。</summary>
        public NeonFrame Shape(UiPanel.Corners cutCorners, Vector4 cornerLean = default)
        {
            corners = cutCorners;
            lean = cornerLean;
            SetVerticesDirty();
            return this;
        }

        /// <summary>左右の辺が同じ向きに傾いた、角を切らない板（上が右へ寄る）。</summary>
        public NeonFrame Slant(float width) => Shape(UiPanel.Corners.None, new Vector4(width, 0f, width, 0f));

        /// <summary>地の下端の色（掛け算）と、上の照り。</summary>
        public NeonFrame Shade(Color bottom, float glossAlpha = 0f)
        {
            bottomShade = bottom;
            gloss = glossAlpha;
            SetVerticesDirty();
            return this;
        }

        public void Configure(float cornerRadius, float line, Color lineTint, float glowOut, float glowOutAlpha, float glowIn, float glowInAlpha)
        {
            radius = cornerRadius;
            lineWidth = line;
            lineColor = lineTint;
            outerGlow = glowOut;
            outerGlowAlpha = glowOutAlpha;
            innerGlow = glowIn;
            innerGlowAlpha = glowInAlpha;
            SetVerticesDirty();
        }

#if UNITY_EDITOR
        protected override void Reset()
        {
            base.Reset();
            raycastTarget = false;
        }
#endif

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var rect = GetPixelAdjustedRect();
            if (rect.width <= 0f || rect.height <= 0f) return;

            var half = Mathf.Min(rect.width, rect.height) * 0.5f;
            var line = Mathf.Clamp(lineWidth, 0f, half);
            var glowIn = Mathf.Clamp(innerGlow, 0f, half - line);

            Outline(rect);

            // 地
            Contour(_a, line * 0.5f);
            Fill(vh, rect, _a, _count, false);
            if (gloss > 0f)
            {
                var top = Clip(rect.yMax - rect.height * GlossPortion);
                Fill(vh, rect, _clip, top, true);
            }

            // 内の光 → 線 → 外の光（外ほど薄い）
            if (glowIn > 0f && innerGlowAlpha > 0f)
            {
                Ring(vh, line + glowIn, Tint(0f), line + glowIn * 0.5f, Tint(innerGlowAlpha * 0.3f));
                Ring(vh, line + glowIn * 0.5f, Tint(innerGlowAlpha * 0.3f), line, Tint(innerGlowAlpha));
            }

            if (line > 0f)
            {
                var clear = new Color(lineColor.r, lineColor.g, lineColor.b, 0f);
                Ring(vh, line + Mathf.Min(Feather, half - line), clear, line, lineColor);
                Ring(vh, line, lineColor, 0f, lineColor);
                Ring(vh, 0f, lineColor, -Feather, clear);
            }

            if (outerGlow > 0f && outerGlowAlpha > 0f)
            {
                Ring(vh, 0f, Tint(outerGlowAlpha), -outerGlow * 0.4f, Tint(outerGlowAlpha * 0.35f));
                Ring(vh, -outerGlow * 0.4f, Tint(outerGlowAlpha * 0.35f), -outerGlow, Tint(0f));
            }
        }

        // 光は暗い地に重ねる明るい色。リニア色空間では半透明がリニアの値で混ざって見本（sRGB）より強く出るので、不透明度を 2.2 乗する。
        private Color Tint(float alpha) => new Color(lineColor.r, lineColor.g, lineColor.b, LightAlpha(lineColor.a * alpha));

        /// <summary>暗い地に重ねる明るい色の、見本（sRGB で混ぜた見た目）どおりに見える不透明度。</summary>
        public static float LightAlpha(float alpha) =>
            QualitySettings.activeColorSpace == ColorSpace.Linear ? Mathf.Pow(Mathf.Clamp01(alpha), 2.2f) : alpha;

        /// <summary>明るい地に重ねる暗い色（暗幕など）の、見本どおりに見える不透明度。</summary>
        public static float DarkAlpha(float alpha) =>
            QualitySettings.activeColorSpace == ColorSpace.Linear ? 1f - Mathf.Pow(1f - Mathf.Clamp01(alpha), 2.2f) : alpha;

        // inset が大きいほど内側。負なら外側。
        private void Ring(VertexHelper vh, float insetA, Color colorA, float insetB, Color colorB)
        {
            Contour(_a, insetA);
            Contour(_b, insetB);
            var start = vh.currentVertCount;
            for (var i = 0; i < _count; i++)
            {
                vh.AddVert(_a[i], colorA, Vector2.zero);
                vh.AddVert(_b[i], colorB, Vector2.zero);
            }

            for (var i = 0; i < _count; i++)
            {
                var p = start + i * 2;
                var q = start + (i + 1) % _count * 2;
                vh.AddTriangle(p, q, q + 1);
                vh.AddTriangle(p, q + 1, p + 1);
            }
        }

        private void Fill(VertexHelper vh, Rect rect, Vector2[] points, int count, bool shine)
        {
            var start = vh.currentVertCount;
            for (var i = 0; i < count; i++)
            {
                var tint = shine
                    ? new Color(1f, 1f, 1f, LightAlpha(gloss) * color.a)
                    : color * Color.Lerp(bottomShade, Color.white, Mathf.InverseLerp(rect.yMin, rect.yMax, points[i].y));
                vh.AddVert(points[i], tint, Vector2.zero);
            }

            for (var i = 1; i < count - 1; i++) vh.AddTriangle(start, start + i, start + i + 1);
        }

        // 地の形（_a）の、高さ y より上だけを _clip に入れて頂点の数を返す。
        private int Clip(float y)
        {
            var count = 0;
            var previous = _a[_count - 1];
            for (var i = 0; i < _count; i++)
            {
                var current = _a[i];
                if ((previous.y >= y) != (current.y >= y)) _clip[count++] = Vector2.Lerp(previous, current, (y - previous.y) / (current.y - previous.y));
                if (current.y >= y) _clip[count++] = current;
                previous = current;
            }

            return count;
        }

        private void Contour(Vector2[] points, float inset)
        {
            for (var i = 0; i < _count; i++) points[i] = _shape[i] + _inward[i] * inset;
        }

        private void Outline(Rect rect)
        {
            var tl = new Vector2(rect.xMin + lean.x, rect.yMax);
            var tr = new Vector2(rect.xMax - lean.y, rect.yMax);
            var br = new Vector2(rect.xMax - lean.z, rect.yMin);
            var bl = new Vector2(rect.xMin + lean.w, rect.yMin);
            var cut = Mathf.Clamp(radius, 0f, Mathf.Min(rect.width, rect.height) * 0.45f);
            _count = 0;
            Corner(tl, bl, tr, (corners & UiPanel.Corners.TopLeft) != 0 ? cut : 0f);
            Corner(tr, tl, br, (corners & UiPanel.Corners.TopRight) != 0 ? cut : 0f);
            Corner(br, tr, bl, (corners & UiPanel.Corners.BottomRight) != 0 ? cut : 0f);
            Corner(bl, br, tl, (corners & UiPanel.Corners.BottomLeft) != 0 ? cut : 0f);
            for (var i = 0; i < _count; i++)
            {
                // 両どなりの辺を同じ幅だけ内へ動かしたときの交点。
                var before = Inward(_shape[(i + _count - 1) % _count], _shape[i]);
                var after = Inward(_shape[i], _shape[(i + 1) % _count]);
                _inward[i] = (before + after) / Mathf.Max(0.2f, 1f + Vector2.Dot(before, after));
            }
        }

        private void Corner(Vector2 at, Vector2 from, Vector2 to, float cut)
        {
            if (cut <= 0f)
            {
                _shape[_count++] = at;
                return;
            }

            _shape[_count++] = at + (from - at).normalized * cut;
            _shape[_count++] = at + (to - at).normalized * cut;
        }

        // 時計回りの辺 a→b の内向きの向き。
        private static Vector2 Inward(Vector2 a, Vector2 b)
        {
            var d = (b - a).normalized;
            return new Vector2(d.y, -d.x);
        }
    }
}
