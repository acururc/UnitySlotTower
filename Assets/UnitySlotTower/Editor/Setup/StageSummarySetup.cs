using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnitySlotTower.Battle;
using UnitySlotTower.Flow;
using UnitySlotTower.Ui;
using static UnitySlotTower.Editor.Setup.GuiKit;

namespace UnitySlotTower.Editor.Setup
{
    /// <summary>
    /// spec 040 FR-001: ステージごとのリザルト（<see cref="StageSummaryView"/>）を Game シーンに作り、開始の演出につないで保存する。
    /// 形は3択の札（<see cref="RewardChoiceSetup"/>）と同じ角の切り方で、位置は見本 result.png の案 B の px。何度実行しても同じ結果になる。
    /// </summary>
    internal static class StageSummarySetup
    {
        private const string RootName = "Stage Summary";
        private const float CardWidth = 356f;
        private const float CardHeight = 520f;
        private const float CardTop = 360f;
        private static readonly Color Board = Hex("060a13");

        [MenuItem("Tools/UnitySlotTower/Setup/Stage Summary (spec 040)")]
        private static void Build()
        {
            var root = GameObject.Find("Portrait Root")?.GetComponent<RectTransform>();
            var intro = Object.FindAnyObjectByType<BattleIntroView>(FindObjectsInactive.Include);
            var reward = Object.FindAnyObjectByType<RewardChoiceScreen>(FindObjectsInactive.Include);
            if (root == null || intro == null || reward == null)
            {
                Debug.LogError("[SlotTower Setup] Game シーンの Portrait Root / BattleIntroView / RewardChoiceScreen が見つからない。");
                return;
            }

            Remove(root, RootName);
            var screen = Child(root, RootName);
            // 3択の札と同じ層（同時には出ない）。一時停止とリザルトはこれより上。
            screen.SetSiblingIndex(reward.transform.GetSiblingIndex());
            var view = screen.gameObject.AddComponent<StageSummaryView>();
            var panel = Child(screen, "Panel");

            // 暗い幕が、押すと次へ進む板を兼ねる。
            var shade = At(root, Child(panel, "Shade"), 78f, 166f, 1160f, 970f).gameObject.AddComponent<Image>();
            shade.color = new Color(0.012f, 0.024f, 0.047f, NeonFrame.DarkAlpha(0.78f));
            shade.raycastTarget = true;
            var tap = shade.gameObject.AddComponent<Button>();
            tap.transition = Selectable.Transition.None;
            tap.navigation = new Navigation { mode = Navigation.Mode.None };

            var track = At(root, Child(panel, "Stage Track"), 298f, 262f, 720f, 74f).gameObject.AddComponent<StageTrack>();
            track.Configure(Sprite($"{ScreenArt}/Crown.png"));

            var money = Card(root, panel, 0, "Money", Hex("4fe08a"), out var moneyCard);
            Icon(Part(root, moneyCard, 0, "Icon", 88f, 40f, 180f, 140f), "Money", Color.white);
            var coins = Card(root, panel, 1, "Coins", GoldLine, out var coinCard);
            Picture(Part(root, coinCard, 1, "Icon", 88f, 26f, 180f, 168f), $"{SlotSymbolArt.SpriteFolder}/coin.png", Color.white);
            var life = Card(root, panel, 2, "Life", Hex("ff4a6a"), out var lifeCard);
            Icon(Part(root, lifeCard, 2, "Icon", 98f, 34f, 160f, 150f), "Life", Hex("ff4a6a"));

            var entries = new (TMP_Text gained, TMP_Text spent)[2];
            for (var i = 0; i < 2; i++)
            {
                var card = i == 0 ? moneyCard : coinCard;
                Mark(Part(root, card, i, "Up", 34f, 376f, 34f, 30f), true);
                Mark(Part(root, card, i, "Down", 34f, 446f, 34f, 30f), false);
                entries[i] = (Digits(Part(root, card, i, "Gained", 80f, 360f, 246f, 64f), 54f, TextAlignmentOptions.MidlineRight),
                    Digits(Part(root, card, i, "Spent", 80f, 430f, 246f, 64f), 54f, TextAlignmentOptions.MidlineRight));
            }

            var segments = new Graphic[10];
            var bar = Child(lifeCard, "Life Bar");
            for (var i = 0; i < segments.Length; i++)
                segments[i] = Lean(At(root, Child(bar, $"Segment {i + 1}"), CardLeft(2) + 32f + i * 29f, CardTop + 376f, 27f, 44f),
                    Hex("ff4a6a"), Color.clear, 0f, new Vector4(8f, 0f, 8f, 0f));
            var lifeBar = Bar(bar.gameObject, segments, Hex("ff4a6a"), Hex("35202c"));
            var lost = Digits(Part(root, lifeCard, 2, "Lost", 80f, 430f, 246f, 64f), 54f, TextAlignmentOptions.MidlineRight);

            var next = At(root, Child(panel, "Next"), 630f, 926f, 56f, 44f);
            Mark(next, false).color = Blue;
            var nextGroup = next.gameObject.AddComponent<CanvasGroup>();
            nextGroup.blocksRaycasts = false;

            var fields = new SerializedObject(view);
            Assign(view, ("panel", panel.gameObject), ("tap", tap), ("track", track), ("lifeLeft", life), ("lifeLost", lost), ("lifeBar", lifeBar), ("next", nextGroup));
            fields.Update();
            Entry(fields.FindProperty("money"), money, entries[0]);
            Entry(fields.FindProperty("coins"), coins, entries[1]);
            Array(fields.FindProperty("cards"), moneyCard.GetComponent<CanvasGroup>(), coinCard.GetComponent<CanvasGroup>(), lifeCard.GetComponent<CanvasGroup>());
            fields.ApplyModifiedPropertiesWithoutUndo();
            Assign(intro, ("summary", view));

            panel.gameObject.SetActive(false);
            EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
            EditorSceneManager.SaveScene(root.gameObject.scene);
            Debug.Log("[SlotTower Setup] ステージごとのリザルトを作った（spec 040）。");
        }

