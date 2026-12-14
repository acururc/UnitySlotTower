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
    /// つないで保存する。札は上げる図柄と下げる図柄の絵・揃う割合（いま ▶ 後の %、spec 028）。何度実行しても作り直して同じ結果になる。枠の見た目は仮。
    /// </summary>
    internal static class RewardChoiceSetup
    {
        private const string RootName = "Reward Choice Screen";
        private const string InputActionsPath = "Assets/InputSystem_Actions.inputactions";
        private const string TablesPath = "Assets/UnitySlotTower/Data/Tables/";

        private static readonly Color PanelColor = new Color(0.03f, 0.035f, 0.05f, 0.88f);
        private static readonly Color FrameColor = new Color(1f, 0.85f, 0.2f);

        private const string NumberFontPath = "Assets/UnitySlotTower/Art/Fonts/NumericOnly SDF.asset";
        // 選ぶと増える数字の色と、減る数字の色（spec 028 FR-004）。
        private static readonly Color GainColor = new Color(0.45f, 1f, 0.45f);
        private static readonly Color LossColor = new Color(1f, 0.42f, 0.38f);

        private static Sprite _box;
        private static TMP_FontAsset _numbers;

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

            _box = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            _numbers = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(NumberFontPath);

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
            var panel = CreateImage("Panel", screenRect, Vector2.zero, Vector2.one, PanelColor, null);
            panel.raycastTarget = true;
            var area = panel.rectTransform;

            var serialized = new SerializedObject(screen);
            var cards = serialized.FindProperty("cards");
            cards.arraySize = RunController.RewardChoiceCount;
            for (var i = 0; i < RunController.RewardChoiceCount; i++)
            {
                var left = 0.05f + i * 0.315f;
                BuildCard(area, i, new Vector2(left, 0.42f), new Vector2(left + 0.27f, 0.78f), cards.GetArrayElementAtIndex(i));
            }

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

        private static void BuildCard(RectTransform parent, int index, Vector2 anchorMin, Vector2 anchorMax,
            SerializedProperty card)
        {
            var image = CreateImage($"Card {index + 1}", parent, anchorMin, anchorMax, UiStyle.ButtonFill, _box);
            image.type = Image.Type.Sliced;
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            var rect = image.rectTransform;

            // 上半分: 上げる図柄の絵と割合 14% ▶ 19%（増える数字は緑）。下半分: 下げる図柄の絵と割合 14% ▶ 10%（減る数字は赤、spec 028 FR-004）。
            var up = CreateRect("Up", rect, new Vector2(0f, 0.52f), new Vector2(1f, 0.98f));
            var icon = SymbolRow(up, Color.white, GainColor, out var nowShare, out var afterShare);
            var line = CreateImage("Divider", rect, new Vector2(0.08f, 0.495f), new Vector2(0.92f, 0.505f), new Color(1f, 1f, 1f, 0.25f), null);
            line.raycastTarget = false;
            var down = CreateRect("Down", rect, new Vector2(0f, 0.02f), new Vector2(1f, 0.48f));
            var downIcon = SymbolRow(down, Color.white, LossColor, out var downNowShare, out var downAfterShare);

            var frame = CreateImage("Frame", rect, new Vector2(0f, -0.08f), new Vector2(1f, -0.03f), FrameColor, _box).gameObject;
            frame.SetActive(false);

            card.FindPropertyRelative("button").objectReferenceValue = button;
            card.FindPropertyRelative("icon").objectReferenceValue = icon;
            card.FindPropertyRelative("nowShare").objectReferenceValue = nowShare;
            card.FindPropertyRelative("afterShare").objectReferenceValue = afterShare;
            card.FindPropertyRelative("downRow").objectReferenceValue = down.gameObject;
            card.FindPropertyRelative("downIcon").objectReferenceValue = downIcon;
            card.FindPropertyRelative("downNowShare").objectReferenceValue = downNowShare;
            card.FindPropertyRelative("downAfterShare").objectReferenceValue = downAfterShare;
            card.FindPropertyRelative("frame").objectReferenceValue = frame;
        }

        // 図柄の絵（開いたときに入れる）と、その下の割合「いま ▶ 後」。
        private static Image SymbolRow(RectTransform parent, Color nowColor, Color afterColor, out TextMeshProUGUI now,
            out TextMeshProUGUI after)
        {
            var icon = CreateImage("Icon", parent, new Vector2(0.18f, 0.4f), new Vector2(0.82f, 0.98f), Color.white, null);
            icon.preserveAspect = true;
            var shareRow = CreateRect("Share", parent, new Vector2(0.02f, 0.02f), new Vector2(0.98f, 0.38f));
            now = Number("Now", shareRow, 0f, 0.44f, nowColor);
            var arrow = CreateRect("Arrow", shareRow, new Vector2(0.46f, 0.3f), new Vector2(0.54f, 0.7f));
            arrow.gameObject.AddComponent<TriangleGraphic>().raycastTarget = false;
            after = Number("After", shareRow, 0.56f, 1f, afterColor);
            return icon;
        }

        private static TextMeshProUGUI Number(string name, RectTransform parent, float left, float right, Color color)
        {
            var text = CreateRect(name, parent, new Vector2(left, 0f), new Vector2(right, 1f)).gameObject.AddComponent<TextMeshProUGUI>();
            text.font = _numbers;
            text.text = "15%";
            text.enableAutoSizing = true;
            text.fontSizeMin = 12;
            text.fontSizeMax = 72;
            text.alignment = TextAlignmentOptions.Center;
            text.color = color;
            text.raycastTarget = false;
            return text;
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
