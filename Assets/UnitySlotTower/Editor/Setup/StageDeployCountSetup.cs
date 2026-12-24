using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnitySlotTower.Battle;

namespace UnitySlotTower.Editor.Setup
{
    /// <summary>
    /// spec 025 FR-003・FR-004: 上端の帯に「旗 + ステージ 3/8」を作り、
    /// OperationBarStatus につないで保存する。spec 021 の配置（Battle HUD Layout）の後に実行する。何度実行しても作り直す。
    /// 配置数と新しい見た目は GuiBattleSetup（spec 032）が作るので、これを実行したらそちらも実行する。
    /// </summary>
    internal static class StageDeployCountSetup
    {
        private const string StagePlateName = "Stage Plate";

        [MenuItem("Tools/UnitySlotTower/Setup/Stage And Deploy Count (spec 025)")]
        private static void Build()
        {
            var status = Object.FindAnyObjectByType<OperationBarStatus>(FindObjectsInactive.Include);
            if (status == null)
            {
                Debug.LogError("[SlotTower Setup] Game シーンを開き、Battle HUD Layout (spec 021) の後に実行する。");
                return;
            }

            var serialized = new SerializedObject(status);
            var remaining = (TMP_Text)serialized.FindProperty("remainingText").objectReferenceValue;
            var statusRect = (RectTransform)status.transform;

            // 上端の帯: HP・残りの敵の下地（0.38〜0.62）の左に同じ下地。
            Remove(statusRect, StagePlateName);
            var stagePlate = CreateImage(StagePlateName, statusRect, new Vector2(0.255f, 0.06f), new Vector2(0.37f, 0.94f),
                new Color(0f, 0f, 0f, 0.55f), null);
            var flag = CreateRect("Flag Icon", stagePlate.rectTransform, new Vector2(0.06f, 0.18f), new Vector2(0.36f, 0.82f));
            CreateImage("Pole", flag, new Vector2(0.12f, 0f), new Vector2(0.22f, 1f), new Color(0.85f, 0.85f, 0.85f), null);
            var cloth = CreateRect("Cloth", flag, new Vector2(0.22f, 0.45f), new Vector2(0.95f, 1f));
            var triangle = cloth.gameObject.AddComponent<TriangleGraphic>();
            triangle.Pointing = TriangleGraphic.Direction.Right;
            triangle.color = new Color(1f, 0.85f, 0.2f);
            triangle.raycastTarget = false;
            var stageText = CopyNumber("Stage", stagePlate.rectTransform, remaining, new Vector2(0.38f, 0f), Vector2.one, "1/8");

            serialized.FindProperty("stageText").objectReferenceValue = stageText;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(status.gameObject.scene);
            EditorSceneManager.SaveScene(status.gameObject.scene);
            Debug.Log("[SlotTower Setup] ステージと配置数の表示を作成した（spec 025）。");
        }

        private static void Remove(Transform parent, string name)
        {
            var old = parent.Find(name);
            if (old != null)
            {
                Object.DestroyImmediate(old.gameObject);
            }
        }

        // 既存の数字（フォント・色・大きさ）に合わせる。
        private static TextMeshProUGUI CopyNumber(string name, RectTransform parent, TMP_Text source, Vector2 anchorMin,
            Vector2 anchorMax, string initial)
        {
            var text = CreateRect(name, parent, anchorMin, anchorMax).gameObject.AddComponent<TextMeshProUGUI>();
            text.font = source.font;
            text.fontSharedMaterial = source.fontSharedMaterial;
            text.color = source.color;
            text.enableAutoSizing = true;
            text.fontSizeMin = 12f;
            text.fontSizeMax = source.fontSize;
            text.alignment = TextAlignmentOptions.MidlineLeft;
            text.raycastTarget = false;
            text.text = initial;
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
