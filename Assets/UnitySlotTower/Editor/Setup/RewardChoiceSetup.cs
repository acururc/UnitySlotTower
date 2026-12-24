using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnitySlotTower.Battle;
using UnitySlotTower.Core.Run;
using UnitySlotTower.Core.Slot;
using UnitySlotTower.Flow;
using UnitySlotTower.Slot;
using UnitySlotTower.Ui;

namespace UnitySlotTower.Editor.Setup
{
    /// <summary>
    /// ステージクリアの報酬の3択（spec 019 T007・T011、G-11）を Game シーンに作り、RunController と BattleController（run_rewards.csv）に
    /// つないで保存する。札は上げる図柄と下げる図柄の絵・揃う割合（いま ▶ 後の %）で、見た目は spec 028 FR-006 の案 A。何度実行しても作り直して同じ結果になる。
    /// </summary>
    internal static class RewardChoiceSetup
    {
        private const string RootName = "Reward Choice Screen";
        private const string InputActionsPath = "Assets/InputSystem_Actions.inputactions";
        private const string TablesPath = "Assets/UnitySlotTower/Data/Tables/";

        // 半透明はリニア色空間でも見本どおりに見えるよう補正する。
        private static readonly Color PanelColor = new Color(4f / 255f, 6f / 255f, 12f / 255f, NeonFrame.DarkAlpha(0.78f));
        private static readonly Color DownFill = GuiKit.Hex("170a10");
        // 下げる図柄は色を落とす（見本の saturate .55 brightness .85 の代わり）。
        private static readonly Color DimSymbol = new Color(0.72f, 0.72f, 0.74f, 1f);

        // 札の上の面は、上げる図柄の色を暗い地へこの割合で混ぜた色。
        private const float FaceAmount = 0.5f;
        // 増える数字・▲の印の色と、減る数字・▼の印の色（spec 028 FR-004・FR-006）。
        private static readonly Color GainColor = new Color(0.427f, 1f, 0.541f);
        private static readonly Color LossColor = new Color(1f, 0.42f, 0.37f);
        private static readonly Color UpBadge = new Color(0.12f, 0.62f, 0.27f);
        private static readonly Color UpRing = new Color(0.725f, 1f, 0.792f);
        private static readonly Color DownBadge = new Color(0.70f, 0.2f, 0.165f);
        private static readonly Color DownRing = new Color(1f, 0.76f, 0.733f);

        [MenuItem("Tools/UnitySlotTower/Setup/Reward Choice Screen (spec 019)")]
        private static void Build()
        {
            var root = GameObject.Find("Portrait Root")?.GetComponent<RectTransform>();
            var battle = Object.FindAnyObjectByType<BattleController>(FindObjectsInactive.Include);
            var run = Object.FindAnyObjectByType<RunController>(FindObjectsInactive.Include);
            var cabinet = Object.FindAnyObjectByType<SlotCabinet>(FindObjectsInactive.Include);
            if (root == null || battle == null || run == null)
            {
                Debug.LogError("[SlotTower Setup] Game シーンの Portrait Root / BattleController / RunController が見つからない。");
                return;
            }

            var old = root.Find(RootName);
            if (old != null)
            {
                Object.DestroyImmediate(old.gameObject);
            }

            var screenRect = CreateRect(RootName, root, Vector2.zero, Vector2.one);
            // リザルトより下（同時には開かないが、リザルトを最前にしておく）。
            var result = Object.FindAnyObjectByType<ResultScreen>(FindObjectsInactive.Include);
            if (result != null && result.transform.parent == root)
            {
                screenRect.SetSiblingIndex(result.transform.GetSiblingIndex());
            }
            else
            {
                screenRect.SetAsLastSibling();
            }

            var screen = screenRect.gameObject.AddComponent<RewardChoiceScreen>();

            // 背景が下の戦闘・操作バー・筐体へのクリックを遮る。
            var panel = CreateImage("Panel", screenRect, Vector2.zero, Vector2.one, Color.clear, null);
            panel.raycastTarget = true;
            var area = panel.rectTransform;
            // 暗くするのは上の窓だけ。操作部とリールは明るいまま（見本 screens/reward.png）。
            var shade = GuiKit.At(root, GuiKit.Child(area, "Shade"), 78f, 166f, 1160f, 970f).gameObject.AddComponent<Image>();
            shade.color = PanelColor;
            shade.raycastTarget = false;
            // 進み具合の後ろに HUD の数字が透けないよう、上の段は塗りつぶす。
            var top = GuiKit.At(root, GuiKit.Child(area, "Top Shade"), 78f, 160f, 1160f, 130f).gameObject.AddComponent<Image>();
            top.color = GuiKit.Hex("03060c");
            top.raycastTarget = false;

            var serialized = new SerializedObject(screen);
            var cards = serialized.FindProperty("cards");
            cards.arraySize = RunController.RewardChoiceCount;
            var count = RunController.RewardChoiceCount;
            for (var i = 0; i < count; i++) BuildCard(root, area, i, cards.GetArrayElementAtIndex(i));

            var track = GuiKit.At(root, GuiKit.Child(area, "Stage Track"), 298f, 196f, 720f, 74f).gameObject.AddComponent<StageTrack>();
            track.Configure(GuiKit.Sprite($"{GuiKit.ScreenArt}/Crown.png"));
            serialized.FindProperty("stageTrack").objectReferenceValue = track;
            serialized.FindProperty("battle").objectReferenceValue = battle;
            serialized.FindProperty("selectedLift").floatValue = 30f * GuiKit.U;

            serialized.FindProperty("inputActions").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsPath);
            serialized.FindProperty("slotCabinet").objectReferenceValue = cabinet;
            serialized.FindProperty("panel").objectReferenceValue = panel.gameObject;
            var sprites = serialized.FindProperty("symbolSprites");
            sprites.arraySize = SlotSymbols.Ids.Length;
            for (var i = 0; i < SlotSymbols.Ids.Length; i++)
            {
                var path = $"{SlotSymbolArt.SpriteFolder}/{SlotSymbols.Ids[i]}.png";
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (sprite == null) Debug.LogError($"[SlotTower Setup] 図柄の絵がない: {path}");
                sprites.GetArrayElementAtIndex(i).objectReferenceValue = sprite;
            }

