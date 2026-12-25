using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnitySlotTower.Core.Data;
using UnitySlotTower.Core.Slot;
using UnitySlotTower.Flow;
using UnitySlotTower.Ui;

namespace UnitySlotTower.Editor.Setup
{
    /// <summary>
    /// 早見表の中身（タブ・下の段・5ページ・行・動く図・文字ありの文）を作り直す（中身は spec 016、見た目は spec 030）。
    /// 何度実行しても同じ結果。文言を足したら Create Text Mode Font (T352) も実行する。
    /// 座標は見本（Artifacts/design/030-help）の px で、画面 1440×1920 が 528×704。動く図の y は床の線からの高さ。
    /// 絵は Art/Ui/Help（見本の assets.js が書き出す。キャラクターは仮の形）。文字ありでは行の絵を上へ縮め、下に文を出す（TextModeLayout）。
    /// </summary>
    internal static class HelpRebuildSetup
    {
        private const string NumberFontPath = "Assets/UnitySlotTower/Art/Fonts/NumericOnly SDF.asset";
        private const string UnitsPath = "Assets/UnitySlotTower/Data/Tables/units.csv";
        private const string ArtFolder = "Assets/UnitySlotTower/Art/Ui/Help";
        private const string BillPath = GuiKit.HudArt + "/Money.png";
        private const string CoinPath = "Assets/UnitySlotTower/Art/Icons/Symbols/coin.png";
        private const string HeartPath = "Assets/UnitySlotTower/Art/Icons/Symbols/heart.png";

        // 見本の画面の大きさと、見本の 1px の実際の大きさ。
        private const float W = 528f;
        private const float H = 704f;
        private const float U = 1440f / W;
        private const float RowX = 12f;
        private const float RowW = 504f;
        private const float RowTop = 72f;
        private const float SentenceFont = 36f;
        private const float OneLine = 84f;
        private const float TwoLines = 150f;

        private static readonly string[] PageNames = { "Guide", "Bet", "Symbols", "Units", "Enemies" };
        private static readonly string[] TabTextIds =
            { "help2_tab_guide", "help2_tab_bet", "help2_tab_symbols", "help2_tab_units", "help2_tab_enemies" };
        internal static readonly string[] EnemyIds = { "melee", "ranged", "air", "heavy", "mid_boss", "final_boss" };

        private static readonly Color ScreenColor = Rgb(6, 10, 19);
        private static readonly Color RowFill = Rgb(10, 18, 32);
        private static readonly Color RowLine = Rgb(79, 134, 176);
        private static readonly Color BossLine = Rgb(218, 67, 64);
        private static readonly Color GoldLine = Rgb(255, 201, 74);
        private static readonly Color ChipFill = Rgb(16, 27, 45);
        private static readonly Color ChipLine = Rgb(51, 80, 107);
        private static readonly Color Cyan = Rgb(92, 210, 255);
        private static readonly Color Gold = Rgb(255, 201, 53);
        private static readonly Color Red = Rgb(255, 75, 69);
        private static readonly Color Green = Rgb(75, 227, 122);
        private static readonly Color Blue = Rgb(90, 168, 255);
        private static readonly Color Icon = Rgb(207, 239, 255);
        private static readonly Color Dim = Rgb(74, 85, 104);
        private static readonly Color Paper = Rgb(247, 248, 244);
        private static readonly Color Cabinet = Rgb(27, 39, 64);
        private static readonly Color CabinetLine = Rgb(59, 118, 196);
        private static readonly Color Arrow = Rgb(255, 243, 160);
        private static readonly Color EnemyShot = Rgb(255, 138, 230);
        private static readonly Color BuffShot = Rgb(240, 196, 245);
        private static readonly Color Bubble = Rgb(236, 255, 150);

        // 体の絵の大きさ（見本px。足元の中心は下から Foot、上は頭のすぐ上）と、HP バーの幅。
        private const float Foot = 6f;
        private static readonly Dictionary<string, Vector3> Bodies = new Dictionary<string, Vector3>
        {
            { "tank", new Vector3(52f, 40f, 34f) }, { "sword", new Vector3(38f, 52f, 24f) }, { "archer", new Vector3(50f, 40f, 32f) },
            { "buffer", new Vector3(48f, 44f, 30f) }, { "foe", new Vector3(44f, 44f, 26f) }, { "shot", new Vector3(44f, 38f, 26f) },
            { "fly", new Vector3(44f, 40f, 26f) }, { "heavy", new Vector3(50f, 46f, 32f) }, { "mid", new Vector3(62f, 72f, 42f) },
            { "boss", new Vector3(79f, 91f, 54f) },
        };
        private static readonly string[] EnemyBodies = { "foe", "shot", "fly", "heavy", "mid", "boss" };

        private static TMP_FontAsset _numbers;

        [MenuItem("Tools/UnitySlotTower/Setup/Build Help Pages (spec 016)")]
        private static void BuildMenu()
        {
            var scene = SceneManager.GetActiveScene();
            var portrait = GameObject.Find("Portrait Root");
            if (Application.isPlaying || scene.name != GameSession.GameScene || portrait == null || portrait.scene != scene)
            {
                Debug.LogError("[SlotTower Setup] 文字なしの保存状態で Game シーンを開いてください。");
                return;
            }

            var help = portrait.GetComponentInChildren<HelpScreen>(true);
            if (help == null)
            {
                Debug.LogError("[SlotTower Setup] 早見表がありません。");
                return;
            }

            Build(help);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[SlotTower Setup] 早見表を作り直した（spec 016・030）。");
        }

        /// <summary>早見表の中身を作り直す（外枠は HelpScreenSetup が作ったもの）。</summary>
        internal static void Build(HelpScreen help)
        {
            ImportArt();
            _numbers = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(NumberFontPath);
            TextModeSetup.LoadTexts();

            var fields = new SerializedObject(help);
            var panelObject = (GameObject)fields.FindProperty("panel").objectReferenceValue;
            var panel = (RectTransform)panelObject.transform;
            var wasActive = panelObject.activeSelf;
            panelObject.SetActive(true);
            for (var i = panel.childCount - 1; i >= 0; i--)
            {
                var child = panel.GetChild(i);
                if (child.name != "Close Button") Object.DestroyImmediate(child.gameObject);
            }

            if (panel.TryGetComponent<Image>(out var ground)) ground.color = ScreenColor;
            var screen = new Area(panel, W, H);
            BuildClose(screen, (Button)fields.FindProperty("closeButton").objectReferenceValue);
            BuildTabs(screen, fields);
            var pages = fields.FindProperty("pages");
            pages.arraySize = HelpScreen.PageCount;
            var roots = new Area[HelpScreen.PageCount];
            for (var i = 0; i < roots.Length; i++)
            {
                roots[i] = new Area(Rect("Page " + PageNames[i], panel, Vector2.zero, Vector2.one), W, H);
                pages.GetArrayElementAtIndex(i).objectReferenceValue = roots[i].Rect.gameObject;
            }

            BuildGuide(roots[0]);
            BuildBet(roots[1]);
            BuildSymbols(roots[2], fields);
            BuildUnits(roots[3], fields);
            BuildEnemies(roots[4]);
            for (var i = 0; i < roots.Length; i++) roots[i].Rect.gameObject.SetActive(i == 0);

            fields.ApplyModifiedPropertiesWithoutUndo();
            panelObject.SetActive(wasActive);
        }

        // ---------------- 上の段（閉じる・タブ）と下の段（◀ 丸 ▶） ----------------

        private static void BuildClose(Area screen, Button close)
        {
            var rect = (RectTransform)close.transform;
            for (var i = rect.childCount - 1; i >= 0; i--) Object.DestroyImmediate(rect.GetChild(i).gameObject);
            if (rect.TryGetComponent<TextModeLayout>(out var layout)) Object.DestroyImmediate(layout);
            if (rect.TryGetComponent<Image>(out var image)) Object.DestroyImmediate(image);
            screen.Fit(rect, 12f, 12f, 64f, 48f);
            var frame = rect.TryGetComponent<NeonFrame>(out var old) ? old : rect.gameObject.AddComponent<NeonFrame>();
            HelpScreen.StyleFrame(frame, false);
            frame.raycastTarget = true;
            close.targetGraphic = frame;
            Mark(rect, "Arrow", $"{GuiKit.HudArt}/Right.png", 64f, 48f, 26f);
            rect.Find("Arrow/Art").localScale = new Vector3(-1f, 1f, 1f);
            TextModeSetup.HelpInsideBottom(rect, "help_close", 50f, SentenceFont);
        }

        private static void BuildTabs(Area screen, SerializedObject fields)
        {
            var bar = new Area(Rect("Page Tabs", screen.Rect, Vector2.zero, Vector2.one), W, H);
            var tabs = fields.FindProperty("tabs");
            var dots = fields.FindProperty("pageDots");
            tabs.arraySize = dots.arraySize = HelpScreen.PageCount;
            for (var i = 0; i < HelpScreen.PageCount; i++)
            {
                var button = MakeButton(bar, PageNames[i] + " Tab", 90f + 86f * i, 12f, 80f, 48f);
                tabs.GetArrayElementAtIndex(i).objectReferenceValue = button;
                var rect = (RectTransform)button.transform;
                switch (i)
                {
                    case 0:
                        var holder = TabIcon(rect, "Icon", 40f, 34f);
                        var question = Number("Question", holder, Vector2.zero, Vector2.one, 120f);
                        question.text = "?";
                        question.color = Icon;
                        question.alignment = TextAlignmentOptions.Center;
                        break;
                    case 1:
                        // 賭けボタンのランプ3つ。
                        var lamps = TabIcon(rect, "Icon", 44f, 26f);
                        for (var k = 0; k < 3; k++) Lamp(Rect("Lamp " + k, lamps, new Vector2(k / 3f + 0.02f, 0f), new Vector2((k + 1) / 3f - 0.02f, 1f)), true);
                        break;
                    case 2:
                        SlotSymbolArt.Create(SlotSymbol.Red7, TabIcon(rect, "Icon", 40f, 34f));
                        break;
                    case 3:
                        Mark(rect, "Icon", $"{GuiKit.HudArt}/Role sword.png", 80f, 48f, 38f);
                        break;
                    default:
                        Mark(rect, "Icon", $"{GuiKit.HudArt}/Foe.png", 80f, 48f, 38f);
                        rect.Find("Icon/Art").GetComponent<Image>().color = Red;
                        break;
                }

                TextModeSetup.HelpInsideBottom(rect, TabTextIds[i], 50f, SentenceFont);
                dots.GetArrayElementAtIndex(i).objectReferenceValue = PageDot(bar.Place("Dot " + i, 209f + 24f * i, 670f, 15f, 14f));
            }

            var previous = MakeButton(bar, "Previous", 12f, 659f, 96f, 36f);
            var next = MakeButton(bar, "Next", 420f, 659f, 96f, 36f);
            var left = Rect("Arrow", (RectTransform)previous.transform, new Vector2(0.38f, 0.18f), new Vector2(0.62f, 0.82f));
            left.localScale = new Vector3(-1f, 1f, 1f);
            Picture("Art", left, $"{GuiKit.HudArt}/Right.png");
            Picture("Art", Rect("Arrow", (RectTransform)next.transform, new Vector2(0.38f, 0.18f), new Vector2(0.62f, 0.82f)), $"{GuiKit.HudArt}/Right.png");
            fields.FindProperty("previousButton").objectReferenceValue = previous;
            fields.FindProperty("nextButton").objectReferenceValue = next;
        }

