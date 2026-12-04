using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnitySlotTower.Battle;
using UnitySlotTower.Ui;

namespace UnitySlotTower.Editor.Setup
{
    /// <summary>
    /// 札の右の列を強化ボタンにする（2026-12-03、見本 `Artifacts/design/card-upgrade.html` の案 A）。開いている Game シーンで、
    /// 札のブロック数（Card Frame n/Block）を取り除き、強化アイコン（Upgrade Icon n）を右の列いっぱいに広げて、
    /// 2つの上向き矢印（揺らす入れ物 Chevrons の子）・値段・段階の目盛り・横切る光・最大の星を置く。
    /// 文字なし版はシーンの値、文字あり版は <see cref="TextModeLayout"/> の値を両方とも置き直す（文字あり版は上の段の全幅に「強化」、中段に小さい矢印、下の段に値段。横に並べると値段が入りきらず折り返した）。
    /// BattleHudRestyleSetup・TextModeLayoutSetup の後に実行する。何度実行しても同じ結果になる。
    /// </summary>
    internal static class CardUpgradeButtonSetup
    {
        private const float BarWidth = 1440f;
        private const float BarHeight = 240f;
        private const float CardStep = 357.5f;
        private const int Levels = 5;

        [MenuItem("Tools/UnitySlotTower/Setup/Card Upgrade Button")]
        private static void Build()
        {
            var icons = Object.FindObjectsByType<UnitUpgradeIcon>(FindObjectsInactive.Include);
            if (icons.Length == 0)
            {
                Debug.LogError("[SlotTower Setup] Game シーンの強化アイコンが見つからない。");
                return;
            }

            foreach (var icon in icons)
            {
                BuildButton(icon);
            }

            var scene = icons[0].gameObject.scene;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[SlotTower Setup] 札の強化ボタン（案 A）を {icons.Length} 枚に置いた。");
        }