            var glows = serialized.FindProperty("symbolGlows");
            var glowColors = new[]
            {
                SlotSymbolArt.SevenColors[0], SlotSymbolArt.SevenColors[1], SlotSymbolArt.SevenColors[2],
                SlotSymbolArt.SevenColors[3], new Color(0.35f, 0.7f, 0.95f), SlotSymbolArt.CoinColor, SlotAlignEffect.WhiteIce,
            };
            glows.arraySize = glowColors.Length;
            for (var i = 0; i < glowColors.Length; i++)
            {
                var color = Color.Lerp(DownFill, glowColors[i], FaceAmount);
                color.a = 1f;
                glows.GetArrayElementAtIndex(i).colorValue = color;
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();

            var runSerialized = new SerializedObject(run);
            runSerialized.FindProperty("rewardScreen").objectReferenceValue = screen;
            runSerialized.ApplyModifiedPropertiesWithoutUndo();

            var battleSerialized = new SerializedObject(battle);
            battleSerialized.FindProperty("runRewardsTable").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<TextAsset>(TablesPath + RunRewardTable.FileName);
            battleSerialized.ApplyModifiedPropertiesWithoutUndo();

            // 実行時はステージクリアで開く。シーンの編集の邪魔にならないよう閉じて保存する。
            panel.gameObject.SetActive(false);
            var scene = root.gameObject.scene;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[SlotTower Setup] 報酬の3択を作成した。");
        }