        // 賭けのランプ（操作部の賭けボタンと同じ斜めの板）。
        private static void Lamp(RectTransform rect, bool on)
        {
            var frame = rect.gameObject.AddComponent<NeonFrame>();
            frame.color = on ? GuiKit.LampFace : GuiKit.Hex("07111d");
            frame.raycastTarget = false;
            frame.Slant(rect.rect.height * 0.12f).Shade(on ? GuiKit.LampShade : Color.white, on ? 0.45f : 0f);
            frame.Configure(0f, 1.2f * U, on ? GuiKit.Hex("fff3b8") : ChipLine, 0f, 0f, 0f, 0f);
        }

        private static Graphic PageDot(RectTransform rect)
        {
            var frame = rect.gameObject.AddComponent<NeonFrame>();
            frame.color = Dim;
            frame.raycastTarget = false;
            frame.Slant(rect.rect.height * 0.25f).Configure(0f, 0f, Color.clear, 0f, 0f, 0f, 0f);
            return frame;
        }

        private static Button MakeButton(Area area, string name, float x, float y, float w, float h)
        {
            var frame = area.Place(name, x, y, w, h).gameObject.AddComponent<NeonFrame>();
            HelpScreen.StyleFrame(frame, false);
            frame.raycastTarget = true;
            var button = frame.gameObject.AddComponent<Button>();
            button.targetGraphic = frame;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            return button;
        }

        // ボタンの中央の印。文字ありでは名前の上へ縮める。w・h は印の大きさ（見本px）。
        private static RectTransform TabIcon(RectTransform button, string name, float w, float h, float dx = 0f, float dy = 0f)
        {
            var bw = button.rect.width > 0f ? button.rect.width / U : 80f;
            var bh = button.rect.height > 0f ? button.rect.height / U : 48f;
            var center = new Vector2(0.5f + dx / bw, 0.5f + dy / bh);
            var half = new Vector2(w / bw, h / bh) * 0.5f;
            var icon = Rect(name, button, center - half, center + half);
            TextModeLayoutSetup.Set(icon.gameObject, TextModeLayout.Parts.Rect, s =>
            {
                s.anchorMin.y = 0.68f + (s.anchorMin.y - 0.5f) * 0.6f;
                s.anchorMax.y = 0.68f + (s.anchorMax.y - 0.5f) * 0.6f;
                return s;
            });
            return icon;
        }

        private static void Mark(RectTransform button, string name, string art, float bw, float bh, float size)
        {
            Picture("Art", TabIcon(button, name, size, size), art);
        }

        // ---------------- 行の骨組み ----------------

        // 行の枠（ネオンの線）と、行の中身を置く絵の台。文字ありでは台が上へ縮み、下に文が出る。
        private static Area Row(Area page, string name, float y, float h, string textId, float sentence, Color line)
        {
            var row = page.Place(name, RowX, y, RowW, h);
            Frame(row, RowFill, line, 9f, 1.5f);
            var show = Rect("Show", row, Vector2.zero, Vector2.one);
            var top = (sentence + 10f) / (h * U);
            TextModeLayoutSetup.Set(show.gameObject, TextModeLayout.Parts.Rect, s =>
            {
                s.anchorMin.y = top;
                return s;
            });
            TextModeSetup.HelpText(row, textId, new Vector2(0.03f, 8f / (h * U)), new Vector2(0.97f, top), SentenceFont);
            return new Area(Fitted("Board", show, RowW / h), RowW, h);
        }

        private static RectTransform Fitted(string name, RectTransform parent, float aspect)
        {
            var rect = Rect(name, parent, Vector2.zero, Vector2.one);
            var fitter = rect.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fitter.aspectRatio = aspect;
            return rect;
        }

        // 数字の右の「秒」（文字ありだけ）。数字は左へ寄る。
        private static void SecondsLabel(TMP_Text value)
        {
            var rect = value.rectTransform;
            var parent = (RectTransform)rect.parent;
            var right = rect.anchorMax.x;
            var px = 60f / Mathf.Max(1f, parent.rect.width) * 1.6f;
            TextModeLayoutSetup.Set(value.gameObject, TextModeLayout.Parts.Rect, s =>
            {
                s.anchorMax.x = right - px;
                return s;
            });
            var label = (RectTransform)TextModeSetup.HelpText(parent, "help2_seconds", new Vector2(right - px, rect.anchorMin.y),
                new Vector2(right, rect.anchorMax.y), SentenceFont).transform;
            // 行の絵と一緒に縮んでも1文字が収まるよう、上下左右へ広げる。
            label.offsetMin = new Vector2(2f, -30f);
            label.offsetMax = new Vector2(18f, 30f);
        }

        // ---------------- 1. 遊び方 ----------------

        private static void BuildGuide(Area page)
        {
            string[] ids = { "help2_guide_base", "help2_guide_place", "help2_guide_drop" };
            for (var i = 0; i < ids.Length; i++)
            {
                var board = Row(page, "Step " + (i + 1), RowTop + i * 193f, 184f, ids[i], TwoLines, RowLine);
                var ring = board.Place("Ring", 10f, 75f, 34f, 34f);
                Frame(ring, Rgb(24, 80, 112), Cyan, 17f, 2f);
                var number = Number("Step", ring, new Vector2(0.1f, 0.1f), new Vector2(0.9f, 0.9f), 52f);
                number.text = (i + 1).ToString();
                number.alignment = TextAlignmentOptions.Center;
                var s = Stage.Window(board, 54f, 10f, 440f, 164f, "Back Guide", 20f);
                switch (i)
                {
                    case 0: GuideBase(s); break;
                    case 1: GuidePlace(s); break;
                    default: GuideDrop(s); break;
                }
            }
        }

        // 敵が道を通って本拠地に着き、ライフが1つ減る。
        private static void GuideBase(Stage s)
        {
            var house = s.Art("Base", "Base", 72f, 40f, 88f, 92f);
            s.Move(house).At(0f, 72f, 40f).At(0.5f, 72f, 40f).At(0.53f, 68f, 40f, 0.96f).At(0.57f, 75f, 40f, 1.03f).At(0.62f, 72f, 40f);
            s.Art("Heart", HeartPath, 72f, 34f, 36f, 31f);
            for (var i = 0; i < 3; i++)
            {
                var x = 40f + i * 34f;
                var heart = s.Move(s.Art("Life " + i, HeartPath, x, 122f, 32f, 27f));
                heart.At(0f, x, 122f);
                if (i == 2) heart.At(0.52f, x, 122f).At(0.56f, x, 122f, 1.35f).At(0.64f, x, 116f, 0.7f, 0.12f).At(0.96f, x, 122f, 1f, 0.12f).At(1f, x, 122f);
            }

            var flash = s.Move(s.Art("Hit", "Burst", 92f, 28f, 90f, 90f));
            flash.At(0f, 92f, 28f, 0.3f, 0f).At(0.49f, 92f, 28f, 0.3f, 0f).At(0.52f, 92f, 28f, 0.8f).At(0.62f, 92f, 28f, 0.9f, 0f);
            for (var i = 0; i < 3; i++)
            {
                var x = 250f + i * 80f;
                var foe = s.Body("Enemy " + i, "foe", 1.45f, out _);
                foe.At(0f, x, 0f, 1f, 0f).At(0.04f, x - 11f, 0f);
                if (i == 0) foe.At(0.5f, 112f, 0f).At(0.53f, 100f, 0f, 0.8f, 0f);
                else foe.At(0.93f, x - 256f * (i == 1 ? 0.62f : 0.6f), 0f).At(0.99f, x - 256f * (i == 1 ? 0.64f : 0.62f), 0f, 1f, 0f);
            }

            s.Finish(3.4f);
        }

        // 札を選び、マスに置いて向きを決める。お金が減る。
        private static void GuidePlace(Stage s)
        {
            float[] tiles = { 216f, 276f, 336f };
            foreach (var x in tiles) s.Art("Tile", "Tile", x, 6f, 76f, 40f);
            s.High(400f, 1.1f);
            var lit = s.Move(s.Art("Tile On", "Tile On", 276f, 6f, 76f, 40f));
            lit.At(0f, 276f, 6f, 1f, 0f).At(0.16f, 276f, 6f, 1f, 0f).At(0.22f, 276f, 6f).At(0.52f, 276f, 6f).At(0.58f, 276f, 6f, 1f, 0f);

            var card = s.Panel("Card", 62f, 62f, 84f, 104f, Rgb(16, 32, 46), RowLine, 7f, 1.5f);
            Picture("Art", Rect("Art", card, new Vector2(0.16f, 0.24f), new Vector2(0.84f, 0.96f)), "Body sword");
            Picture("Bill", Rect("Bill", card, new Vector2(0.25f, 0.01f), new Vector2(0.75f, 0.27f)), BillPath);
            var select = s.Group("Selected", 62f, 62f, 84f, 104f);
            Glow(select, Gold, 7f, 2.5f);
            s.Move(select).At(0f, 62f, 62f, 1f, 0f).At(0.08f, 62f, 62f, 1f, 0f).At(0.12f, 62f, 62f, 1.05f).At(0.18f, 62f, 62f).At(0.45f, 62f, 62f)
                .At(0.52f, 62f, 62f, 1f, 0f);

            var ghost = s.Body("Ghost", "sword", 1.35f, out _);
            ghost.At(0f, 62f, 24f, 1f, 0f).At(0.18f, 62f, 24f, 1f, 0f).At(0.2f, 66f, 30f, 1f, 0.75f).At(0.27f, 120f, 62f, 1f, 0.75f)
                .At(0.34f, 196f, 58f, 1f, 0.75f).At(0.42f, 276f, 14f, 1f, 0.75f).At(0.44f, 276f, 8f, 1f, 0f);
            var unit = s.Body("Sword", "sword", 1.35f, out _);
            unit.At(0f, 276f, 6f, 1f, 0f).At(0.42f, 276f, 6f, 1f, 0f).At(0.44f, 276f, 6f, 1.15f).At(0.49f, 276f, 6f, 0.95f).At(0.53f, 276f, 6f)
                .At(0.94f, 276f, 6f).At(0.99f, 276f, 6f, 1f, 0f);
            var facing = s.Move(s.Art("Facing", "Chevron", 316f, 30f, 27f, 30f, Gold));
            facing.At(0f, 312f, 30f, 1f, 0f).At(0.54f, 312f, 30f, 1f, 0f).At(0.57f, 312f, 30f).At(0.64f, 322f, 30f).At(0.71f, 312f, 30f).At(0.78f, 322f, 30f)
                .At(0.85f, 312f, 30f).At(0.9f, 312f, 30f, 1f, 0f);

            // 持っている札束の山から、置いた瞬間に1つ落ちる。
            for (var i = 0; i < 2; i++) s.Art("Money " + i, BillPath, 372f + i * 5f, 100f + i * 9f, 48f, 48f);
            var bill = s.Move(s.Art("Bill", BillPath, 382f, 118f, 48f, 48f));
            bill.At(0f, 382f, 118f).At(0.44f, 382f, 118f).At(0.49f, 366f, 120f, 1.1f).At(0.58f, 326f, 104f).At(0.7f, 318f, 80f, 0.9f).At(0.78f, 316f, 70f, 0.8f, 0f)
                .At(0.95f, 382f, 118f, 1f, 0f).At(1f, 382f, 118f);
            var less = s.Move(s.Box("Minus", 421f, 109f, 20f, 6f, Red));
            less.At(0f, 421f, 109f, 1f, 0f).At(0.52f, 421f, 109f, 1f, 0f).At(0.57f, 421f, 109f, 1.2f).At(0.62f, 421f, 109f).At(0.74f, 421f, 103f).At(0.8f, 421f, 101f, 1f, 0f);
            s.Finish(3.6f);
        }

