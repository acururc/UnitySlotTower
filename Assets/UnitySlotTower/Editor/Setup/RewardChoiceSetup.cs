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

        // 案 A 主役と代償（spec 028 D5、見本 Artifacts/design/reward-choice.html）の色。半透明はリニア色空間でも見本どおりに見えるよう補正する。
        private static readonly Color PanelColor = new Color(4f / 255f, 6f / 255f, 12f / 255f, NeonFrame.DarkAlpha(0.72f));
        private static readonly Color BoardFill = new Color(0.11f, 0.12f, 0.16f, 1f);
        private static readonly Color Gold = new Color(0.914f, 0.725f, 0.227f);
        private static readonly Color DarkGold = new Color(0.353f, 0.251f, 0.059f);
        private static readonly Color SelectedGold = new Color(1f, 0.945f, 0.69f);
        private static readonly Color TrayFill = new Color(0f, 0f, 0f, NeonFrame.DarkAlpha(0.45f));
        // 下げる図柄は色を落とす（見本の saturate .55 brightness .85 の代わり）。
        private static readonly Color DimSymbol = new Color(0.72f, 0.72f, 0.74f, 1f);

        private const string NumberFontPath = "Assets/UnitySlotTower/Art/Fonts/NumericOnly SDF.asset";
        // 増える数字・▲の印の色と、減る数字・▼の印の色（spec 028 FR-004・FR-006）。
        private static readonly Color GainColor = new Color(0.427f, 1f, 0.541f);
        private static readonly Color LossColor = new Color(1f, 0.42f, 0.37f);
        private static readonly Color UpBadge = new Color(0.12f, 0.62f, 0.27f);
        private static readonly Color UpRing = new Color(0.725f, 1f, 0.792f);
        private static readonly Color DownBadge = new Color(0.70f, 0.2f, 0.165f);
        private static readonly Color DownRing = new Color(1f, 0.76f, 0.733f);
        private static readonly Color NowColor = new Color(0.914f, 0.929f, 0.961f);

        // 見本の札の幅（px）。見本の大きさに k を掛けてゲームの大きさにする。
        private const float MockCardWidth = 140f;
        private const float CardLeft = 0.03f;
        private const float CardGap = 0.025f;
        private const float CardBottom = 0.31f;
        private const float CardTop = 0.785f;

        private static Sprite _knob;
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

            _knob = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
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
            var count = RunController.RewardChoiceCount;
            var width = (1f - 2f * CardLeft - (count - 1) * CardGap) / count;
            var k = root.rect.width * width / MockCardWidth;
            for (var i = 0; i < count; i++)
            {
                var left = CardLeft + i * (width + CardGap);
                BuildCard(area, i, new Vector2(left, CardBottom), new Vector2(left + width, CardTop), k, cards.GetArrayElementAtIndex(i));
            }

            serialized.FindProperty("selectedLift").floatValue = 8f * k;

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

        // 案 A（spec 028 FR-006）: 金の枠の板。上に主役の上げる図柄（大・▲・割合）、下の暗いくぼみに代償の下げる図柄（小・▼・割合）。
        // 位置は札に対する割合（見本の札 140×300 px から）、線・角・文字の大きさは見本の px × k。
        private static void BuildCard(RectTransform parent, int index, Vector2 anchorMin, Vector2 anchorMax, float k,
            SerializedProperty card)
        {
            // 押せる範囲だけの透明な板。見た目は子の枠が描く。
            var image = CreateImage($"Card {index + 1}", parent, anchorMin, anchorMax, Color.clear, null);
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            var rect = image.rectTransform;

            // 選んでいるときの明るい金の光（最初は隠す）→ 外側の暗い金の縁 → 金の線の板。
            var frame = Neon(rect, "Frame", -6f * k, Color.clear, SelectedGold, 22f * k, 3f * k, 26f * k, 0.9f);
            frame.gameObject.SetActive(false);
            Neon(rect, "Rim", -3f * k, Color.clear, DarkGold, 19f * k, 3f * k, 10f * k, 0.6f);
            Neon(rect, "Board", 0f, BoardFill, Gold, 16f * k, 3f * k, 0f, 0f);

            // 主役: 上げる図柄・▲・割合（後の数字を大きく緑）。
            var icon = CreateImage("Icon", rect, new Vector2(0.145f, 0.607f), new Vector2(0.855f, 0.94f), Color.white, null);
            icon.preserveAspect = true;
            Badge(rect, "Up Badge", new Vector2(0.82f, 0.897f), 30f * k, true);
            var share = CreateRect("Share", rect, new Vector2(0.02f, 0.44f), new Vector2(0.98f, 0.573f));
            var nowShare = Number("Now", share, 0f, 0.44f, NowColor, 22f * k, TextAlignmentOptions.Right);
            Arrow(share, 0.46f, 0.52f);
            var afterShare = Number("After", share, 0.54f, 1f, GainColor, 30f * k, TextAlignmentOptions.Left);

            // 代償: 暗いくぼみに下げる図柄（小・色を落とす）・▼・割合（減る数字は赤）。
            var tray = CreateRect("Down", rect, new Vector2(0.071f, 0.033f), new Vector2(0.929f, 0.307f));
            Neon(tray, "Tray", 0f, TrayFill, Color.clear, 10f * k, 0f, 0f, 0f);
            var downIcon = CreateImage("Icon", tray, new Vector2(0.03f, 0.1f), new Vector2(0.43f, 0.9f), DimSymbol, null);
            downIcon.preserveAspect = true;
            Badge(tray, "Down Badge", new Vector2(0.4f, 0.3f), 22f * k, false);
            var downShare = CreateRect("Share", tray, new Vector2(0.45f, 0.15f), new Vector2(0.99f, 0.85f));
            var downNowShare = Number("Now", downShare, 0f, 0.45f, NowColor, 18f * k, TextAlignmentOptions.Right);
            Arrow(downShare, 0.47f, 0.55f);
            var downAfterShare = Number("After", downShare, 0.57f, 1f, LossColor, 18f * k, TextAlignmentOptions.Left);

            card.FindPropertyRelative("button").objectReferenceValue = button;
            card.FindPropertyRelative("icon").objectReferenceValue = icon;
            card.FindPropertyRelative("nowShare").objectReferenceValue = nowShare;
            card.FindPropertyRelative("afterShare").objectReferenceValue = afterShare;
            card.FindPropertyRelative("downRow").objectReferenceValue = tray.gameObject;
            card.FindPropertyRelative("downIcon").objectReferenceValue = downIcon;
            card.FindPropertyRelative("downNowShare").objectReferenceValue = downNowShare;
            card.FindPropertyRelative("downAfterShare").objectReferenceValue = downAfterShare;
            card.FindPropertyRelative("frame").objectReferenceValue = frame.gameObject;
        }

        // 親いっぱいに（inset が負なら外へはみ出して）角の丸い板・線・外の光を描く。
        private static NeonFrame Neon(RectTransform parent, string name, float inset, Color fill, Color line, float radius,
            float width, float glow, float glowAlpha)
        {
            var rect = CreateRect(name, parent, Vector2.zero, Vector2.one);
            rect.offsetMin = new Vector2(inset, inset);
            rect.offsetMax = new Vector2(-inset, -inset);
            var frame = rect.gameObject.AddComponent<NeonFrame>();
            frame.color = fill;
            frame.raycastTarget = false;
            frame.Configure(radius, width, line, glow, glowAlpha, 0f, 0f);
            return frame;
        }

        // ▲（上げ、緑）か ▼（下げ、赤）の丸い印。明るい縁 → 色の丸 → 白い三角。
        private static void Badge(RectTransform parent, string name, Vector2 center, float size, bool up)
        {
            var badge = CreateRect(name, parent, center, center);
            badge.sizeDelta = new Vector2(size, size);
            var ring = CreateImage("Ring", badge, Vector2.zero, Vector2.one, up ? UpRing : DownRing, _knob);
            ring.raycastTarget = false;
            var fill = CreateImage("Fill", badge, new Vector2(0.08f, 0.08f), new Vector2(0.92f, 0.92f), up ? UpBadge : DownBadge, _knob);
            fill.raycastTarget = false;
            var mark = CreateRect("Mark", badge, new Vector2(0.27f, up ? 0.3f : 0.28f), new Vector2(0.73f, up ? 0.72f : 0.7f));
            var triangle = mark.gameObject.AddComponent<TriangleGraphic>();
            triangle.raycastTarget = false;
            triangle.color = Color.white;
            triangle.Pointing = up ? TriangleGraphic.Direction.Up : TriangleGraphic.Direction.Down;
        }

        private static void Arrow(RectTransform parent, float left, float right)
        {
            var arrow = CreateRect("Arrow", parent, new Vector2(left, 0.32f), new Vector2(right, 0.68f));
            var triangle = arrow.gameObject.AddComponent<TriangleGraphic>();
            triangle.raycastTarget = false;
            triangle.color = new Color(0.81f, 0.84f, 0.89f);
        }

        private static TextMeshProUGUI Number(string name, RectTransform parent, float left, float right, Color color, float maxSize,
            TextAlignmentOptions alignment)
        {
            var text = CreateRect(name, parent, new Vector2(left, 0f), new Vector2(right, 1f)).gameObject.AddComponent<TextMeshProUGUI>();
            text.font = _numbers;
            text.text = "15%";
            text.enableAutoSizing = true;
            text.fontSizeMin = 12;
            text.fontSizeMax = maxSize;
            text.alignment = alignment;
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
