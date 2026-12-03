using UnityEngine;
using UnityEngine.UI;

namespace UnitySlotTower.Battle
{
    /// <summary>
    /// 矩形いっぱいの五芒星（上向き）を描く uGUI 部品。画像を用意せずに「最大まで強化した」印を出すための仮（M5 で素材に差し替える）。
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class StarGraphic : MaskableGraphic
    {
        [Tooltip("内側の角の半径（外側に対する割合）。")]
        [SerializeField, Range(0.2f, 0.8f)] private float innerRatio = 0.45f;

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r = GetPixelAdjustedRect();
            var center = r.center;
            var outer = Mathf.Min(r.width, r.height) * 0.5f;
            var inner = outer * innerRatio;
            vh.AddVert(center, color, Vector2.zero);
            for (var i = 0; i < 10; i++)
            {
                var angle = Mathf.PI * 0.5f + i * Mathf.PI / 5f;
                var radius = (i & 1) == 0 ? outer : inner;
                vh.AddVert(center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius, color, Vector2.zero);
            }

            for (var i = 0; i < 10; i++)
            {
                vh.AddTriangle(0, 1 + i, 1 + (i + 1) % 10);
            }
        }
    }
}