        // 敵を倒すとお金は札へ、コインはスロットへ。
        private static void GuideDrop(Stage s)
        {
            for (var i = 0; i < 2; i++)
            {
                var card = s.Panel("Card " + i, 326f + i * 60f, 100f, 54f, 66f, Rgb(16, 32, 46), RowLine, 6f, 1.5f);
                Picture("Art", Rect("Art", card, new Vector2(0.1f, 0.14f), new Vector2(0.9f, 0.86f)), i == 0 ? "Body tank" : "Body archer");
            }

            var slot = s.Panel("Slot", 356f, 32f, 114f, 44f, Cabinet, CabinetLine, 4f, 2f);
            for (var r = 0; r < 3; r++)
            {
                var cell = Rect("Cell " + r, slot, new Vector2(0.03f + r * 0.32f, 0.08f), new Vector2(0.33f + r * 0.32f, 0.92f));
                cell.gameObject.AddComponent<Image>().color = Paper;
                cell.GetComponent<Image>().raycastTarget = false;
                SlotSymbolArt.Create(SlotSymbol.Red7, Rect("Symbol", cell, new Vector2(0.05f, 0.05f), new Vector2(0.95f, 0.95f)));
            }

            foreach (var (name, x, y, w, h, on) in new[] { ("Card Glow", 356f, 100f, 118f, 70f, 0.72f), ("Slot Glow", 356f, 32f, 118f, 48f, 0.78f) })
            {
                var glow = s.Group(name, x, y, w, h);
                Glow(glow, Gold, 6f, 2.4f);
                s.Move(glow).At(0f, x, y, 1f, 0f).At(on - 0.01f, x, y, 1f, 0f).At(on + 0.02f, x, y, 1.03f).At(on + 0.08f, x, y).At(on + 0.17f, x, y, 1f, 0f);
            }

            s.Art("Way 1", "Chevron", 258f, 100f, 20f, 22f, Gold);
            s.Art("Way 2", "Chevron", 258f, 32f, 20f, 22f, Gold);
            float[] hits = { 0.1f, 0.24f };
            var ally = s.Body("Sword", "sword", 1.45f, out _);
            Strikes(s, ally, 58f, 0f, 92f, 1.3f, hits);
            var foe = s.Body("Enemy", "foe", 1.45f, out var gauge);
            Recoil(foe, 124f, 0f, 0.1f).At(0.24f, 130f, 0f).At(0.3f, 134f, 4f, 0.7f, 0f).At(0.92f, 124f, 0f, 1f, 0f).At(1f, 124f, 0f);
            Drain(gauge, 0.5f, hits);
            var bill = s.Move(s.Art("Bill", BillPath, 124f, 30f, 52f, 52f));
            bill.At(0f, 124f, 30f, 0.5f, 0f).At(0.27f, 124f, 30f, 0.5f, 0f).At(0.34f, 168f, 104f, 1.1f).At(0.4f, 206f, 100f).At(0.55f, 212f, 100f)
                .At(0.68f, 280f, 100f, 0.5f).At(0.71f, 288f, 100f, 0.3f, 0f);
            var coin = s.Move(s.Art("Coin", CoinPath, 124f, 30f, 42f, 42f));
            coin.At(0f, 124f, 30f, 0.5f, 0f).At(0.29f, 124f, 30f, 0.5f, 0f).At(0.36f, 172f, 62f, 1.1f).At(0.43f, 206f, 32f).At(0.61f, 212f, 32f)
                .At(0.74f, 280f, 32f, 0.5f).At(0.77f, 288f, 32f, 0.3f, 0f);
            s.Finish(3.6f);
        }

        // ---------------- 2. スロットの回し方 ----------------

        private static void BuildBet(Area page)
        {
            for (var n = 1; n <= 3; n++)
            {
                var board = Row(page, $"Bet {n}", RowTop + (n - 1) * 144f, 136f, $"help2_bet_{n}", OneLine, RowLine);
                BetLines(Stage.Bare(board), n);
            }

            Spin(Stage.Bare(Row(page, "Spin", RowTop + 432f, 143f, "help2_bet_spin", TwoLines, GoldLine)));
        }

        // 賭けのランプが1つ灯るごとに、有効な段が1つ光る（1枚は中段、2枚は上段も、3枚は下段も: spec 011）。
        private static void BetLines(Stage s, int bet)
        {
            const float cw = 76f;
            const float ch = 36.6f;
            const float cx = 346f;
            SlotSymbol[] symbols = { SlotSymbol.Red7, SlotSymbol.Blue7, SlotSymbol.Green7 };
            int[] order = { 1, 0, 2 };
            float RowY(int r) => 123f - ch * (r + 0.5f);

            s.Panel("Window", cx, RowY(1), cw * 3f + 10f, ch * 3f + 10f, Cabinet, CabinetLine, 5f, 2f);
            for (var r = 0; r < 3; r++)
            {
                for (var c = 0; c < 3; c++)
                {
                    var x = cx + (c - 1) * cw;
                    s.Box("Cell", x, RowY(r), cw - 2f, ch, Paper);
                    SlotSymbolArt.Create(symbols[r], s.Place("Symbol", x, RowY(r), cw - 8f, ch - 3f));
                }
            }

            s.Art("Way", "Chevron", 178f, 68f, 22f, 24f, Cyan);
            for (var i = 0; i < 3; i++)
            {
                var x = 39f + i * 46f;
                Lamp(s.Place("Lamp Off " + i, x, 68f, 40f, 50f), false);
                var r = order[i];
                var y = RowY(r);
                var on = i < bet;
                var t = 0.08f + i * 0.13f;
                var shade = s.Move(s.Box("Shade " + r, cx, y, cw * 3f, ch, new Color(0.02f, 0.04f, 0.07f, NeonFrame.DarkAlpha(0.72f))));
                shade.At(0f, cx, y);
                if (on) shade.At(t + 0.06f, cx, y).At(t + 0.1f, cx, y, 1f, 0f).At(0.95f, cx, y, 1f, 0f).At(1f, cx, y);
                foreach (var side in new[] { -1f, 1f })
                {
                    var px = cx + side * (cw * 1.5f + 15f);
                    s.Art("Pointer Off", "Pointer", px, y, 11f, 14f, Dim).rectTransform.localScale = new Vector3(-side, 1f, 1f);
                    if (!on) continue;
                    var pointer = s.Art("Pointer", "Pointer", px, y, 11f, 14f, Gold);
                    pointer.rectTransform.localScale = new Vector3(-side, 1f, 1f);
                    s.Move(pointer).At(0f, px, y, 1f, 0f).At(t + 0.06f, px, y, 1f, 0f).At(t + 0.09f, px, y, 1.5f).At(t + 0.15f, px, y).At(0.95f, px, y)
                        .At(1f, px, y, 1f, 0f);
                }

                if (!on) continue;
                var line = s.Group("Line " + r, cx, y, cw * 3f + 2f, ch - 1f);
                Glow(line, Gold, 3f, 2.6f);
                s.Move(line).At(0f, cx, y, 1f, 0f).At(t + 0.06f, cx, y, 1f, 0f).At(t + 0.1f, cx, y, 1.02f).At(t + 0.16f, cx, y).At(0.95f, cx, y)
                    .At(1f, cx, y, 1f, 0f);
                var lamp = s.Group("Lamp On " + i, x, 68f, 40f, 50f);
                Lamp(lamp, true);
                s.Move(lamp).At(0f, x, 68f, 1f, 0f).At(t - 0.01f, x, 68f, 1f, 0f).At(t, x, 68f, 1.15f).At(t + 0.05f, x, 68f)
                    .At(0.95f, x, 68f).At(1f, x, 68f, 1f, 0f);
            }

            s.Finish(3.2f);
        }

        // レバーを引く → リールが回って止まり、7が3つ揃って光る → 敵全員に当たる。
        private static void Spin(Stage s)
        {
            s.Art("Lever Foot", $"{GuiKit.HudArt}/Lever Base.png", 38f, 34f, 64f, 48f);
            var stick = s.Raw(s.Art("Lever Stick", $"{GuiKit.HudArt}/Lever Stick.png", 38f, 64f, 11f, 64f));
            s.Tall(stick, 0f, 38f, 34f, 98f);
            s.Tall(stick, 0.08f, 38f, 34f, 98f);
            s.Tall(stick, 0.13f, 38f, 34f, 54f);
            s.Tall(stick, 0.2f, 38f, 34f, 54f);
            s.Tall(stick, 0.27f, 38f, 34f, 98f);
            s.Move(s.Art("Lever Knob", $"{GuiKit.HudArt}/Lever Knob.png", 38f, 104f, 40f, 40f)).At(0f, 38f, 104f).At(0.08f, 38f, 104f).At(0.13f, 38f, 58f).At(0.2f, 38f, 58f)
                .At(0.25f, 38f, 107f).At(0.28f, 38f, 104f);
            var pull = s.Move(s.Art("Pull", "Chevron", 76f, 76f, 25f, 28f, Gold));
            pull.Angle(-90f).At(0f, 76f, 88f).At(0.05f, 76f, 82f).At(0.12f, 76f, 60f).At(0.17f, 76f, 56f, 1f, 0f).At(0.94f, 76f, 88f, 1f, 0f).At(1f, 76f, 88f);
            s.Art("Way 1", "Chevron", 113f, 74f, 20f, 22f, Cyan);
            s.Art("Way 2", "Chevron", 334f, 74f, 20f, 22f, Cyan);

            s.Panel("Window", 223f, 74f, 172f, 66f, Cabinet, CabinetLine, 5f, 2f);
            SlotSymbol[][] strips =
            {
                new[] { SlotSymbol.Coin, SlotSymbol.Bar, SlotSymbol.Blue7, SlotSymbol.Green7, SlotSymbol.White7, SlotSymbol.Yellow7, SlotSymbol.Bar, SlotSymbol.Red7, SlotSymbol.Coin },
                new[] { SlotSymbol.Bar, SlotSymbol.Green7, SlotSymbol.Coin, SlotSymbol.Yellow7, SlotSymbol.White7, SlotSymbol.Blue7, SlotSymbol.Coin, SlotSymbol.Red7, SlotSymbol.Bar },
                new[] { SlotSymbol.Yellow7, SlotSymbol.Coin, SlotSymbol.Bar, SlotSymbol.Blue7, SlotSymbol.Coin, SlotSymbol.Green7, SlotSymbol.White7, SlotSymbol.Red7, SlotSymbol.Green7 },
            };
            float[] stops = { 0.36f, 0.43f, 0.5f };
            for (var r = 0; r < 3; r++)
            {
                var reel = s.Box("Reel " + r, 169f + r * 54f, 74f, 52f, 54f, Paper).rectTransform;
                reel.gameObject.AddComponent<RectMask2D>();
                var strip = Rect("Strip", reel, Vector2.zero, Vector2.one);
                for (var c = 0; c < 9; c++)
                {
                    SlotSymbolArt.Create(strips[r][c],
                        Rect("Symbol " + c, strip, new Vector2(0.05f, 1f - (c + 0.95f) / 9f), new Vector2(0.95f, 1f - (c + 0.05f) / 9f)));
                }

                // 帯は窓9つ分の高さ。中心 y（窓の割合）が k - 3.5 のとき上から k 番目が見える（7番が赤7）。
                s.Raw(strip).Span(0f, 0.5f, -3.5f, 1f, 9f).Span(0.15f, 0.5f, -3.5f, 1f, 9f).Span(stops[r], 0.5f, 3.62f, 1f, 9f)
                    .Span(stops[r] + 0.03f, 0.5f, 3.5f, 1f, 9f);
            }

            var line = s.Group("Line", 223f, 74f, 168f, 62f);
            Glow(line, Gold, 5f, 3f);
            s.Move(line).At(0f, 223f, 74f, 1f, 0f).At(0.54f, 223f, 74f, 1f, 0f).At(0.57f, 223f, 74f, 1.05f).At(0.63f, 223f, 74f, 1f, 0.3f)
                .At(0.68f, 223f, 74f).At(0.92f, 223f, 74f).At(0.97f, 223f, 74f, 1f, 0f);

            s.Art("City", "Back Spin", 425f, 71.5f, 134f, 115f);
            for (var i = 0; i < 3; i++)
            {
                var x = 384f + i * 41f;
                RedHit(s, i, x, 34f, 0.95f, 0.66f + i * 0.03f);
            }

            s.Finish(4f);
        }

