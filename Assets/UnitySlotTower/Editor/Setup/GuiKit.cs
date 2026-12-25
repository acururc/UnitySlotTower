using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using UnitySlotTower.Ui;

namespace UnitySlotTower.Editor.Setup
{
    /// <summary>
    /// spec 032 の全画面で使う部品の作り方と色。位置は見本（1316×1754 px、左上が原点、
    /// `Artifacts/design/032-gui-redesign/hud5.js`・`screens.js`）の px で書き、Portrait Root の中の割合に直して置く。
    /// </summary>
    internal static class GuiKit
    {
        internal const string HudArt = "Assets/UnitySlotTower/Art/Ui/Hud";
        internal const string ScreenArt = "Assets/UnitySlotTower/Art/Ui/Screens";
        internal const string FontPath = NumericFontSetup.FontAssetPath;

        // 見本の中での Portrait Root の範囲（筐体の枠の内側、PortraitLayout.ContentScale）。
        private const float MockLeft = 78.96f;
        private const float MockTop = 166.63f;
        private const float MockWidth = 1158.08f;
        private const float MockHeight = 1543.52f;

        /// <summary>見本の 1 px が Portrait Root の何 px か。</summary>
        internal const float U = 1267.2f / MockWidth;

        internal static readonly Color Blue = Hex("67cdff");
        internal static readonly Color Pale = Hex("dff6ff");
        internal static readonly Color Gold = Hex("ffd75a");
        internal static readonly Color GoldLine = Hex("ffc94a");
        internal static readonly Color Steel = Hex("f2faff");
        internal static readonly Color Dim = Hex("8494ab");
        internal static readonly Color PlateFill = Alpha(Hex("060a13"), NeonFrame.DarkAlpha(0.9f));
        internal static readonly Color DarkFace = Hex("0f1a2c");
        internal static readonly Color OffFill = Hex("14202f");

        // 一番押すボタンの青い面（上の色と、下端の色の割合）。
        internal static readonly Color BlueFace = Hex("4fc0fa");
        internal static readonly Color BlueShade = new Color(0.14f, 0.38f, 0.58f, 1f);
        internal static readonly Color LampFace = Hex("ffe98a");
        internal static readonly Color LampShade = new Color(0.88f, 0.59f, 0.12f, 1f);

        internal static Color Hex(string rgb)
        {
            ColorUtility.TryParseHtmlString("#" + rgb, out var color);
            return color;
        }

        internal static Color Alpha(Color color, float alpha) => new Color(color.r, color.g, color.b, alpha);

