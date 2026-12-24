using UnityEngine;
using UnityEngine.UI;

namespace UnitySlotTower.Ui
{
    /// <summary>7セグの数字（spec 032 FR-002 のコインの枚数）。右寄せで、2桁に満たない所は消えた線だけを見せる。</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class SevenSegment : MaskableGraphic
    {
        private const int MinCells = 2;
        private const float CellWidth = 40f;
        private const float CellHeight = 74f;
        private const float Pitch = 47f;
        private const float Lean = 0.1f;

        // a b c d e f g の線（左上が原点の 40×74 の升）。
        private static readonly Vector2[][] Bars =
        {
            new[] { new Vector2(8, 3), new Vector2(32, 3), new Vector2(28, 9), new Vector2(12, 9) },
            new[] { new Vector2(37, 6), new Vector2(37, 34), new Vector2(31, 30), new Vector2(31, 12) },
            new[] { new Vector2(37, 40), new Vector2(37, 68), new Vector2(31, 62), new Vector2(31, 44) },
            new[] { new Vector2(12, 65), new Vector2(28, 65), new Vector2(32, 71), new Vector2(8, 71) },
            new[] { new Vector2(3, 40), new Vector2(9, 44), new Vector2(9, 62), new Vector2(3, 68) },
            new[] { new Vector2(3, 6), new Vector2(9, 12), new Vector2(9, 30), new Vector2(3, 34) },
            new[] { new Vector2(8, 37), new Vector2(12, 33), new Vector2(28, 33), new Vector2(32, 37), new Vector2(28, 41), new Vector2(12, 41) },
        };

        // 0〜9 で灯る線（a が最下位の桁）。
        private static readonly int[] Digits = { 0x3F, 0x06, 0x5B, 0x4F, 0x66, 0x6D, 0x7D, 0x07, 0x7F, 0x6F };

        [SerializeField] private Color offColor = new Color(0.06f, 0.145f, 0.19f, 1f);
        [Tooltip("負なら数字を出さず、消えた線だけにする。")]
        [SerializeField] private int value;

        public int Value
        {
            get => value;
            set
            {
                if (this.value == value) return;
                this.value = value;
                SetVerticesDirty();
            }
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var rect = GetPixelAdjustedRect();
            var length = 1;
            for (var n = value / 10; n > 0; n /= 10) length++;
            var cells = Mathf.Max(MinCells, length);
            var width = CellWidth + (cells - 1) * Pitch + CellHeight * Lean;
            var scale = Mathf.Min(rect.height / CellHeight, rect.width / width);
            var origin = new Vector2(rect.center.x - width * scale * 0.5f, rect.center.y + CellHeight * scale * 0.5f);
            var rest = value;
            for (var cell = cells - 1; cell >= 0; cell--)
            {
                var shown = value >= 0 && cell >= cells - length;
                var bits = shown ? Digits[rest % 10] : 0;
                if (shown) rest /= 10;
                for (var bar = 0; bar < Bars.Length; bar++)
                {
                    var points = Bars[bar];
                    var start = vh.currentVertCount;
                    var tint = (bits & (1 << bar)) != 0 ? color : offColor;
                    foreach (var p in points)
                    {
                        var x = p.x + cell * Pitch + (CellHeight - p.y) * Lean;
                        vh.AddVert(origin + new Vector2(x, -p.y) * scale, tint, Vector2.zero);
                    }

                    for (var i = 1; i < points.Length - 1; i++) vh.AddTriangle(start, start + i, start + i + 1);
                }
            }
        }
    }
}