        // ---------------- 3. 図柄の効果 ----------------

        private static readonly SlotSymbol[] EffectOrder =
            { SlotSymbol.Red7, SlotSymbol.White7, SlotSymbol.Blue7, SlotSymbol.Green7, SlotSymbol.Yellow7, SlotSymbol.Bar, SlotSymbol.Coin };

        private static void BuildSymbols(Area page, SerializedObject fields)
        {
            var seconds = fields.FindProperty("secondsTexts");
            seconds.arraySize = SlotSymbols.Count;
            for (var i = 0; i < seconds.arraySize; i++) seconds.GetArrayElementAtIndex(i).objectReferenceValue = null;

            for (var i = 0; i < EffectOrder.Length; i++)
            {
                var symbol = EffectOrder[i];
                var id = SlotSymbols.Ids[(int)symbol];
                var board = Row(page, id, RowTop + i * 83.3f, 75f, "help2_" + id.ToLowerInvariant(), OneLine, RowLine);
                var card = board.Place("Card", 8f, 7f, 82f, 61f);
                Frame(card, Paper, Paper, 6f, 1f);
                SlotSymbolArt.Create(symbol, Rect("Symbol", card, new Vector2(0.07f, 0.02f), new Vector2(0.93f, 0.98f)));
                Image("Way", board.Rect, board, 97f, 28f, 17f, 19f, "Chevron", Cyan);
                if (symbol == SlotSymbol.White7 || symbol == SlotSymbol.Blue7 || symbol == SlotSymbol.Yellow7 || symbol == SlotSymbol.Bar)
                {
                    Image("Clock", board.Rect, board, 422f, 26.5f, 22f, 22f, "Clock", Icon);
                    var value = Number("Seconds", board.Place("Seconds Box", 446f, 19f, 50f, 37f), Vector2.zero, Vector2.one, 66f);
                    value.alignment = TextAlignmentOptions.Center;
                    seconds.GetArrayElementAtIndex((int)symbol).objectReferenceValue = value;
                    SecondsLabel(value);
                }

                var s = Stage.Window(board, 122f, 7f, 290f, 61f, "Back Symbol", 9f);
                switch (symbol)
                {
                    case SlotSymbol.Red7:
                        for (var n = 0; n < 3; n++) RedHit(s, n, 70f + n * 75f, 0f, 1f, 0.3f + n * 0.05f);
                        s.Finish(2.6f);
                        break;
                    case SlotSymbol.White7: White7(s); break;
                    case SlotSymbol.Blue7: Blue7(s); break;
                    case SlotSymbol.Green7: Green7(s); break;
                    case SlotSymbol.Yellow7: Yellow7(s); break;
                    case SlotSymbol.Bar: BarDemo(s); break;
                    default: CoinDemo(s); break;
                }
            }
        }

        // 赤7: 敵1体に爆発が当たり、HP が減る。
        private static void RedHit(Stage s, int index, float x, float y, float scale, float t)
        {
            var foe = s.Body("Enemy " + index, "foe", scale, out var gauge);
            Recoil(foe, x, y, t).At(1f, x, y);
            gauge.Bar(0f, 1f).Bar(t, 1f).Bar(t + 0.05f, 0.3f).Bar(0.96f, 0.3f).Bar(1f, 1f);
            var middle = y + 17f * scale;
            var burst = s.Move(s.Art("Burst " + index, "Burst", x, middle, 48f, 48f));
            burst.At(0f, x, middle, 0.3f, 0f).At(t - 0.02f, x, middle, 0.3f, 0f).At(t + 0.02f, x, middle).At(t + 0.16f, x, middle, 1.05f, 0f);
        }

        private static void White7(Stage s)
        {
            for (var i = 0; i < 3; i++)
            {
                var x = 90f + i * 75f;
                var foe = s.Body("Enemy " + i, "foe", 1f, out _);
                foe.At(0f, x, 0f, 1f, 0f).At(0.04f, x - 4f, 0f).At(0.25f, x - 20f, 0f).At(0.8f, x - 20f, 0f).At(0.95f, x - 34f, 0f).At(0.99f, x - 37f, 0f, 1f, 0f);
                foreach (var (name, art, w, h) in new[] { ("Cold", "Body foe ice", 1f, 1f), ("Ice", "Ice", 0.98f, 1.02f) })
                {
                    var ice = s.Raw(Picture(name, foe.Target, art));
                    ice.Span(0f, 0.5f, 0.5f, w, h, 0f).Span(0.25f, 0.5f, 0.5f, w * 1.1f, h * 1.05f, 0f).Span(0.28f, 0.5f, 0.5f, w * 1.1f, h * 1.05f)
                        .Span(0.33f, 0.5f, 0.5f, w, h).Span(0.8f, 0.5f, 0.5f, w, h).Span(0.84f, 0.5f, 0.5f, w, h, 0f);
                }
            }

            s.Finish(3.4f);
        }

        // spec 023: 青7が揃うと味方の攻撃が速くなる（はじめは間があき、青い矢印の後は続けて当たる）。
        private static void Blue7(Stage s)
        {
            float[] hits = { 0.12f, 0.42f, 0.54f, 0.66f, 0.78f, 0.9f };
            for (var i = 0; i < 2; i++)
            {
                var x = 74f + i * 14f;
                var mark = s.Move(s.Art("Fast " + i, "Chevron", x, 20f, 20f, 22f, Blue));
                mark.At(0f, x - 8f, 20f, 1f, 0f).At(0.28f, x - 8f, 20f, 1f, 0f).At(0.33f, x, 20f, 1.3f).At(0.4f, x, 20f)
                    .At(0.5f, x + 4f, 20f).At(0.6f, x, 20f).At(0.7f, x + 4f, 20f).At(0.8f, x, 20f).At(0.95f, x, 20f).At(1f, x, 20f, 1f, 0f);
            }

            Duel(s, 0.95f, 124f, 172f, 0.85f, 0.14f, hits);
            // 速くなった後は斬撃の残像を重ねる。
            for (var i = 1; i < 3; i++)
            {
                var x = 148f + i * 9f;
                var trail = s.Move(s.Art("Trail " + i, "Slash", x, 20f, 34f, 47.6f));
                trail.At(0f, x, 20f, 1f, 0f);
                for (var h = 1; h < hits.Length; h++)
                    trail.At(hits[h] - 0.01f, x - 4f, 20f, 0.8f, 0f).At(hits[h] + 0.01f, x, 20f, 1f, 0.8f).At(hits[h] + 0.05f, x + 3f, 20f, 1f, 0.7f).At(hits[h] + 0.09f, x + 6f, 20f, 1f, 0f);
            }

            s.Finish(3f);
        }

        private static void BarDemo(Stage s)
        {
            float[] hits = { 0.14f, 0.56f, 0.8f };
            var up = s.Move(s.Art("Up", "Up", 90f, 20f, 42f, 44f, Red));
            up.At(0f, 90f, 12f, 1f, 0f).At(0.32f, 90f, 12f, 1f, 0f).At(0.38f, 90f, 24f, 1.2f).At(0.44f, 90f, 20f).At(0.95f, 90f, 20f).At(1f, 90f, 20f, 1f, 0f);
            var ally = s.Body("Sword", "sword", 0.95f, out _);
            Strikes(s, ally, 116f, 0f, 138f, 0.8f, hits);
            var foe = s.Body("Enemy", "foe", 1f, out var gauge);
            Recoil(foe, 160f, 0f, hits).At(1f, 160f, 0f);
            gauge.Bar(0f, 1f).Bar(0.14f, 1f).Bar(0.17f, 0.88f).Bar(0.56f, 0.88f).Bar(0.6f, 0.5f).Bar(0.8f, 0.5f).Bar(0.84f, 0.12f).Bar(0.97f, 0.12f).Bar(1f, 1f);
            for (var i = 1; i < 3; i++)
            {
                var burst = s.Move(s.Art("Burst " + i, "Burst", 160f, 17f, 46f, 46f));
                burst.At(0f, 160f, 17f, 0.3f, 0f).At(hits[i] - 0.01f, 160f, 17f, 0.3f, 0f).At(hits[i] + 0.02f, 160f, 17f).At(hits[i] + 0.12f, 160f, 17f, 1.05f, 0f);
            }

            s.Finish(3f);
        }

        private static void Green7(Stage s)
        {
            string[] allies = { "tank", "sword", "archer" };
            for (var i = 0; i < 3; i++)
            {
                var x = 62f + i * 78f;
                var ally = s.Body("Ally " + i, allies[i], 0.95f, out var gauge);
                var t = 0.28f + i * 0.04f;
                ally.At(0f, x, 0f).At(t, x, 0f).At(t + 0.05f, x, 0f, 1.04f).At(t + 0.12f, x, 0f);
                gauge.Bar(0f, 0.3f).Bar(t, 0.3f).Bar(t + 0.2f, 1f).Bar(0.95f, 1f).Bar(1f, 0.3f);
                var px = x + 29f;
                var plus = s.Move(s.Art("Plus " + i, "Plus", px, 20f, 32f, 32f, Green));
                plus.At(0f, px, 12f, 0.8f, 0f).At(t, px, 12f, 0.8f, 0f).At(t + 0.06f, px, 20f, 1.1f).At(t + 0.3f, px, 28f).At(t + 0.42f, px, 32f, 1f, 0f);
            }

            s.Finish(2.8f);
        }