        private static float CardLeft(int index) => 92f + index * 388f;

        private static RectTransform Part(RectTransform root, RectTransform card, int index, string name, float x, float y, float w, float h) =>
            At(root, Child(card, name), CardLeft(index) + x, CardTop + y, w, h);

        // 札1枚: 上は色の面に絵と大きい数字、下は暗い段に内訳。返り値は大きい数字。
        private static TMP_Text Card(RectTransform root, RectTransform panel, int index, string name, Color tint, out RectTransform card)
        {
            card = At(root, Child(panel, $"{name} Card"), CardLeft(index), CardTop, CardWidth, CardHeight);
            var group = card.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            Frame(Part(root, card, index, "Board", 0f, 0f, CardWidth, CardHeight), Board, Color.clear, 0f, 34f);
            var face = Frame(Part(root, card, index, "Face", 2f, 2f, CardWidth - 4f, 338f), Color.Lerp(Board, tint, 0.45f), Color.clear, 0f, 33f);
            face.Shape(UiPanel.Corners.TopLeft).Shade(new Color(0.12f, 0.12f, 0.14f, 1f));
            var slope = Part(root, card, index, "Slope", 2f, 300f, CardWidth - 4f, 40f).gameObject.AddComponent<SlopeGraphic>();
            slope.color = Board;
            slope.LineColor = tint;
            slope.raycastTarget = false;
            Frame(Part(root, card, index, "Frame", 0f, 0f, CardWidth, CardHeight), Color.clear, tint, 4f, 34f, 10f, 0.5f);
            return Digits(Part(root, card, index, "Net", 20f, 196f, CardWidth - 40f, 100f), 96f, TextAlignmentOptions.Midline);
        }

        private static TMP_Text Digits(RectTransform rect, float size, TextAlignmentOptions alignment)
        {
            var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            text.text = "0";
            return Number(text, size, Color.white, alignment);
        }

        private static TriangleGraphic Mark(RectTransform rect, bool up)
        {
            var mark = rect.gameObject.AddComponent<TriangleGraphic>();
            mark.raycastTarget = false;
            mark.color = up ? Hex("ffd75a") : Hex("ff6b5e");
            mark.Pointing = up ? TriangleGraphic.Direction.Up : TriangleGraphic.Direction.Down;
            return mark;
        }

        private static void Entry(SerializedProperty entry, TMP_Text net, (TMP_Text gained, TMP_Text spent) rest)
        {
            entry.FindPropertyRelative("net").objectReferenceValue = net;
            entry.FindPropertyRelative("gained").objectReferenceValue = rest.gained;
            entry.FindPropertyRelative("spent").objectReferenceValue = rest.spent;
        }
    }
}
