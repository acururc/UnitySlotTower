using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;
using UnitySlotTower.Editor.Ui;
using UnitySlotTower.Flow;
using UnitySlotTower.Ui;

namespace UnitySlotTower.Editor.Setup
{
    /// <summary>
    /// spec 036: タイトルの「i」のボタンとクレジットの板。`Title Screen (spec 029)` のあとに実行する。
    /// 位置は見本（`Artifacts/design/036-credits/credits.png`、1440×1920 px）の px で書く。
    /// 素材を足したら `docs/ASSET_LICENSES.md` とここを直して実行し直す。
    /// </summary>
    internal static class CreditsSetup
    {
        private const string FontPath = "Assets/UnitySlotTower/Art/Fonts/Credits SDF.asset";
        private const string SourceFontPath = "Assets/UnitySlotTower/Art/Fonts/BarlowSemiCondensed-BoldItalic.ttf";
        private const float K = 1316f / 1440f; // GuiKit の見本の px に直す
        private const float Left = 240f;
        private const float Right = 1200f;

        private static readonly Color Soft = GuiKit.Hex("9fc4d8");

        [MenuItem("Tools/UnitySlotTower/Setup/Credits Screen (spec 036)")]
        private static void Build()
        {
            var scene = SceneManager.GetActiveScene();
            var title = Object.FindAnyObjectByType<TitleScreen>(FindObjectsInactive.Include);
            var root = GameObject.Find("Portrait Root")?.transform as RectTransform;
            if (scene.name != GameSession.TitleScene || title == null || root == null || scene.isDirty)
            {
                Debug.LogError("[SlotTower Setup] 保存済みの Title シーンだけを開いてください。");
                return;
            }

            var info = $"{GuiKit.ScreenArt}/Info.png";
            ImportSprite(info);
            var font = CreditsFont();

            var titlePanel = (RectTransform)root.Find("Title Panel");
            GuiKit.Remove(titlePanel, "Credits Button");
            GuiKit.Remove(root, TextAudit.CreditsPanelName);

            var open = MakeButton(root, titlePanel, "Credits Button", 1226f, 1026f, 92f, 92f, out var openFrame);
            Mark(open, info);

            var panel = GuiKit.Child(root, TextAudit.CreditsPanelName);
            panel.SetAsLastSibling();
            var shade = GuiKit.Child(panel, "Shade");
            shade.offsetMin = new Vector2(-2000f, -2000f); // 窓の外の筐体まで暗くする
            shade.offsetMax = new Vector2(2000f, 2000f);
            var dark = GuiKit.Swap<Image>(shade.gameObject);
            dark.color = new Color(0f, 4f / 255f, 12f / 255f, NeonFrame.DarkAlpha(0.72f));
            dark.raycastTarget = true;
            GuiKit.Frame(At(root, GuiKit.Child(panel, "Board"), 180f, 240f, 1080f, 940f),
                GuiKit.Alpha(GuiKit.Hex("000c14"), NeonFrame.DarkAlpha(0.97f)), GuiKit.Blue, 4.5f, 46f, 14f);

            Header(root, panel, font, 308f, "ICONS", "game-icons.net / CC BY 3.0", 1070f);
            var makers = new (string name, string[] art)[]
            {
                ("Lorc", new[] { "Hud/Role sword", "Hud/Role tank", "Hud/Role archer", "Hud/Flag", "Hud/Foe", "Screens/Crown", "Screens/Trophy", "Screens/Broken Heart" }),
                ("Delapouite", new[] { "Hud/Role buffer", "Hud/Upgrade", "Hud/Home", "Hud/Retry", "Hud/Note", "Hud/Speaker", "Hud/Yes", "Hud/Money" }),
                ("Skoll", new[] { "Hud/Life" }),
                ("Sbed", new[] { "Hud/No" }),
                ("Guard13007", new[] { "Hud/Play", "Hud/Pause" }),
            };
            for (var i = 0; i < makers.Length; i++)
            {
                var y = 377f + i * 62f;
                Label(root, panel, font, y, 38f, makers[i].name, GuiKit.Pale, Left, 500f, TextAlignmentOptions.MidlineLeft);
                for (var n = 0; n < makers[i].art.Length; n++)
                {
                    var icon = At(root, GuiKit.Child(panel, $"{makers[i].name} Icon {n + 1}"), 510f + n * 62f, y - 23f, 46f, 46f);
                    GuiKit.Picture(icon, $"Assets/UnitySlotTower/Art/Ui/{makers[i].art[n]}.png", Color.white);
                }
            }

            Label(root, panel, font, 680f, 25f, "Modified: recolored, outlined, combined.   creativecommons.org/licenses/by/3.0", Soft, Left, Right, TextAlignmentOptions.MidlineLeft);

            Header(root, panel, font, 743f, "3D / TEXTURES / EFFECTS", "CC0 1.0", Right);
            Row(root, panel, font, 805f, "Kenney", "kenney.nl");
            Row(root, panel, font, 851f, "Quaternius", "quaternius.com");
            Row(root, panel, font, 897f, "ambientCG", "ambientcg.com");

            Header(root, panel, font, 962f, "SOUND / FONTS", null, Right);
            Row(root, panel, font, 1024f, "Juhani Junkala", "Stage Select / CC0 1.0");
            Row(root, panel, font, 1070f, "OpenAI", "AI-generated music and sound effects");
            Row(root, panel, font, 1116f, "Barlow, Noto Sans JP", "SIL OFL 1.1");

            var close = MakeButton(root, panel, "Close Button", 1118f, 274f, 104f, 92f, out var closeFrame);
            Mark(close, $"{GuiKit.HudArt}/No.png");

            // ▶ と「i」だけを行き来する（× は開いている間だけ選ばれ、どこへも移らない）。
            var start = title.StartButton;
            start.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnRight = open, selectOnDown = open };
            open.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = start, selectOnUp = start };
            EditorUtility.SetDirty(start);