        private static void Yellow7(Stage s)
        {
            for (var i = 0; i < 3; i++)
            {
                var x = 84f + i * 75f;
                var foe = s.Body("Enemy " + i, "foe", 1f, out var gauge);
                foe.At(0f, x, 0f, 1f, 0f).At(0.04f, x - 1f, 0f).At(0.95f, x - 26f, 0f).At(0.99f, x - 27f, 0f, 1f, 0f);
                s.Raw(Picture("Poison", foe.Target, "Body foe poison")).Span(0f, 0.5f, 0.5f, 1f, 1f, 0f).Span(0.14f, 0.5f, 0.5f, 1f, 1f, 0f)
                    .Span(0.2f, 0.5f, 0.5f, 1f, 1f);
                gauge.Bar(0f, 1f);
                for (var b = 0; b < 4; b++)
                {
                    var t = 0.28f + b * 0.16f;
                    gauge.Bar(t, 1f - b * 0.2f).Bar(t + 0.03f, 0.8f - b * 0.2f);
                }

                for (var b = 0; b < 3; b++)
                {
                    var bubble = s.Raw(Picture("Bubble " + b, foe.Target, "Dot Round", Bubble));
                    var bx = 0.26f + b * 0.24f;
                    for (var n = 0; n < 2; n++)
                    {
                        var t = 0.22f + b * 0.08f + n * 0.34f;
                        bubble.Span(t, bx, 0.45f, 0.1f, 0.1f, 0f).Span(t + 0.03f, bx, 0.6f, 0.24f, 0.24f).Span(t + 0.2f, bx + 0.04f, 1.0f, 0.18f, 0.18f)
                            .Span(t + 0.24f, bx + 0.04f, 1.06f, 0.06f, 0.06f, 0f);
                    }
                }
            }

            s.Finish(3.2f);
        }

        // コインの図柄が揃う前は札束1つ、揃った後は3つ落ちる。
        private static void CoinDemo(Stage s)
        {
            float[] hits = { 0.12f, 0.6f };
            var ally = s.Body("Sword", "sword", 0.95f, out _);
            Strikes(s, ally, 84f, 0f, 106f, 0.8f, hits);
            var foe = s.Body("Enemy", "foe", 1f, out _);
            foe.At(0f, 128f, 0f).At(0.12f, 128f, 0f).At(0.18f, 136f, 2f, 0.7f, 0f).At(0.42f, 128f, 0f, 1f, 0f).At(0.47f, 128f, 0f).At(0.6f, 128f, 0f)
                .At(0.66f, 136f, 2f, 0.7f, 0f).At(0.95f, 128f, 0f, 1f, 0f).At(1f, 128f, 0f);
            var mark = s.Group("Coin Symbol", 32f, 24f, 44f, 44f);
            SlotSymbolArt.Create(SlotSymbol.Coin, mark);
            s.Move(mark).At(0f, 32f, 24f, 1f, 0f).At(0.36f, 32f, 24f, 0.5f, 0f).At(0.41f, 32f, 24f, 1.15f).At(0.46f, 32f, 24f).At(0.95f, 32f, 24f)
                .At(1f, 32f, 24f, 1f, 0f);
            Bill(s, "Bill 1", 168f, 0.14f, 0.36f);
            for (var i = 0; i < 3; i++) Bill(s, "Bill 2" + i, 168f + i * 34f, 0.62f + i * 0.02f, 0.95f);
            var up = s.Move(s.Art("Up", "Up", 270f, 16f, 34f, 36f, Green));
            up.At(0f, 270f, 10f, 1f, 0f).At(0.72f, 270f, 10f, 1f, 0f).At(0.77f, 270f, 24f, 1.15f).At(0.82f, 270f, 18f).At(0.93f, 270f, 18f).At(0.97f, 270f, 18f, 1f, 0f);
            s.Finish(3.4f);
        }

        private static void Bill(Stage s, string name, float x, float t, float end)
        {
            var bill = s.Move(s.Art(name, BillPath, x, 16f, 36f, 36f));
            bill.At(0f, 130f, 16f, 0.4f, 0f).At(t, 130f, 16f, 0.4f, 0f).At(t + 0.05f, (x + 130f) * 0.5f, 32f).At(t + 0.1f, x, 12f).At(t + 0.13f, x, 16f)
                .At(t + 0.16f, x, 12f).At(end - 0.04f, x, 12f).At(end, x, 18f, 1f, 0f);
        }

        // ---------------- 4. 味方 ----------------

        private static void BuildUnits(Area page, SerializedObject fields)
        {
            var units = CsvParser.Parse("units.csv", AssetDatabase.LoadAssetAtPath<TextAsset>(UnitsPath).text);
            var rows = fields.FindProperty("unitRows");
            var count = units.Rows.Count;
            rows.arraySize = count;
            var pitch = 583.2f / count;
            fields.FindProperty("rangeCellColor").colorValue = Rgb(255, 157, 38);
            fields.FindProperty("emptyCellColor").colorValue = Rgb(38, 52, 74);
            for (var i = 0; i < count; i++)
            {
                var id = units.Rows[i].Get("id");
                var high = units.Rows[i].Get("tile") == "high";
                var board = Row(page, $"Unit {i + 1}", RowTop + i * pitch, pitch - 8.3f, "help2_unit_" + id, OneLine, RowLine);
                var h = board.H;

                // 本人が、置く場所（地面・高台）に立つ。
                var portrait = Stage.Window(board, 8f, 8f, 88f, h - 16f, "Back Unit Card", 20f);
                var stand = high ? portrait.High(44f, 1.35f) : 0f;
                portrait.Still("Job Art", id, 44f, stand, 1.45f);

                var element = rows.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("bodyColor").colorValue = BodyColor(id);
                element.FindPropertyRelative("rangeArea").objectReferenceValue = board.Place("Range", 108f, 11f, 92f, 70f);

                var y = h - 41f;
                element.FindPropertyRelative("costText").objectReferenceValue = Chip(board, "Cost", 110f, y, 130f, BillPath, 27f, 27f, Color.white, out _);
                element.FindPropertyRelative("blockText").objectReferenceValue =
                    Chip(board, "Block", 248f, y, 112f, "Wall", 20f, 20f, Color.white, out var blockIcon);
                element.FindPropertyRelative("blockIcon").objectReferenceValue = blockIcon;
                var wait = Chip(board, "Cooldown", 368f, y, 128f, "Redo", 24f, 25.8f, Icon, out _);
                element.FindPropertyRelative("cooldownText").objectReferenceValue = wait;
                SecondsLabel(wait);

                var s = Stage.Window(board, 212f, 8f, 284f, 76f, "Back Unit", 12f);
                switch (id)
                {
                    case "tank": TankDemo(s); break;
                    case "sword": SwordDemo(s); break;
                    case "archer": ArcherDemo(s); break;
                    default: BufferDemo(s); break;
                }
            }
        }

        private static Color BodyColor(string id) => id switch
        {
            "tank" => Rgb(79, 127, 196),
            "sword" => Rgb(210, 72, 60),
            "archer" => Rgb(63, 165, 84),
            _ => Rgb(199, 139, 208),
        };

        // 印と数字の小さな札。
        private static TMP_Text Chip(Area board, string name, float x, float y, float w, string art, float iw, float ih, Color tint, out Graphic icon)
        {
            var chip = new Area(board.Place(name + " Chip", x, y, w, 34f), w, 34f);
            Frame(chip.Rect, ChipFill, ChipLine, 7f, 1.2f);
            icon = Image(name + " Icon", chip.Rect, chip, 21f - iw * 0.5f, 17f - ih * 0.5f, iw, ih, art, tint);
            var value = Number(name, chip.Rect, new Vector2(40f / w, 0.08f), new Vector2(1f - 12f / w, 0.92f), 56f);
            value.alignment = TextAlignmentOptions.Right;
            return value;
        }

        private static void TankDemo(Stage s)
        {
            var tank = s.Body("Tank", "tank", 1.25f, out var gauge);
            tank.At(0f, 62f, 0f).At(0.34f, 62f, 0f).At(0.37f, 58f, 0f).At(0.42f, 62f, 0f).At(0.6f, 62f, 0f).At(0.63f, 59f, 0f).At(0.68f, 62f, 0f)
                .At(0.8f, 62f, 0f).At(0.83f, 59f, 0f).At(0.88f, 62f, 0f);
            gauge.Bar(0f, 1f).Bar(0.35f, 1f).Bar(0.38f, 0.85f).Bar(0.61f, 0.85f).Bar(0.64f, 0.7f).Bar(0.81f, 0.7f).Bar(0.84f, 0.55f).Bar(0.97f, 0.55f).Bar(1f, 1f);
            for (var i = 0; i < 3; i++)
            {
                var start = i * 0.1f;
                var stop = 110f + i * 36f;
                var foe = s.Body("Enemy " + i, "foe", 1f, out _);
                foe.At(0f, 258f, 0f, 1f, 0f).At(start, 258f, 0f, 1f, 0f).At(start + 0.04f, 250f, 0f).At(0.35f + i * 0.04f, stop, 0f);
                if (i == 0) foe.At(0.58f, stop + 4f, 0f).At(0.61f, stop - 4f, 0f).At(0.66f, stop, 0f).At(0.78f, stop + 4f, 0f).At(0.81f, stop - 4f, 0f).At(0.86f, stop, 0f);
                foe.At(0.94f, stop, 0f).At(0.99f, stop, 0f, 1f, 0f);
            }

            s.Finish(3.4f);
        }

        private static void SwordDemo(Stage s)
        {
            float[] hits = { 0.4f, 0.56f, 0.72f };
            var ally = s.Body("Sword", "sword", 1.12f, out _);
            Strikes(s, ally, 92f, 0f, 118f, 0.95f, hits);
            var foe = s.Body("Enemy", "foe", 1.12f, out var gauge);
            foe.At(0f, 250f, 0f, 1f, 0f).At(0.04f, 236f, 0f).At(0.3f, 144f, 0f);
            foe.At(0.4f, 144f, 0f).At(0.43f, 150f, 0f).At(0.5f, 144f, 0f).At(0.56f, 144f, 0f).At(0.59f, 150f, 0f).At(0.66f, 144f, 0f)
                .At(0.72f, 144f, 0f).At(0.79f, 156f, 3f, 0.7f, 0f);
            Drain(gauge, 0.333f, hits);
            s.Finish(3f);
        }

