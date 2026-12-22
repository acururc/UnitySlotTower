using UnityEngine;
using UnityEngine.UI;

namespace UnitySlotTower.Ui
{
    /// <summary>
    /// 光る線の枠（spec 026 D4、案 C ネオン）。角の丸い四角の内側の地（color）、縁の線（lineColor）、
    /// 線の外と内へぼけて消える光を1枚で描く。外の光は RectTransform の外へはみ出す。
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class NeonFrame : MaskableGraphic
    {
        private const int CornerSegments = 12;
        // 縁の階段状のぎざぎざを消す、透明へのぼかしの幅。
        private const float Feather = 1.6f;
        private const int Points = CornerSegments * 4 + 4;

        [SerializeField] private float radius = 28f;
        [SerializeField] private float lineWidth = 6f;
        [SerializeField] private Color lineColor = new Color(0.373f, 0.816f, 1f, 1f);
        [Tooltip("線の外へ光が届く幅（px）。")]
        [SerializeField] private float outerGlow = 28f;
        [SerializeField, Range(0f, 1f)] private float outerGlowAlpha = 0.6f;
        [Tooltip("線の内へ光が届く幅（px）。")]
        [SerializeField] private float innerGlow = 0f;
        [SerializeField, Range(0f, 1f)] private float innerGlowAlpha = 0.25f;

        private readonly Vector2[] _a = new Vector2[Points];
        private readonly Vector2[] _b = new Vector2[Points];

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

            // 地
            Contour(_a, rect, line);
            var start = vh.currentVertCount;
            vh.AddVert(rect.center, color, Vector2.zero);
            for (var i = 0; i < Points; i++) vh.AddVert(_a[i], color, Vector2.zero);
            for (var i = 0; i < Points; i++) vh.AddTriangle(start, start + 1 + i, start + 1 + (i + 1) % Points);

            // 内の光 → 線 → 外の光（外ほど薄い）
            if (glowIn > 0f && innerGlowAlpha > 0f)
            {
                Ring(vh, rect, line + glowIn, Tint(0f), line + glowIn * 0.5f, Tint(innerGlowAlpha * 0.3f));
                Ring(vh, rect, line + glowIn * 0.5f, Tint(innerGlowAlpha * 0.3f), line, Tint(innerGlowAlpha));
            }

            if (line > 0f)
            {
                var clear = new Color(lineColor.r, lineColor.g, lineColor.b, 0f);
                Ring(vh, rect, line + Mathf.Min(Feather, half - line), clear, line, lineColor);
                Ring(vh, rect, line, lineColor, 0f, lineColor);
                Ring(vh, rect, 0f, lineColor, -Feather, clear);
            }

            if (outerGlow > 0f && outerGlowAlpha > 0f)
            {
                Ring(vh, rect, 0f, Tint(outerGlowAlpha), -outerGlow * 0.4f, Tint(outerGlowAlpha * 0.35f));
                Ring(vh, rect, -outerGlow * 0.4f, Tint(outerGlowAlpha * 0.35f), -outerGlow, Tint(0f));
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
        private void Ring(VertexHelper vh, Rect rect, float insetA, Color colorA, float insetB, Color colorB)
        {
            Contour(_a, rect, insetA);
            Contour(_b, rect, insetB);
            var start = vh.currentVertCount;
            for (var i = 0; i < Points; i++)
            {
                vh.AddVert(_a[i], colorA, Vector2.zero);
                vh.AddVert(_b[i], colorB, Vector2.zero);
            }

            for (var i = 0; i < Points; i++)
            {
                var p = start + i * 2;
                var q = start + (i + 1) % Points * 2;
                vh.AddTriangle(p, q, q + 1);
                vh.AddTriangle(p, q + 1, p + 1);
            }
        }

        private void Contour(Vector2[] points, Rect rect, float inset)
        {
            var inner = Rect.MinMaxRect(rect.xMin + inset, rect.yMin + inset, rect.xMax - inset, rect.yMax - inset);
            var r = Mathf.Clamp(radius - inset, 0f, Mathf.Max(0f, Mathf.Min(inner.width, inner.height) * 0.5f));
            // 右上・左上・左下・右下の角の中心と、その角の始まりの角度。
            var index = 0;
            for (var corner = 0; corner < 4; corner++)
            {
                var cx = corner == 0 || corner == 3 ? inner.xMax - r : inner.xMin + r;
                var cy = corner <= 1 ? inner.yMax - r : inner.yMin + r;
                var from = corner * 90f;
                for (var s = 0; s <= CornerSegments; s++)
                {
                    var angle = (from + 90f * s / CornerSegments) * Mathf.Deg2Rad;
                    points[index++] = new Vector2(cx + Mathf.Cos(angle) * r, cy + Mathf.Sin(angle) * r);
                }
            }
        }
    }
}