        internal static RectTransform Child(Transform parent, string name)
        {
            if (parent.Find(name) is RectTransform found) return found;
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.gameObject.layer = parent.gameObject.layer;
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        internal static void Remove(Transform parent, params string[] names)
        {
            foreach (var name in names)
            {
                var old = parent.Find(name);
                if (old != null) Object.DestroyImmediate(old.gameObject);
            }
        }

        internal static T Swap<T>(GameObject target) where T : Graphic
        {
            foreach (var old in target.GetComponents<Graphic>())
            {
                if (old is T same) return same;
                Object.DestroyImmediate(old);
            }

            return target.AddComponent<T>();
        }

        /// <summary>見本の px の四角（左上 x・y と幅・高さ）に置く。親は root の子孫ならどれでもよい。</summary>
        internal static RectTransform At(RectTransform root, RectTransform rect, float x, float y, float w, float h)
        {
            var parent = (RectTransform)rect.parent;
            var min = Fraction(root, parent, x, y + h);
            var max = Fraction(root, parent, x + w, y);
            PauseScreenSetup.Place(rect, parent, min, max);
            return rect;
        }

        private static Vector2 Fraction(RectTransform root, RectTransform parent, float x, float y)
        {
            var r = root.rect;
            var local = new Vector3(r.xMin + (x - MockLeft) / MockWidth * r.width, r.yMax - (y - MockTop) / MockHeight * r.height);
            var p = parent.InverseTransformPoint(root.TransformPoint(local));
            return new Vector2((p.x - parent.rect.xMin) / parent.rect.width, (p.y - parent.rect.yMin) / parent.rect.height);
        }

        /// <summary>枠1枚。線の太さ・光の幅は見本の px。</summary>
        internal static NeonFrame Frame(RectTransform rect, Color fill, Color line, float width, float cut, float glow = 0f, float glowAlpha = 0.6f)
        {
            var frame = Swap<NeonFrame>(rect.gameObject);
            frame.color = fill;
            frame.raycastTarget = false;
            frame.Shape(UiPanel.Corners.TopLeft | UiPanel.Corners.BottomRight);
            frame.Shade(Color.white);
            frame.Configure(cut * U, width * U, line, glow * U, glow > 0f ? glowAlpha : 0f, 0f, 0f);
            EditorUtility.SetDirty(frame);
            return frame;
        }

        /// <summary>角を切らず、四隅を寄せた板（台形・斜めのランプ）。lean は見本の px（左上・右上・右下・左下）。</summary>
        internal static NeonFrame Lean(RectTransform rect, Color fill, Color line, float width, Vector4 lean, float glow = 0f) =>
            Frame(rect, fill, line, width, 0f, glow).Shape(UiPanel.Corners.None, lean * U);

        internal static Image Picture(RectTransform rect, string path, Color tint)
        {
            var image = Swap<Image>(rect.gameObject);
            image.sprite = Sprite(path);
            image.type = Image.Type.Simple;
            image.color = tint;
            image.preserveAspect = true;
            image.raycastTarget = false;
            EditorUtility.SetDirty(image);
            return image;
        }

        internal static Image Icon(RectTransform rect, string art, Color tint) => Picture(rect, $"{HudArt}/{art}.png", tint);

        /// <summary>金属の数字。size は見本の px。枠に入らなければ縮む。</summary>
        internal static TMP_Text Number(TMP_Text text, float size, Color color, TextAlignmentOptions alignment)
        {
            text.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            text.fontSharedMaterial = text.font.material;
            text.fontStyle = FontStyles.Normal;
            text.color = color;
            text.alignment = alignment;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Overflow;
            text.margin = Vector4.zero;
            text.enableAutoSizing = true;
            text.fontSizeMax = text.fontSize = size * U;
            text.fontSizeMin = size * U * 0.4f;
            text.raycastTarget = false;
            EditorUtility.SetDirty(text);
            return text;
        }

        /// <summary>
        /// 押すボタンの面（spec 032 FR-004）: 影・面・キーボードで選んだときの明るい縁。main は一番押すボタンの青く光る面。
        /// 返り値は選んだときの縁（最初は隠す）。
        /// </summary>
        internal static GameObject ButtonFace(Button button, bool main)
        {
            var rect = (RectTransform)button.transform;
            Remove(rect, "Neon", "Selected", "Shadow", "Face");
            var image = Swap<Image>(rect.gameObject);
            image.sprite = null;
            image.color = Color.clear;
            image.raycastTarget = true;

            var shadow = Child(rect, "Shadow");
            shadow.anchoredPosition = new Vector2(0f, -9f * U);
            Frame(shadow, Hex("04070d"), Color.clear, 0f, 22f);
            var face = Frame(Child(rect, "Face"), main ? BlueFace : DarkFace, main ? Pale : Blue, main ? 4f : 3f, 22f, main ? 14f : 0f);
            face.Shade(main ? BlueShade : Color.white, main ? 0.3f : 0.08f);
            var selected = Frame(Child(rect, "Selected"), new Color(1f, 1f, 1f, NeonFrame.LightAlpha(0.14f)), Color.white, 5f, 22f, 20f, 0.95f);
            selected.transform.SetAsFirstSibling();
            face.transform.SetAsFirstSibling();
            shadow.SetAsFirstSibling();
            selected.gameObject.SetActive(false);
            button.targetGraphic = face;
            return selected.gameObject;
        }

        /// <summary>ボタンの中央の印。size はボタンの高さに対する割合。文字あり版の名前は残す。</summary>
        internal static Image ButtonMark(Button button, string art, float size, Color tint, params string[] old)
        {
            Remove(button.transform, "Mark");
            Remove(button.transform, old);
            var mark = Child(button.transform, "Mark");
            mark.anchorMin = new Vector2(0f, 0.5f - size * 0.5f);
            mark.anchorMax = new Vector2(1f, 0.5f + size * 0.5f);
            return Icon(mark, art, tint);
        }

        /// <summary>金の破片の山（spec 031 の縁の絵）を窓の下端に敷く。</summary>
        internal static void Gems(RectTransform window)
        {
            const float height = 88f;
            var rect = Child(window, "Gems");
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = new Vector2(1f, 0f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = new Vector2(0f, height * U);
            var pile = Swap<RawImage>(rect.gameObject);
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/UnitySlotTower/Art/VFX/GoldFrame/Gold Crystal Strip.png");
            pile.texture = texture;
            pile.raycastTarget = false;
            pile.uvRect = new Rect(0.07f, 0f, MockWidth * texture.height / height / texture.width, 1f);
        }

        /// <summary>目盛りの列をつなぐ。</summary>
        internal static SegmentBar Bar(GameObject host, Graphic[] segments, Color on, Color off, Slider slider = null)
        {
            if (!host.TryGetComponent<SegmentBar>(out var bar)) bar = host.AddComponent<SegmentBar>();
            var fields = new SerializedObject(bar);
            Array(fields.FindProperty("segments"), segments);
            fields.FindProperty("onColor").colorValue = on;
            fields.FindProperty("offColor").colorValue = off;
            fields.FindProperty("slider").objectReferenceValue = slider;
            fields.ApplyModifiedPropertiesWithoutUndo();
            return bar;
        }

        internal static void Array(SerializedProperty property, params Object[] values)
        {
            property.arraySize = values.Length;
            for (var i = 0; i < values.Length; i++) property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }

        internal static void Assign(Object target, params (string name, Object value)[] values)
        {
            var fields = new SerializedObject(target);
            foreach (var (name, value) in values) fields.FindProperty(name).objectReferenceValue = value;
            fields.ApplyModifiedPropertiesWithoutUndo();
        }

        internal static T Ref<T>(Object target, string name) where T : Object =>
            new SerializedObject(target).FindProperty(name).objectReferenceValue as T;

        /// <summary>
        /// 文字あり版の切り替えが持つ文字なし版の値を、いまのシーンの値に合わせる（Play の開始時に書き戻されるため）。
        /// </summary>
        internal static void SyncTextMode(Transform root)
        {
            foreach (var layout in root.GetComponentsInChildren<TextModeLayout>(true))
            {
                if (layout.GetComponentInParent<TextModeLabel>(true) != null) continue;
                // 自動で縮む字は、大きさを確定させてから控える。
                if (layout.TryGetComponent<TMP_Text>(out var label)) label.ForceMeshUpdate(true, true);
                layout.Configure(layout.Affected, TextModeLayout.Read(layout.gameObject), layout.Text);
                EditorUtility.SetDirty(layout);
            }
        }

        internal static Sprite Sprite(string path)
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null) throw new System.InvalidOperationException($"絵がない: {path}");
            return sprite;
        }

        internal static void ImportArt()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { HudArt })) ImportSprite(AssetDatabase.GUIDToAssetPath(guid));
        }

        /// <summary>絵を UI のスプライトとして取り込む（済んでいれば何もしない）。</summary>
        internal static void ImportSprite(string path)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer.textureType == TextureImporterType.Sprite && importer.textureCompression == TextureImporterCompression.Uncompressed) return;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = true; // 縮めて出すときのぎざぎざを防ぐ
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }
    }
}