        private static void ArcherDemo(Stage s)
        {
            var stand = s.High(48f, 1f);
            var archer = s.Body("Archer", "archer", 0.95f, out _);
            archer.At(0f, 48f, stand);
            foreach (var t in new[] { 0.16f, 0.36f, 0.62f }) archer.At(t - 0.02f, 48f, stand).At(t, 45f, stand).At(t + 0.06f, 48f, stand);
            var shadow = s.Move(s.Art("Shadow", "Shadow", 200f, 0f, 38f, 10f));
            shadow.At(0f, 246f, 0f, 1f, 0f).At(0.04f, 238f, 0f).At(0.46f, 160f, 0f).At(0.52f, 156f, 0f, 1f, 0f);
            var air = s.Body("Air", "fly", 0.95f, out var airGauge);
            air.At(0f, 246f, 22f, 1f, 0f).At(0.04f, 238f, 22f).At(0.15f, 218f, 19f).At(0.27f, 195f, 22f).At(0.29f, 200f, 22f).At(0.33f, 188f, 21f)
                .At(0.46f, 160f, 22f).At(0.52f, 166f, 16f, 0.6f, 0f);
            airGauge.Bar(0f, 1f).Bar(0.27f, 1f).Bar(0.29f, 0.5f).Bar(0.46f, 0.5f).Bar(0.48f, 0f);
            var foe = s.Body("Ground", "foe", 0.95f, out var gauge);
            foe.At(0f, 262f, 0f, 1f, 0f).At(0.12f, 262f, 0f, 1f, 0f).At(0.18f, 256f, 0f).At(0.72f, 190f, 0f).At(0.74f, 196f, 0f).At(0.78f, 188f, 0f)
                .At(0.94f, 172f, 0f).At(0.99f, 168f, 0f, 1f, 0f);
            gauge.Bar(0f, 1f).Bar(0.72f, 1f).Bar(0.75f, 0.5f);
            Shot(s, "Arrow 1", 66f, stand + 16f, 192f, 36f, 0.16f, 0.27f, Arrow);
            Shot(s, "Arrow 2", 66f, stand + 16f, 158f, 36f, 0.36f, 0.46f, Arrow);
            Shot(s, "Arrow 3", 66f, stand + 16f, 184f, 16f, 0.62f, 0.72f, Arrow);
            s.Finish(3.4f);
        }

        private static void BufferDemo(Stage s)
        {
            var stand = s.High(48f, 1f);
            s.Body("Buffer", "buffer", 0.9f, out _).At(0f, 48f, stand).At(0.24f, 48f, stand).At(0.29f, 48f, stand, 1.1f).At(0.36f, 48f, stand);
            Shot(s, "Power 1", 66f, stand + 14f, 128f, 24f, 0.29f, 0.38f, BuffShot);
            Shot(s, "Power 2", 66f, stand + 14f, 128f, 24f, 0.32f, 0.41f, BuffShot);
            float[] hits = { 0.12f, 0.56f, 0.8f };
            var up = s.Move(s.Art("Up", "Up", 122f, 20f, 40f, 42f, Green));
            up.At(0f, 122f, 12f, 1f, 0f).At(0.38f, 122f, 12f, 1f, 0f).At(0.43f, 122f, 26f, 1.2f).At(0.48f, 122f, 22f).At(0.95f, 122f, 22f).At(1f, 122f, 22f, 1f, 0f);
            var ally = s.Body("Sword", "sword", 1.05f, out _);
            Strikes(s, ally, 148f, 0f, 172f, 0.9f, hits);
            var foe = s.Body("Enemy", "foe", 1.05f, out var gauge);
            Recoil(foe, 196f, 0f, hits).At(1f, 196f, 0f);
            gauge.Bar(0f, 1f).Bar(0.12f, 1f).Bar(0.15f, 0.85f).Bar(0.56f, 0.85f).Bar(0.6f, 0.5f).Bar(0.8f, 0.5f).Bar(0.84f, 0.15f).Bar(0.97f, 0.15f).Bar(1f, 1f);
            s.Finish(3.2f);
        }

        // ---------------- 5. 敵 ----------------

        private static void BuildEnemies(Area page)
        {
            float[] scales = { 1.15f, 1.25f, 1.25f, 1.2f, 0.86f, 0.75f };
            for (var i = 0; i < EnemyIds.Length; i++)
            {
                var id = EnemyIds[i];
                var board = Row(page, id, RowTop + i * 97.2f, 89f, "help2_enemy_" + id, OneLine, i >= 4 ? BossLine : RowLine);
                var portrait = Stage.Window(board, 8f, 8f, 92f, 73f, "Back Enemy Card", 12f);
                if (id == "air") portrait.Art("Shadow", "Shadow", 46f, 0f, 50f, 11f);
                portrait.Still("Art", EnemyBodies[i], 46f, id == "air" ? 14f : 0f, scales[i]);
                var s = Stage.Window(board, 110f, 8f, 386f, 73f, "Back Enemy", 11f);
                switch (id)
                {
                    case "melee": MeleeDemo(s); break;
                    case "ranged": RangedDemo(s); break;
                    case "air": AirDemo(s); break;
                    case "heavy": HeavyDemo(s); break;
                    case "mid_boss": MidBossDemo(s); break;
                    default: FinalBossDemo(s); break;
                }
            }
        }

        private static void MeleeDemo(Stage s)
        {
            float[] hits = { 0.5f, 0.68f, 0.86f };
            var tank = s.Body("Tank", "tank", 1.15f, out var gauge);
            tank.At(0f, 130f, 0f);
            foreach (var t in hits) tank.At(t, 130f, 0f).At(t + 0.03f, 125f, 0f).At(t + 0.08f, 130f, 0f);
            Drain(gauge, 0.15f, hits);
            var foe = s.Body("Enemy", "foe", 1.15f, out _);
            foe.At(0f, 350f, 0f, 1f, 0f).At(0.04f, 334f, 0f).At(0.42f, 178f, 0f);
            foreach (var t in hits) foe.At(t - 0.04f, 183f, 0f).At(t, 172f, 0f).At(t + 0.06f, 178f, 0f);
            foe.At(0.95f, 178f, 0f).At(0.99f, 178f, 0f, 1f, 0f);
            s.Finish(3.2f);
        }

        private static void RangedDemo(Stage s)
        {
            var stand = s.High(84f, 1f);
            var archer = s.Body("Archer", "archer", 0.95f, out var gauge);
            archer.At(0f, 84f, stand);
            foreach (var t in new[] { 0.52f, 0.8f }) archer.At(t, 84f, stand).At(t + 0.03f, 79f, stand).At(t + 0.08f, 84f, stand);
            gauge.Bar(0f, 1f).Bar(0.52f, 1f).Bar(0.55f, 0.7f).Bar(0.8f, 0.7f).Bar(0.83f, 0.4f).Bar(0.97f, 0.4f).Bar(1f, 1f);
            var foe = s.Body("Enemy", "shot", 1.1f, out _);
            foe.At(0f, 350f, 0f, 1f, 0f).At(0.04f, 342f, 0f).At(0.3f, 280f, 0f);
            foreach (var t in new[] { 0.38f, 0.66f }) foe.At(t - 0.02f, 280f, 0f).At(t, 285f, 0f).At(t + 0.06f, 280f, 0f);
            foe.At(0.95f, 280f, 0f).At(0.99f, 280f, 0f, 1f, 0f);
            Shot(s, "Shot 1", 260f, 18f, 100f, stand + 14f, 0.38f, 0.52f, EnemyShot);
            Shot(s, "Shot 2", 260f, 18f, 100f, stand + 14f, 0.66f, 0.8f, EnemyShot);
            s.Finish(3.2f);
        }

        private static void AirDemo(Stage s)
        {
            var stand = s.High(50f, 1f);
            var archer = s.Body("Archer", "archer", 0.9f, out _);
            archer.At(0f, 50f, stand);
            foreach (var t in new[] { 0.4f, 0.66f }) archer.At(t - 0.02f, 50f, stand).At(t, 47f, stand).At(t + 0.06f, 50f, stand);
            s.Body("Tank", "tank", 0.72f, out _).At(0f, 214f, 0f);
            s.Move(s.Art("Shadow", "Shadow", 340f, 0f, 38f, 10f)).At(0f, 350f, 0f, 1f, 0f).At(0.05f, 337f, 0f).At(0.78f, 137f, 0f).At(0.85f, 130f, 0f, 1f, 0f);
            var air = s.Body("Air", "fly", 0.8f, out var gauge);
            air.At(0f, 350f, 29f, 1f, 0f).At(0.05f, 337f, 29f).At(0.25f, 282f, 29f).At(0.42f, 236f, 29f).At(0.52f, 208f, 29f).At(0.54f, 212f, 29f).At(0.65f, 173f, 29f)
                .At(0.78f, 137f, 29f).At(0.85f, 142f, 20f, 0.6f, 0f);
            gauge.Bar(0f, 1f).Bar(0.52f, 1f).Bar(0.55f, 0.5f).Bar(0.78f, 0.5f).Bar(0.8f, 0f);
            Shot(s, "Arrow 1", 68f, stand + 14f, 200f, 39f, 0.4f, 0.52f, Arrow);
            Shot(s, "Arrow 2", 68f, stand + 14f, 134f, 39f, 0.66f, 0.78f, Arrow);
            s.Finish(3.6f);
        }

        // 弓の矢は盾ではじけてほとんど減らず、剣は普通に効く。
        private static void HeavyDemo(Stage s)
        {
            float[] hits = { 0.56f, 0.76f };
            var stand = s.High(50f, 1f);
            s.Body("Archer", "archer", 0.9f, out _).At(0f, 50f, stand).At(0.1f, 50f, stand).At(0.12f, 47f, stand).At(0.18f, 50f, stand);
            var ally = s.Body("Sword", "sword", 1f, out _);
            Strikes(s, ally, 140f, 0f, 163f, 0.85f, hits);
            var foe = s.Body("Heavy", "heavy", 1.1f, out var gauge);
            foe.At(0f, 350f, 0f, 1f, 0f).At(0.04f, 338f, 0f).At(0.24f, 262f, 0f).At(0.37f, 262f, 0f).At(0.49f, 190f, 0f);
            foreach (var t in hits) foe.At(t, 190f, 0f).At(t + 0.03f, 194f, 0f).At(t + 0.09f, 190f, 0f);
            foe.At(0.95f, 190f, 0f).At(0.99f, 190f, 0f, 1f, 0f);
            gauge.Bar(0f, 1f).Bar(0.24f, 1f).Bar(0.26f, 0.94f).Bar(0.56f, 0.94f).Bar(0.59f, 0.72f).Bar(0.76f, 0.72f).Bar(0.79f, 0.5f);
            Shot(s, "Arrow", 68f, stand + 14f, 236f, 22f, 0.12f, 0.24f, Arrow);
            // はね返る矢
            Shot(s, "Bounce", 236f, 22f, 206f, 44f, 0.245f, 0.36f, Arrow);
            for (var i = 0; i < 3; i++)
            {
                var y = 34f - i * 13f;
                var spark = s.Move(s.Box("Spark " + i, 228f, y, 14f, 3f, Color.white));
                spark.Angle(-35f + i * 35f).At(0f, 230f, y, 0.4f, 0f).At(0.235f, 230f, y, 0.4f, 0f).At(0.25f, 226f, y, 1.1f).At(0.32f, 222f, y).At(0.37f, 218f, y, 0.8f, 0f);
            }
            s.Finish(3.4f);
        }

