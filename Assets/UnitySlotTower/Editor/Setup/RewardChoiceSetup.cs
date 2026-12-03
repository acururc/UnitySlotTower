using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnitySlotTower.Battle;
using UnitySlotTower.Core.Run;
using UnitySlotTower.Flow;
using UnitySlotTower.Slot;
using UnitySlotTower.Ui;

namespace UnitySlotTower.Editor.Setup
{
    /// <summary>
    /// ステージクリアの報酬の3択（spec 019 T007）を Game シーンに作り、RunController と BattleController（run_rewards.csv）に
    /// つないで保存する。何度実行しても作り直して同じ結果になる。見た目は仮で、置き場所と動きを先に決める。
    /// </summary>
    internal static class RewardChoiceSetup
    {
        private const string RootName = "Reward Choice Screen";
        private const string NumericFontPath = "Assets/UnitySlotTower/Art/Fonts/NumericOnly SDF.asset";
        private const string InputActionsPath = "Assets/InputSystem_Actions.inputactions";
        private const string TablesPath = "Assets/UnitySlotTower/Data/Tables/";

        private static readonly Color PanelColor = new Color(0.03f, 0.035f, 0.05f, 0.88f);
        private static readonly Color FrameColor = new Color(1f, 0.85f, 0.2f);

        private static Sprite _knob;
        private static Sprite _box;
        private static TMP_FontAsset _numeric;
        private static TMP_FontAsset _textFont;
        private static TextAsset _texts;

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

            _knob = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
            _box = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            _numeric = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(NumericFontPath);
            _textFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(TextModeSetup.FontAssetPath);
            _texts = AssetDatabase.LoadAssetAtPath<TextAsset>(TextModeSetup.TablePath);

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

            // 日本語モードだけの見出し。
            Label("Title", area, new Vector2(0.1f, 0.78f), new Vector2(0.9f, 0.84f), "reward_title", 44f);

            var serialized = new SerializedObject(screen);
            var cards = serialized.FindProperty("cards");
            cards.arraySize = RunController.RewardChoiceCount;
            for (var i = 0; i < RunController.RewardChoiceCount; i++)
            {
                var left = 0.05f + i * 0.315f;
                BuildCard(area, i, new Vector2(left, 0.45f), new Vector2(left + 0.27f, 0.75f), cards.GetArrayElementAtIndex(i));
            }

            serialized.FindProperty("inputActions").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsPath);
            serialized.FindProperty("slotCabinet").objectReferenceValue = cabinet;
            serialized.FindProperty("panel").objectReferenceValue = panel.gameObject;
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

            var icon = CreateImage("Icon", rect, new Vector2(0.18f, 0.48f), new Vector2(0.82f, 0.92f), Color.white, _knob);
            icon.preserveAspect = true;
            var arrow = CreateRect("Arrow", rect, new Vector2(0.62f, 0.66f), new Vector2(0.92f, 0.92f));
            arrow.localEulerAngles = new Vector3(0f, 0f, 90f);
            var triangle = arrow.gameObject.AddComponent<TriangleGraphic>();
            triangle.raycastTarget = false;

            var amount = CreateRect("Amount", rect, new Vector2(0.05f, 0.24f), new Vector2(0.95f, 0.46f))
                .gameObject.AddComponent<TextMeshProUGUI>();
            amount.font = _numeric;
            amount.text = "+0";
            amount.color = Color.white;
            amount.enableAutoSizing = true;
            amount.fontSizeMin = 20f;
            amount.fontSizeMax = 120f;
            amount.alignment = TextAlignmentOptions.Center;
            amount.raycastTarget = false;

            var label = Label("Label", rect, new Vector2(0.03f, 0.02f), new Vector2(0.97f, 0.24f), "reward_money", 36f);

            var frame = CreateImage("Frame", rect, new Vector2(0f, -0.08f), new Vector2(1f, -0.03f), FrameColor, _box).gameObject;
            frame.SetActive(false);

            card.FindPropertyRelative("button").objectReferenceValue = button;
            card.FindPropertyRelative("icon").objectReferenceValue = icon;
            card.FindPropertyRelative("arrow").objectReferenceValue = triangle;
            card.FindPropertyRelative("amount").objectReferenceValue = amount;
            card.FindPropertyRelative("label").objectReferenceValue = label;
            card.FindPropertyRelative("frame").objectReferenceValue = frame;
        }

        // 日本語モードでだけ出る文言（文字なし版では隠れる）。
        private static TextModeLabel Label(string name, RectTransform parent, Vector2 anchorMin, Vector2 anchorMax, string id,
            float fontSize)
        {
            var rect = CreateRect(name, parent, anchorMin, anchorMax);
            var text = CreateRect("Text", rect, Vector2.zero, Vector2.one).gameObject.AddComponent<TextMeshProUGUI>();
            text.font = _textFont;
            // 字は 36 以上（TextReadability）。札の幅に収まらない文言は2行に折り返す。
            text.enableAutoSizing = false;
            text.fontSize = fontSize;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.color = Color.white;
            text.alignment = TextAlignmentOptions.Center;
            text.raycastTarget = false;
            text.text = string.Empty; // 文言は開いたときに TextModeLabel が入れる（札は報酬ごとに SetFormat）。
            text.enabled = false;

            var label = rect.gameObject.AddComponent<TextModeLabel>();
            var serialized = new SerializedObject(label);
            serialized.FindProperty("table").objectReferenceValue = _texts;
            serialized.FindProperty("id").stringValue = id;
            serialized.FindProperty("text").objectReferenceValue = text;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return label;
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
