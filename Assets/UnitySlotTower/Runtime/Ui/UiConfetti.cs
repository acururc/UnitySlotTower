using UnityEngine;
using UnityEngine.UI;

namespace UnitySlotTower.Ui
{
    /// <summary>
    /// クリアの紙吹雪（spec 029）。上から落ち続ける小さな四角を1枚のメッシュで描く。位置は番号と時間だけで決め、
    /// 乱数は使わない（スロットの抽選の乱数に触らない）。実時間で動く。
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class UiConfetti : MaskableGraphic
    {
        [SerializeField, Min(1)] private int count = 80;
        [Tooltip("出てから降り始めるまでの秒数。")]
        [SerializeField] private float delay = 0.15f;
        [Tooltip("上から下まで落ちる秒数。")]
        [SerializeField] private float fallSeconds = 2.8f;
        [SerializeField] private float size = 30f;
        [SerializeField] private Color[] colors =
        {
            new Color(1f, 0.8f, 0.25f), new Color(1f, 0.95f, 0.7f), new Color(1f, 0.55f, 0.15f), new Color(0.45f, 0.85f, 1f),
        };

        private const float Feather = 1.6f;
        private const float MinHalfWidth = 1.6f;

        private float _time;

        protected override void OnEnable()
        {
            base.OnEnable();
            _time = 0f;
        }

        private void Update()
        {
            _time += Mathf.Min(Time.unscaledDeltaTime, 1f / 20f);
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var rect = rectTransform.rect;
            for (var i = 0; i < count; i++)
            {
                var time = (_time - delay) / (fallSeconds * (0.8f + 0.5f * Hash(i, 1))) - Hash(i, 2) * 0.8f;
                if (time < 0f) continue;
                var t = time % 1f;
                var x = Mathf.Lerp(rect.xMin, rect.xMax, Hash(i, 3)) + Mathf.Sin((t * 2f + Hash(i, 4)) * Mathf.PI * 2f) * size * 1.6f;
                var y = Mathf.Lerp(rect.yMax + size, rect.yMin - size, t);
                var angle = (Hash(i, 5) + t * (1f + Hash(i, 6))) * Mathf.PI * 2f;
                var half = size * (0.35f + 0.3f * Hash(i, 7));
                var right = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * half;
                // ひらひら裏返る。
                // 真横を向いても線に割れない厚みを残す。
                var side = new Vector2(-right.y, right.x).normalized;
                var up = side * Mathf.Max(MinHalfWidth, half * 0.55f * Mathf.Abs(Mathf.Cos(angle * 2.3f)));
                var tint = colors[i % colors.Length] * color;
                tint.a *= Mathf.Clamp01((1f - t) * 4f);
                var center = new Vector2(x, y);
                var start = vh.currentVertCount;
                vh.AddVert(center - right - up, tint, Vector2.zero);
                vh.AddVert(center - right + up, tint, Vector2.zero);
                vh.AddVert(center + right + up, tint, Vector2.zero);
                vh.AddVert(center + right - up, tint, Vector2.zero);
                vh.AddTriangle(start, start + 1, start + 2);
                vh.AddTriangle(start, start + 2, start + 3);

                // 縁のぎざぎざを消すぼかし。
                var clear = tint;
                clear.a = 0f;
                var outRight = right.normalized * Feather;
                var outUp = side * Feather;
                vh.AddVert(center - right - up - outRight - outUp, clear, Vector2.zero);
                vh.AddVert(center - right + up - outRight + outUp, clear, Vector2.zero);
                vh.AddVert(center + right + up + outRight + outUp, clear, Vector2.zero);
                vh.AddVert(center + right - up + outRight - outUp, clear, Vector2.zero);
                for (var e = 0; e < 4; e++)
                {
                    var n = (e + 1) % 4;
                    vh.AddTriangle(start + e, start + 4 + e, start + 4 + n);
                    vh.AddTriangle(start + e, start + 4 + n, start + n);
                }
            }
        }

        private static float Hash(int index, int salt)
        {
            var v = Mathf.Sin(index * 12.9898f + salt * 78.233f) * 43758.5453f;
            return v - Mathf.Floor(v);
        }
    }
}