        // 止める枠を2つ使う。
        private static void MidBossDemo(Stage s)
        {
            var tank = s.Body("Tank", "tank", 0.98f, out _);
            tank.At(0f, 132f, 0f).At(0.46f, 132f, 0f).At(0.49f, 124f, 0f).At(0.56f, 132f, 0f);
            for (var i = 0; i < 3; i++)
            {
                var x = 115f + i * 17f;
                Frame(s.Place("Block " + i, x, 48f, 14f, 12f), Rgb(223, 230, 240), Rgb(127, 138, 156), 2f, 1.2f);
                if (i == 2) continue;
                var used = s.Move(s.Box("Used " + i, x, 48f, 14f, 12f, Red));
                used.At(0f, x, 48f, 1f, 0f).At(0.46f + i * 0.04f, x, 48f, 1f, 0f).At(0.49f + i * 0.04f, x, 48f, 1.25f).At(0.55f + i * 0.04f, x, 48f)
                    .At(0.94f, x, 48f).At(0.99f, x, 48f, 1f, 0f);
            }

            var boss = s.Body("Boss", "mid", 0.74f, out _);
            boss.At(0f, 345f, 0f, 1f, 0f).At(0.04f, 332f, 0f).At(0.46f, 180f, 0f).At(0.5f, 184f, 0f).At(0.55f, 180f, 0f).At(0.94f, 180f, 0f).At(0.99f, 180f, 0f, 1f, 0f);
            s.Finish(3.4f);
        }

        // 止めるのに枠を3つ使う。前半はタンク、後半は3段まで強化した剣士（spec 037 FR-002）が止める。どちらも周りの味方ごと攻撃される。
        private static void FinalBossDemo(Stage s)
        {
            const float front = 148f;
            const float behind = 56f;
            const float stop = 202f;
            const float markY = 49f;
            float[] starts = { 0f, 0.5f };
            string[] blockers = { "tank", "sword" };

            for (var i = 0; i < 3; i++)
            {
                Frame(s.Place("Block " + i, front + (i - 1) * 17f, markY, 14f, 12f), Rgb(223, 230, 240), Rgb(127, 138, 156), 2f, 1.2f);
            }

            for (var p = 0; p < 2; p++)
            {
                FinalBossAlly(s, blockers[p] + " Front", blockers[p], front, starts[p]);
                FinalBossAlly(s, blockers[1 - p] + " Behind", blockers[1 - p], behind, starts[p]);
            }

            for (var i = 0; i < 3; i++)
            {
                var x = front + (i - 1) * 17f;
                var used = s.Move(s.Box("Used " + i, x, markY, 14f, 12f, Red));
                foreach (var t in starts)
                {
                    var on = t + 0.2f + i * 0.02f;
                    used.At(t, x, markY, 1f, 0f).At(on, x, markY, 1f, 0f).At(on + 0.015f, x, markY, 1.25f).At(on + 0.045f, x, markY)
                        .At(t + 0.46f, x, markY).At(t + 0.485f, x, markY, 1f, 0f);
                }
            }

            // 後半の剣士の強化の段（5段のうち3段）。札の強化の面と同じ印。
            var level = s.Group("Level", 95f, markY, 52f, 14f);
            var marks = new Area(level, 52f, 14f);
            Image("Arrow", level, marks, 0f, 0f, 14f, 14f, GuiKit.HudArt + "/Upgrade.png", Gold);
            for (var i = 0; i < 5; i++)
            {
                var pip = marks.Place("Pip " + i, 17f + i * 7f, 2.5f, 5f, 9f).gameObject.AddComponent<Image>();
                pip.color = i < 3 ? Gold : Dim;
                pip.raycastTarget = false;
            }

            s.Move(level).At(0f, 95f, markY, 1f, 0f).At(0.5f, 95f, markY, 1f, 0f).At(0.525f, 95f, markY, 1.2f).At(0.56f, 95f, markY)
                .At(0.96f, 95f, markY).At(0.985f, 95f, markY, 1f, 0f);

            var boss = s.Body("Boss", "boss", 0.64f, out _);
            var sweep = s.Move(s.Art("Sweep", "Sweep", 124f, 24f, 165f, 62f));
            foreach (var t in starts)
            {
                var hit = t + 0.35f;
                boss.At(t, 345f, 0f, 1f, 0f).At(t + 0.025f, 332f, 0f).At(t + 0.2f, stop, 0f).At(hit - 0.05f, stop, 0f).At(hit - 0.02f, stop + 10f, 0f)
                    .At(hit, stop - 10f, 0f).At(hit + 0.06f, stop, 0f).At(t + 0.46f, stop, 0f).At(t + 0.485f, stop, 0f, 1f, 0f);
                sweep.At(t, 132f, 24f, 0.8f, 0f).At(hit - 0.015f, 132f, 24f, 0.8f, 0f).At(hit, 124f, 24f).At(hit + 0.025f, 114f, 24f)
                    .At(hit + 0.06f, 110f, 24f, 1f, 0f);
            }

            for (var i = 0; i < 2; i++)
            {
                var x = i == 0 ? behind : front;
                var burst = s.Move(s.Art("Burst " + i, "Burst", x, 20f, 46f, 46f));
                foreach (var t in starts)
                {
                    var hit = t + 0.35f;
                    burst.At(t, x, 20f, 0.3f, 0f).At(hit, x, 20f, 0.3f, 0f).At(hit + 0.015f, x, 20f).At(hit + 0.065f, x, 20f, 1.05f, 0f);
                }
            }

            s.Finish(7f);
        }

        // 1周の半分（start から 0.5）だけ出て、ボスの攻撃を1回受ける味方。
        private static void FinalBossAlly(Stage s, string name, string kind, float x, float start)
        {
            var hit = start + 0.35f;
            var ally = s.Body(name, kind, 0.78f, out var gauge);
            if (start > 0f) ally.At(0f, x, 0f, 1f, 0f);
            ally.At(start, x, 0f, 1f, 0f).At(start + 0.025f, x, 0f).At(hit, x, 0f).At(hit + 0.015f, x - 7f, 0f).At(hit + 0.05f, x, 0f)
                .At(start + 0.46f, x, 0f).At(start + 0.485f, x, 0f, 1f, 0f);
            gauge.Bar(0f, 1f).Bar(hit, 1f).Bar(hit + 0.015f, 0.6f);
        }

        // ---------------- 動きの部品 ----------------

        // 味方が踏み込んで斬る（hits の時刻に当たる）。slashX は斬撃の光の位置。
        private static void Strikes(Stage s, Actor ally, float x, float y, float slashX, float size, params float[] hits)
        {
            ally.At(0f, x, y);
            var slash = s.Move(s.Art("Slash", "Slash", slashX, y + 20f, 40f * size, 56f * size));
            slash.At(0f, slashX, y + 20f, 0.7f, 0f);
            foreach (var t in hits)
            {
                ally.At(t - 0.05f, x, y).At(t - 0.03f, x - 3f, y).At(t, x + 7f, y).At(t + 0.065f, x, y);
                slash.At(t - 0.02f, slashX - 4f, y + 20f, 0.7f, 0f).At(t, slashX, y + 20f).At(t + 0.03f, slashX + 4f, y + 20f).At(t + 0.07f, slashX + 7f, y + 20f, 0.95f, 0f);
            }
        }

        private static Actor Recoil(Actor foe, float x, float y, params float[] hits)
        {
            foe.At(0f, x, y);
            foreach (var t in hits) foe.At(t, x, y).At(t + 0.02f, x + 6f, y).At(t + 0.06f, x, y);
            return foe;
        }

        private static void Drain(Actor gauge, float part, params float[] hits)
        {
            var left = 1f;
            gauge.Bar(0f, left);
            foreach (var t in hits)
            {
                gauge.Bar(t, left);
                left = Mathf.Max(0f, left - part);
                gauge.Bar(t + 0.03f, left);
            }
        }

        private static void Duel(Stage s, float scale, float allyX, float foeX, float slash, float part, float[] hits)
        {
            var ally = s.Body("Sword", "sword", scale, out _);
            Strikes(s, ally, allyX, 0f, (allyX + foeX) * 0.5f, slash, hits);
            var foe = s.Body("Enemy", "foe", 1f, out var gauge);
            Recoil(foe, foeX, 0f, hits).At(1f, foeX, 0f);
            Drain(gauge, part, hits);
            gauge.Bar(0.97f, 1f - part * hits.Length).Bar(1f, 1f);
        }

        // (x0, y0) から (x1, y1) へ飛ぶ光の弾と、薄い尾。
        private static void Shot(Stage s, string name, float x0, float y0, float x1, float y1, float t0, float t1, Color color)
        {
            for (var i = 2; i >= 0; i--)
            {
                var lag = i * 0.012f;
                var size = 22f - i * 5f;
                var alpha = 1f - i * 0.3f;
                var dot = s.Move(s.Art(name + (i > 0 ? " Tail " + i : ""), "Dot", x0, y0, size, size, color));
                dot.At(0f, x0, y0, 1f, 0f).At(t0 + lag, x0, y0, 1f, 0f).At(t0 + lag + 0.005f, x0, y0, 1f, alpha).At(t1 + lag, x1, y1, 1f, alpha)
                    .At(t1 + lag + 0.01f, x1, y1, 1f, 0f);
            }
        }

        // ---------------- 低レベルの部品 ----------------

        private static Color Rgb(int r, int g, int b) => new Color(r / 255f, g / 255f, b / 255f);

        private static void Frame(RectTransform rect, Color fill, Color line, float radius, float width)
        {
            var frame = rect.gameObject.AddComponent<NeonFrame>();
            frame.color = fill;
            frame.raycastTarget = false;
            frame.Configure(radius * U, width * U, line, 0f, 0f, 0f, 0f);
        }

        // 中が透明で光る枠。
        private static void Glow(RectTransform rect, Color line, float radius, float width)
        {
            var frame = rect.gameObject.AddComponent<NeonFrame>();
            frame.color = Color.clear;
            frame.raycastTarget = false;
            frame.Configure(radius * U, width * U, line, 6f * U, 0.7f, 0f, 0f);
        }

        internal static RectTransform Rect(string name, RectTransform parent, Vector2 anchorMin, Vector2 anchorMax)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.gameObject.layer = parent.gameObject.layer;
            rect.SetParent(parent, false);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        private static Image Picture(string name, RectTransform parent, string art) => Picture(name, parent, art, Color.white);

        // 親いっぱいの絵（縦横比は保つ）。
        private static Image Picture(string name, RectTransform parent, string art, Color tint)
        {
            var image = Rect(name, parent, Vector2.zero, Vector2.one).gameObject.AddComponent<Image>();
            Paint(image, art, tint);
            image.preserveAspect = true;
            return image;
        }

        private static Image Image(string name, RectTransform parent, Area area, float x, float y, float w, float h, string art, Color tint)
        {
            var image = area.Place(name, x, y, w, h).gameObject.AddComponent<Image>();
            Paint(image, art, tint);
            return image;
        }

