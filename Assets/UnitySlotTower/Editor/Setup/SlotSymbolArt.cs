using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using UnitySlotTower.Battle;
using UnitySlotTower.Core.Slot;

namespace UnitySlotTower.Editor.Setup
{
    /// <summary>
    /// スロットの図柄の仮の絵（plan 16.3）。2026-12-05 のアイコン画像（<see cref="SpriteFolder"/>）を使う。
    /// 攻撃の印（<see cref="Attack"/>）は操作バーのバーの倍率と早見表に使う。
    /// </summary>
    internal static class SlotSymbolArt
    {
        public static readonly Color AttackColor = new Color(0.9f, 0.25f, 0.2f);
        /// <summary>バッファーの印（早見表の緑の▲）の色。</summary>
        public static readonly Color HealColor = new Color(0.25f, 0.75f, 0.3f);
        public static readonly Color CoinColor = new Color(1f, 0.8f, 0.15f);

        /// <summary>色7の色（<see cref="SlotSymbol"/> の赤・青・緑・黄の順）。操作バーのスキルゲージにも使う（T349）。</summary>
        public static readonly Color[] SevenColors =
        {
            new Color(0.9f, 0.05f, 0.1f),
            new Color(0.15f, 0.35f, 0.95f),
            new Color(0.1f, 0.65f, 0.2f),
            new Color(0.95f, 0.75f, 0.05f),
        };

        private static Sprite Knob => AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");

        /// <summary>
        /// <paramref name="cell"/> の子に全図柄（spec 023 から7つ）を <see cref="SlotSymbol"/> の順で作り、すべて非表示にする（SlotReelView が番号で切り替える）。
        /// </summary>
        public static void CreateAllSymbols(RectTransform cell)
        {
            for (var s = 0; s < SlotSymbols.Count; s++)
            {
                Create((SlotSymbol)s, cell).gameObject.SetActive(false);
            }
        }

        /// <summary>図柄の仮の絵（2026-12-05 のアイコン。ファイル名は図柄 ID）を置くフォルダ。</summary>
        public const string SpriteFolder = "Assets/UnitySlotTower/Art/Icons/Symbols";

        /// <summary>色7の GameObject 名（図柄 ID）なら画像のファイル名を返す。</summary>
        public static bool SevenFile(string name, out string file)
        {
            for (var s = SlotSymbol.Red7; s <= SlotSymbol.Yellow7; s++)
            {
                if (name == SlotSymbols.Ids[(int)s] || name == SlotSymbols.Ids[(int)SlotSymbol.White7])
                {
                    file = name;
                    return true;
                }
            }

            file = null;
            return false;
        }

        /// <summary><paramref name="image"/> に Symbols フォルダの <paramref name="file"/>.png を縦横比を保って貼る。</summary>
        public static void SetSprite(Image image, string file)
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{SpriteFolder}/{file}.png");
            if (sprite == null) Debug.LogError($"[SlotTower Setup] 図柄の画像がない（Sprite として取り込まれていない）: {file}");
            image.sprite = sprite;
            image.color = Color.white;
            image.preserveAspect = true;
            image.raycastTarget = false;
        }

        /// <summary>図柄1つの絵を <paramref name="parent"/> いっぱいに作る（Symbols フォルダの画像）。</summary>
        public static RectTransform Create(SlotSymbol symbol, RectTransform parent)
        {
            var art = CreateImage(symbol switch { SlotSymbol.Bar => "Bar", SlotSymbol.Coin => "Coin", _ => SlotSymbols.Ids[(int)symbol] },
                parent, Vector2.zero, Vector2.one, Color.white, null, true);
            SetSprite(art, SlotSymbols.Ids[(int)symbol]);
            return art.rectTransform;
        }

        /// <summary>攻撃の印（赤丸に上矢印）。</summary>
        public static RectTransform Attack(RectTransform parent)
        {
            var root = Circle("Attack", parent, AttackColor);
            Triangle("Head", root, new Vector2(0.28f, 0.45f), new Vector2(0.72f, 0.82f), 90f);
            CreateImage("Stem", root, new Vector2(0.42f, 0.2f), new Vector2(0.58f, 0.5f), Color.white, null, false);
            return root;
        }

        // 正方形の丸。中の絵はこの丸に対するアンカーで置く。
        private static RectTransform Circle(string name, RectTransform parent, Color color)
        {
            var root = CreateRect(name, parent, Vector2.zero, Vector2.one);
            var fitter = root.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fitter.aspectRatio = 1f;
            root.localScale = new Vector3(0.85f, 0.85f, 1f);
            CreateImage("Circle", root, Vector2.zero, Vector2.one, color, Knob, false);
            return root;
        }

        private static void Triangle(string name, RectTransform parent, Vector2 anchorMin, Vector2 anchorMax, float angle)
        {
            var triangle = CreateRect(name, parent, anchorMin, anchorMax).gameObject.AddComponent<TriangleGraphic>();
            triangle.rectTransform.localEulerAngles = new Vector3(0f, 0f, angle);
            triangle.color = Color.white;
            triangle.raycastTarget = false;
        }

        private static RectTransform CreateRect(string name, RectTransform parent, Vector2 anchorMin, Vector2 anchorMax)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.gameObject.layer = parent.gameObject.layer;
            rect.SetParent(parent, false);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        private static Image CreateImage(string name, RectTransform parent, Vector2 anchorMin, Vector2 anchorMax, Color color,
            Sprite sprite, bool preserveAspect)
        {
            var image = CreateRect(name, parent, anchorMin, anchorMax).gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.preserveAspect = preserveAspect;
            image.raycastTarget = false;
            return image;
        }
    }
}