            if (!title.TryGetComponent<CreditsScreen>(out var credits)) credits = title.gameObject.AddComponent<CreditsScreen>();
            GuiKit.Assign(credits, ("openButton", open), ("closeButton", close), ("panel", panel.gameObject),
                ("openFrame", openFrame), ("closeFrame", closeFrame));
            GuiKit.Assign(title, ("credits", credits));

            panel.gameObject.SetActive(false);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[SlotTower Setup] クレジット画面を作った（spec 036）。");
        }

        private static RectTransform At(RectTransform root, RectTransform rect, float x, float y, float w, float h) =>
            GuiKit.At(root, rect, x * K, y * K, w * K, h * K);

        private static Button MakeButton(RectTransform root, RectTransform parent, string name, float x, float y, float w, float h, out GameObject frame)
        {
            var button = At(root, GuiKit.Child(parent, name), x, y, w, h).gameObject.AddComponent<Button>();
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            frame = GuiKit.ButtonFace(button, false);
            return button;
        }

        private static void Mark(Button button, string path)
        {
            var mark = GuiKit.Child(button.transform, "Mark");
            mark.anchorMin = new Vector2(0f, 0.17f);
            mark.anchorMax = new Vector2(1f, 0.83f);
            GuiKit.Picture(mark, path, Color.white);
        }

        private static void Header(RectTransform root, RectTransform panel, TMP_FontAsset font, float y, string left, string right, float end)
        {
            Label(root, panel, font, y, 34f, left, GuiKit.Blue, Left, end, TextAlignmentOptions.MidlineLeft);
            if (right != null) Label(root, panel, font, y + 2f, 27f, right, Soft, Left, end, TextAlignmentOptions.MidlineRight);
            var line = GuiKit.Swap<Image>(At(root, GuiKit.Child(panel, left + " Line"), Left, y + 23f, end - Left, 2f).gameObject);
            line.color = GuiKit.Hex("2b5a78");
            line.raycastTarget = false;
        }

        private static void Row(RectTransform root, RectTransform panel, TMP_FontAsset font, float y, string left, string right)
        {
            Label(root, panel, font, y, 33f, left, GuiKit.Pale, Left, Right, TextAlignmentOptions.MidlineLeft);
            Label(root, panel, font, y, 27f, right, Soft, Left, Right, TextAlignmentOptions.MidlineRight);
        }

        private static void Label(RectTransform root, RectTransform panel, TMP_FontAsset font, float y, float size, string words, Color color,
            float left, float right, TextAlignmentOptions alignment)
        {
            var text = At(root, GuiKit.Child(panel, words), left, y - 26f, right - left, 52f).gameObject.AddComponent<TextMeshProUGUI>();
            text.font = font;
            text.fontSharedMaterial = font.material;
            text.enableAutoSizing = false;
            text.fontSize = size * K * GuiKit.U;
            text.color = color;
            text.alignment = alignment;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Overflow;
            text.margin = Vector4.zero;
            text.richText = false;
            text.raycastTarget = false;
            text.text = words;
            EditorUtility.SetDirty(text);
        }

        // 英数字と記号だけの静的フォント。数字専用フォントには文字を足せない（TextAuditTests）。
        private static TMP_FontAsset CreditsFont()
        {
            var made = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            if (made != null) return made;

            var source = AssetDatabase.LoadAssetAtPath<Font>(SourceFontPath);
            made = TMP_FontAsset.CreateFontAsset(source, 90, 9, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, false);
            var ascii = new string(Enumerable.Range(32, 95).Select(c => (char)c).ToArray());
            if (!made.TryAddCharacters(ascii, out var missing)) throw new System.InvalidOperationException($"字形がない文字: {missing}");
            made.atlasPopulationMode = AtlasPopulationMode.Static;
            AssetDatabase.CreateAsset(made, FontPath);
            made.atlasTexture.name = made.name + " Atlas";
            made.material.name = made.name + " Material";
            AssetDatabase.AddObjectToAsset(made.atlasTexture, made);
            AssetDatabase.AddObjectToAsset(made.material, made);
            EditorUtility.SetDirty(made);
            AssetDatabase.SaveAssets();
            return made;
        }

        private static void ImportSprite(string path)
        {
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer.textureType == TextureImporterType.Sprite && importer.textureCompression == TextureImporterCompression.Uncompressed) return;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }
    }
}