        // 戦闘の札と同じ形（spec 032 FR-004、見本 screens/reward.png）: 上は上げる図柄の色の面に大きな絵・▲・割合、
        // 下は暗い段に下げる図柄（小・▼・割合）。位置は見本の px。
        private static void BuildCard(RectTransform root, RectTransform parent, int index, SerializedProperty card)
        {
            const float w = 356f;
            const float h = 700f;
            var x = 92f + index * 388f;
            const float y = 330f;
            var rect = GuiKit.At(root, GuiKit.Child(parent, $"Card {index + 1}"), x, y, w, h);
            // 押せる範囲だけの透明な板。見た目は子が描く。
            var image = rect.gameObject.AddComponent<Image>();
            image.color = Color.clear;
            var button = image.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            RectTransform Part(string name, float px, float py, float pw, float ph) => GuiKit.At(root, GuiKit.Child(rect, name), x + px, y + py, pw, ph);

            GuiKit.Frame(Part("Board", 0f, 0f, w, h), DownFill, GuiKit.Hex("4f7596"), 3f, 34f);
            // 上の面: 下の辺が右上がり（板の上に、下の段の色の三角を重ねて作る）。
            var face = GuiKit.Frame(Part("Face", 2f, 2f, w - 4f, 478f), Color.white, Color.clear, 0f, 33f);
            face.Shape(UiPanel.Corners.TopLeft).Shade(new Color(0.1f, 0.1f, 0.12f, 1f));
            GuiKit.Lean(Part("Streak", 40f, 2f, 222f, 476f), new Color(1f, 1f, 1f, NeonFrame.LightAlpha(0.16f)), Color.clear, 0f, new Vector4(160f, 0f, 160f, 0f));
            var slope = Part("Slope", 2f, 430f, w - 4f, 50f).gameObject.AddComponent<SlopeGraphic>();
            slope.color = DownFill;
            slope.LineColor = GuiKit.Hex("4f7596");
            slope.raycastTarget = false;
            var frame = GuiKit.Frame(Part("Frame", 0f, 0f, w, h), new Color(1f, 1f, 1f, NeonFrame.LightAlpha(0.12f)), GuiKit.Hex("eafaff"), 6f, 34f, 20f, 0.9f);
            frame.gameObject.SetActive(false);

            var icon = Part("Icon", 58f, 56f, 240f, 220f).gameObject.AddComponent<Image>();
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            Badge(Part("Up Badge", w - 88f, 24f, 76f, 60f), true);
            var nowShare = Number(Part("Now", 26f, 336f, 116f, 60f), 44f, GuiKit.Dim, TextAlignmentOptions.MidlineRight);
            GuiKit.Icon(Part("Arrow", 154f, 356f, 26f, 32f), "Right", GuiKit.Hex("8aa0ba"));
            var afterShare = Number(Part("After", 178f, 326f, 164f, 90f), 86f, GainColor, TextAlignmentOptions.MidlineRight);

            var tray = GuiKit.Child(rect, "Down");
            RectTransform Low(string name, float px, float py, float pw, float ph) => GuiKit.At(root, GuiKit.Child(tray, name), x + px, y + py, pw, ph);
            var downIcon = Low("Icon", 26f, 520f, 128f, 120f).gameObject.AddComponent<Image>();
            downIcon.color = DimSymbol;
            downIcon.preserveAspect = true;
            downIcon.raycastTarget = false;
            Badge(Low("Down Badge", 120f, 506f, 52f, 40f), false);
            var downNowShare = Number(Low("Now", 180f, 524f, 90f, 44f), 34f, GuiKit.Dim, TextAlignmentOptions.MidlineLeft);
            var downAfterShare = Number(Low("After", 180f, 578f, 158f, 66f), 60f, LossColor, TextAlignmentOptions.MidlineRight);

            card.FindPropertyRelative("button").objectReferenceValue = button;
            card.FindPropertyRelative("icon").objectReferenceValue = icon;
            card.FindPropertyRelative("glow").objectReferenceValue = face;
            card.FindPropertyRelative("nowShare").objectReferenceValue = nowShare;
            card.FindPropertyRelative("afterShare").objectReferenceValue = afterShare;
            card.FindPropertyRelative("downRow").objectReferenceValue = tray.gameObject;
            card.FindPropertyRelative("downIcon").objectReferenceValue = downIcon;
            card.FindPropertyRelative("downNowShare").objectReferenceValue = downNowShare;
            card.FindPropertyRelative("downAfterShare").objectReferenceValue = downAfterShare;
            card.FindPropertyRelative("frame").objectReferenceValue = frame.gameObject;
        }

        // ▲（上げ、緑）か ▼（下げ、赤）の斜めの札。
        private static void Badge(RectTransform badge, bool up)
        {
            var lean = badge.rect.height * 0.14f / GuiKit.U;
            GuiKit.Lean(badge, up ? UpBadge : DownBadge, up ? UpRing : DownRing, 3f, new Vector4(lean, 0f, lean, 0f));
            var mark = CreateRect("Mark", badge, new Vector2(0.32f, 0.24f), new Vector2(0.68f, 0.76f)).gameObject.AddComponent<TriangleGraphic>();
            mark.raycastTarget = false;
            mark.color = Color.white;
            mark.Pointing = up ? TriangleGraphic.Direction.Up : TriangleGraphic.Direction.Down;
        }

        private static TMP_Text Number(RectTransform rect, float size, Color color, TextAlignmentOptions alignment)
        {
            var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            text.text = "15%";
            return GuiKit.Number(text, size, color, alignment);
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
            Sprite sprite)
        {
            var image = CreateRect(name, parent, anchorMin, anchorMax).gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }
    }
}
