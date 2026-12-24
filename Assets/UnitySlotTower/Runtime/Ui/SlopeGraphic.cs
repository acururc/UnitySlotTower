using UnityEngine;
using UnityEngine.UI;

namespace UnitySlotTower.Ui
{
    /// <summary>右上がりの斜面（spec 032 FR-004 の3択の札の下の段）。左下から右上への線より下を color で塗り、線を重ねる。</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class SlopeGraphic : MaskableGraphic
    {
        [SerializeField] private Color lineColor = Color.white;
        [SerializeField] private float lineWidth = 3.5f;

        public Color LineColor
        {
            get => lineColor;
            set
            {
                lineColor = value;
                SetVerticesDirty();
            }
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r = GetPixelAdjustedRect();
            var left = new Vector2(r.xMin, r.yMin);
            var right = new Vector2(r.xMax, r.yMax);
            vh.AddVert(left, color, Vector2.zero);
            vh.AddVert(right, color, Vector2.zero);
            vh.AddVert(new Vector2(r.xMax, r.yMin), color, Vector2.zero);
            vh.AddTriangle(0, 1, 2);
            var up = new Vector2(0f, lineWidth);
            vh.AddVert(left, lineColor, Vector2.zero);
            vh.AddVert(left + up, lineColor, Vector2.zero);
            vh.AddVert(right + up, lineColor, Vector2.zero);
            vh.AddVert(right, lineColor, Vector2.zero);
            vh.AddTriangle(3, 4, 5);
            vh.AddTriangle(3, 5, 6);
        }
    }
}