        private static void Paint(Image image, string art, Color tint)
        {
            image.sprite = Sprite(art);
            image.color = tint;
            image.raycastTarget = false;
        }

        private static Sprite Sprite(string art)
        {
            var path = art.StartsWith("Assets/") ? art : $"{ArtFolder}/{art}.png";
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null) throw new System.InvalidOperationException($"絵がない: {path}");
            return sprite;
        }

        private static void ImportArt()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { ArtFolder }))
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid));
                if (importer.textureType == TextureImporterType.Sprite && importer.textureCompression == TextureImporterCompression.Uncompressed) continue;
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = true; // 縮めて出すときのぎざぎざを防ぐ
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.textureCompression = TextureImporterCompression.Uncompressed; // 圧縮すると印の周りに点のごみが出る
                importer.SaveAndReimport();
            }
        }

        private static TextMeshProUGUI Number(string name, RectTransform parent, Vector2 anchorMin, Vector2 anchorMax, float size)
        {
            var text = Rect(name, parent, anchorMin, anchorMax).gameObject.AddComponent<TextMeshProUGUI>();
            text.font = _numbers;
            text.text = "0";
            text.color = Color.white;
            text.enableAutoSizing = true;
            text.fontSizeMin = 20f;
            text.fontSizeMax = size;
            text.alignment = TextAlignmentOptions.Left;
            text.raycastTarget = false;
            return text;
        }

        /// <summary>見本px で部品を置く台（左上が原点、y は下向き）。</summary>
        private sealed class Area
        {
            public Area(RectTransform rect, float w, float h)
            {
                Rect = rect;
                W = w;
                H = h;
            }

            public RectTransform Rect { get; }
            public float W { get; }
            public float H { get; }

            public RectTransform Place(string name, float x, float y, float w, float h)
            {
                var rect = HelpRebuildSetup.Rect(name, Rect, Vector2.zero, Vector2.one);
                Fit(rect, x, y, w, h);
                return rect;
            }

            public void Fit(RectTransform rect, float x, float y, float w, float h)
            {
                rect.anchorMin = new Vector2(x / W, 1f - (y + h) / H);
                rect.anchorMax = new Vector2((x + w) / W, 1f - y / H);
                rect.offsetMin = rect.offsetMax = Vector2.zero;
            }
        }

        // ---------------- 動く図の組み立て ----------------

        /// <summary>動く図の舞台。座標は見本px で、x は左から、y は床の線（足元）からの高さ。部品は中心で置く（体は足元で置く）。</summary>
        private sealed class Stage
        {
            private readonly List<HelpDemo.Track> _tracks = new List<HelpDemo.Track>();
            private readonly float _w;
            private readonly float _h;
            private readonly float _floor;

            private Stage(RectTransform rect, float w, float h, float floor)
            {
                Rect = rect;
                _w = w;
                _h = h;
                _floor = floor;
            }

            public RectTransform Rect { get; }

            /// <summary>街と床のある窓。floor は窓の下端から床の線まで。</summary>
            public static Stage Window(Area area, float x, float y, float w, float h, string back, float floor)
            {
                var rect = area.Place("Window", x, y, w, h);
                rect.gameObject.AddComponent<RectMask2D>();
                Picture("City", rect, back).preserveAspect = false;
                return new Stage(rect, w, h, floor);
            }

            /// <summary>行全体を舞台にする（地の絵なし、y は行の下端から）。</summary>
            public static Stage Bare(Area board) => new Stage(board.Place("Stage", 0f, 0f, board.W, board.H), board.W, board.H, 0f);

            private Vector2 Point(float x, float y) => new Vector2(x / _w, (_floor + y) / _h);

            private Vector2 Size(float w, float h) => new Vector2(w / _w, h / _h);

            public RectTransform Place(string name, float x, float y, float w, float h)
            {
                var half = Size(w, h) * 0.5f;
                return HelpRebuildSetup.Rect(name, Rect, Point(x, y) - half, Point(x, y) + half);
            }

            public Image Art(string name, string art, float x, float y, float w, float h) => Art(name, art, x, y, w, h, Color.white);

            public Image Art(string name, string art, float x, float y, float w, float h, Color tint)
            {
                var image = Place(name, x, y, w, h).gameObject.AddComponent<Image>();
                Paint(image, art, tint);
                return image;
            }

            public Image Box(string name, float x, float y, float w, float h, Color color)
            {
                var image = Place(name, x, y, w, h).gameObject.AddComponent<Image>();
                image.color = color;
                image.raycastTarget = false;
                return image;
            }

            public RectTransform Panel(string name, float x, float y, float w, float h, Color fill, Color line, float radius, float width)
            {
                var rect = Place(name, x, y, w, h);
                Frame(rect, fill, line, radius, width);
                return rect;
            }

            /// <summary>いくつかの絵をまとめる入れ物（CanvasGroup で一緒に消せる）。</summary>
            public RectTransform Group(string name, float x, float y, float w, float h)
            {
                var rect = Place(name, x, y, w, h);
                rect.gameObject.AddComponent<CanvasGroup>();
                return rect;
            }

            /// <summary>高台を置き、上に立つ体の足元の高さを返す。</summary>
            public float High(float x, float scale)
            {
                Art("High", "High", x, -2f + 15f * scale, 50f * scale, 32f * scale);
                return 24f * scale - 2f;
            }

            /// <summary>動かない体（左の列の本人の絵）。</summary>
            public void Still(string name, string kind, float x, float y, float scale)
            {
                var size = Bodies[kind];
                Art(name, "Body " + kind, x, y + (size.y * 0.5f - Foot) * scale, size.x * scale, size.y * scale);
            }

            /// <summary>体と HP バー。Actor.At の位置は足元の中心。</summary>
            public Actor Body(string name, string kind, float scale, out Actor gauge)
            {
                var size = Bodies[kind];
                var w = size.x * scale;
                var h = size.y * scale;
                var group = Group(name, 0f, 0f, w, h);
                Picture("Art", group, "Body " + kind);
                var ally = kind == "tank" || kind == "sword" || kind == "archer" || kind == "buffer";
                var half = size.z / size.x * 0.5f;
                var back = HelpRebuildSetup.Rect("Gauge", group, new Vector2(0.5f - half, 1f + 1f / h), new Vector2(0.5f + half, 1f + 5f / h));
                back.gameObject.AddComponent<Image>().color = new Color(0.02f, 0.03f, 0.05f);
                back.GetComponent<Image>().raycastTarget = false;
                var fill = HelpRebuildSetup.Rect("Fill", back, Vector2.zero, Vector2.one).gameObject.AddComponent<Image>();
                fill.color = ally ? Cyan : Red;
                fill.raycastTarget = false;
                gauge = Raw(fill).Bar(0f, 1f);
                return Add(group, null, group.GetComponent<CanvasGroup>(), w, h, h * 0.5f - Foot * scale, false);
            }

            /// <summary>置いた大きさのまま、位置と倍率を動かす。</summary>
            public Actor Move(Graphic graphic)
            {
                var size = Units(graphic.rectTransform);
                return Add(graphic.rectTransform, graphic, null, size.x, size.y, 0f, false);
            }

            public Actor Move(RectTransform group)
            {
                var size = Units(group);
                return Add(group, null, group.GetComponent<CanvasGroup>(), size.x, size.y, 0f, false);
            }

            private Vector2 Units(RectTransform rect) => Vector2.Scale(rect.anchorMax - rect.anchorMin, new Vector2(_w, _h));

            /// <summary>親の矩形の割合のまま動かす（入れ物の中の部品）。</summary>
            public Actor Raw(Graphic graphic) => Add(graphic.rectTransform, graphic, null, 1f, 1f, 0f, true);

            public Actor Raw(RectTransform rect) => Add(rect, null, null, 1f, 1f, 0f, true);

            /// <summary>縦の棒: 時刻 t に下端 bottom〜上端 top（幅は置いたまま）。</summary>
            public void Tall(Actor bar, float t, float x, float bottom, float top)
            {
                var p = Point(x, (bottom + top) * 0.5f);
                bar.Span(t, p.x, p.y, Size(11f, 0f).x, Size(0f, top - bottom).y);
            }

            private Actor Add(RectTransform target, Graphic graphic, CanvasGroup group, float w, float h, float lift, bool raw)
            {
                var track = new HelpDemo.Track { target = target, graphic = graphic, group = group };
                _tracks.Add(track);
                return new Actor(this, track, w, h, lift, raw, graphic != null ? graphic.color : Color.white);
            }

            public void Finish(float period) => Rect.gameObject.AddComponent<HelpDemo>().Configure(period, _tracks.ToArray());

            public Vector2 ToPoint(float x, float y) => Point(x, y);

            public Vector2 ToSize(float w, float h) => Size(w, h);
        }

        private sealed class Actor
        {
            private readonly Stage _stage;
            private readonly HelpDemo.Track _track;
            private readonly List<HelpDemo.Key> _keys = new List<HelpDemo.Key>();
            private readonly float _w;
            private readonly float _h;
            private readonly float _lift;
            private readonly bool _raw;
            private readonly Color _color;
            private float _angle;

            public Actor(Stage stage, HelpDemo.Track track, float w, float h, float lift, bool raw, Color color)
            {
                _stage = stage;
                _track = track;
                _w = w;
                _h = h;
                _lift = lift;
                _raw = raw;
                _color = color;
            }

            public RectTransform Target => _track.target;

            /// <summary>以降のキーの回転。</summary>
            public Actor Angle(float angle)
            {
                _angle = angle;
                return this;
            }

            /// <summary>時刻 t に (x, y)（体は足元、ほかは中心）、大きさ ×scale、透明度 ×alpha。</summary>
            public Actor At(float t, float x, float y, float scale = 1f, float alpha = 1f)
            {
                if (_raw) throw new System.InvalidOperationException($"{_track.target.name}: 割合で動かす部品には Span を使う");
                return Push(t, _stage.ToPoint(x, y + _lift * scale), _stage.ToSize(_w * scale, _h * scale), alpha);
            }

            /// <summary>親の割合で、時刻 t に中心 (x, y)・大きさ (w, h)・透明度 alpha。</summary>
            public Actor Span(float t, float x, float y, float w, float h, float alpha = 1f) =>
                Push(t, new Vector2(x, y), new Vector2(w, h), alpha);

            /// <summary>ゲージの中身: 時刻 t に左から fraction の長さ。</summary>
            public Actor Bar(float t, float fraction)
            {
                if (_keys.Count == 1 && _keys[0].time >= t) _keys.Clear();
                return Push(t, new Vector2(fraction * 0.5f, 0.5f), new Vector2(fraction, 1f), 1f);
            }

            private Actor Push(float t, Vector2 position, Vector2 size, float alpha)
            {
                if (_keys.Count > 0 && _keys[_keys.Count - 1].time > t + 0.0001f)
                {
                    throw new System.InvalidOperationException($"{_track.target.name}: 時刻が戻っている（{_keys[_keys.Count - 1].time} → {t}）");
                }

                var color = _color;
                color.a *= alpha;
                _keys.Add(new HelpDemo.Key { time = t, position = position, size = size, color = color, angle = _angle });
                _track.keys = _keys.ToArray();
                return this;
            }
        }
    }
}