        private static void BuildButton(UnitUpgradeIcon upgradeIcon)
        {
            var serialized = new SerializedObject(upgradeIcon);
            var slot = serialized.FindProperty("slot").intValue;
            var button = (RectTransform)upgradeIcon.transform;
            var bar = (RectTransform)button.parent;
            var left = 10f + slot * CardStep;

            // ブロック数は札から外す（説明と詳細の板には残る）。
            var card = bar.Find($"Card Frame {slot + 1}") ?? bar.parent.Find($"Card Frame {slot + 1}");
            var block = card != null ? card.Find("Block") : null;
            if (block != null)
            {
                Object.DestroyImmediate(block.gameObject);
            }

            var barIcon = bar.Find($"Unit Icon {slot + 1}")?.GetComponent<UnitBarIcon>();
            if (barIcon != null)
            {
                var barSerialized = new SerializedObject(barIcon);
                barSerialized.FindProperty("blockText").objectReferenceValue = null;
                barSerialized.ApplyModifiedPropertiesWithoutUndo();
            }

            // 右の列いっぱい: 文字なし版は札の x 192〜335・y 36〜218 px、文字あり版は x 158〜330・y 80〜218 px（味方の絵の右）。
            Place(button, Bar(left + 192f, 36f, left + 335f, 218f), Bar(left + 158f, 80f, left + 330f, 218f));
            if (button.GetComponent<RectMask2D>() == null)
            {
                button.gameObject.AddComponent<RectMask2D>();
            }

            var background = button.GetComponent<Image>();

            var chevrons = Child(button, "Chevrons");
            Stretch(chevrons);
            var arrow = button.Find("Arrow") as RectTransform ?? chevrons.Find("Arrow") as RectTransform;
            arrow.SetParent(chevrons, false);
            var arrowBack = Child(chevrons, "Arrow Back");
            Triangle(arrow);
            Triangle(arrowBack);
            arrowBack.SetAsFirstSibling();
            Place(arrow, new Rect4(0.24f, 0.6f, 0.76f, 0.88f), new Rect4(0.38f, 0.52f, 0.62f, 0.7f));
            Place(arrowBack, new Rect4(0.24f, 0.45f, 0.76f, 0.73f), new Rect4(0.38f, 0.42f, 0.62f, 0.6f));

            var cost = (RectTransform)button.Find("Cost");
            var costText = cost.GetComponent<TMPro.TMP_Text>();
            costText.alignment = TMPro.TextAlignmentOptions.Center;
            // 値段の桁が増えても折り返さず、枠に収まるよう縮める（2026-12-04、¥1000 から2行になっていた）。
            costText.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
            costText.overflowMode = TMPro.TextOverflowModes.Overflow;
            costText.margin = new Vector4(16f, 0f, 16f, 0f);
            costText.enableAutoSizing = true;
            costText.fontSizeMax = 44f;
            costText.fontSizeMin = 20f;
            costText.fontSize = 44f;
            Place(cost, new Rect4(0f, 0.2f, 1f, 0.46f), new Rect4(0f, 0.18f, 1f, 0.42f));

            var star = Child(button, "Max Star");
            if (star.GetComponent<StarGraphic>() == null)
            {
                star.gameObject.AddComponent<StarGraphic>().raycastTarget = false;
            }

            Place(star, new Rect4(0.15f, 0.26f, 0.85f, 0.9f), new Rect4(0.3f, 0.2f, 0.7f, 0.7f));
            star.gameObject.SetActive(false);

            var pips = new Image[Levels];
            for (var level = 0; level < Levels; level++)
            {
                var pip = (RectTransform)button.Find($"Level {level + 1}");
                var x = 0.08f + level * 0.175f;
                Place(pip, new Rect4(x, 0.06f, x + 0.14f, 0.14f), new Rect4(x, 0.06f, x + 0.14f, 0.16f));
                pip.GetComponent<Image>().sprite = null;
                pips[level] = pip.GetComponent<Image>();
            }

            var label = FindLabel(button);
            if (label != null)
            {
                PlaceTextOnly(label, new Rect4(0f, 0.72f, 1f, 1f));
                label.SetAsLastSibling();
            }

            // 横切る光（ボタンの外は RectMask2D で切る）。最前面。
            var shine = Child(button, "Shine");
            shine.anchorMin = shine.anchorMax = shine.pivot = new Vector2(0.5f, 0.5f);
            shine.sizeDelta = new Vector2(34f, 320f);
            shine.anchoredPosition = Vector2.zero;
            shine.localEulerAngles = new Vector3(0f, 0f, -20f);
            var shineImage = shine.GetComponent<Image>() ?? shine.gameObject.AddComponent<Image>();
            shineImage.color = new Color(1f, 1f, 1f, 0.5f);
            shineImage.raycastTarget = false;
            shineImage.enabled = false;
            shine.SetAsLastSibling();

            serialized.FindProperty("background").objectReferenceValue = background;
            serialized.FindProperty("arrow").objectReferenceValue = arrow.GetComponent<Graphic>();
            serialized.FindProperty("arrowBack").objectReferenceValue = arrowBack.GetComponent<Graphic>();
            serialized.FindProperty("chevrons").objectReferenceValue = chevrons;
            serialized.FindProperty("shine").objectReferenceValue = shineImage;
            serialized.FindProperty("maxStar").objectReferenceValue = star.GetComponent<StarGraphic>();
            serialized.FindProperty("costText").objectReferenceValue = costText;
            var pipProperty = serialized.FindProperty("levelPips");
            pipProperty.arraySize = pips.Length;
            for (var i = 0; i < pips.Length; i++)
            {
                pipProperty.GetArrayElementAtIndex(i).objectReferenceValue = pips[i];
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private struct Rect4
        {
            public Vector2 Min;
            public Vector2 Max;

            public Rect4(float xMin, float yMin, float xMax, float yMax)
            {
                Min = new Vector2(xMin, yMin);
                Max = new Vector2(xMax, yMax);
            }
        }

        private static Rect4 Bar(float left, float bottom, float right, float top) =>
            new Rect4(left / BarWidth, bottom / BarHeight, right / BarWidth, top / BarHeight);

        // 文字なし版をシーンに書き、文字あり版を TextModeLayout に書く（両方の版の値を置き直す。他の項目はそのまま）。
        private static void Place(RectTransform target, Rect4 noText, Rect4 text)
        {
            target.anchorMin = noText.Min;
            target.anchorMax = noText.Max;
            target.pivot = new Vector2(0.5f, 0.5f);
            target.offsetMin = Vector2.zero;
            target.offsetMax = Vector2.zero;
            var layout = target.GetComponent<TextModeLayout>();
            var current = TextModeLayout.Read(target.gameObject);
            // シーンの値が文字なし版（Setup はこの版で開く）。
            var noTextState = current;
            var textState = WithRect(layout != null ? layout.Text : current, text);
            var parts = (layout != null ? layout.Affected : 0) | TextModeLayout.Parts.Rect;
            if (layout == null)
            {
                layout = target.gameObject.AddComponent<TextModeLayout>();
            }

            layout.Configure(parts, noTextState, textState);
            EditorUtility.SetDirty(layout);
        }

        // 文字あり版だけの部品（「強化」の字）: 文字あり版の位置だけを置き直す。
        private static void PlaceTextOnly(RectTransform target, Rect4 text)
        {
            var layout = target.GetComponent<TextModeLayout>();
            if (layout == null)
            {
                return;
            }

            layout.Configure(layout.Affected | TextModeLayout.Parts.Rect, layout.NoText, WithRect(layout.Text, text));
            EditorUtility.SetDirty(layout);
        }

        private static TextModeLayout.State WithRect(TextModeLayout.State state, Rect4 rect)
        {
            state.anchorMin = rect.Min;
            state.anchorMax = rect.Max;
            state.offsetMin = Vector2.zero;
            state.offsetMax = Vector2.zero;
            state.pivot = new Vector2(0.5f, 0.5f);
            return state;
        }

        private static void Triangle(RectTransform rect)
        {
            var triangle = rect.GetComponent<TriangleGraphic>();
            if (triangle == null)
            {
                triangle = rect.gameObject.AddComponent<TriangleGraphic>();
            }

            rect.localEulerAngles = Vector3.zero;
            triangle.Pointing = TriangleGraphic.Direction.Up;
            triangle.raycastTarget = false;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private static RectTransform Child(RectTransform parent, string name)
        {
            if (parent.Find(name) is RectTransform found)
            {
                return found;
            }

            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.gameObject.layer = parent.gameObject.layer;
            rect.SetParent(parent, false);
            return rect;
        }

        private static RectTransform FindLabel(RectTransform button)
        {
            foreach (Transform child in button)
            {
                if (child.name.StartsWith("Text Label bar_upgrade"))
                {
                    return (RectTransform)child;
                }
            }

            return null;
        }
    }
}
