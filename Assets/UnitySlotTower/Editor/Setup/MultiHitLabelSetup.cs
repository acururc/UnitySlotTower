using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnitySlotTower.Battle;
using UnitySlotTower.Slot;

namespace UnitySlotTower.Editor.Setup
{
    /// <summary>
    /// spec 018 T004: 開いている Game シーンに、二重・三重の倍率の数字（<see cref="MultiHitLabel"/>）を足す。
    /// 揃った時の演出の層（Slot Align Effect）のすぐ上（同じ親の一つ後）に全面の層を置き、数字は盤面の中央より上（仮置き）。何度実行しても同じ結果になる。
    /// </summary>
    internal static class MultiHitLabelSetup
    {
        private const string LayerName = "Multi Hit Label";
        private const string FontPath = "Assets/UnitySlotTower/Art/Fonts/NumericOnly SDF.asset";

        [MenuItem("Tools/UnitySlotTower/Setup/Multi Hit Label (018)")]
        private static void Build()
        {
            var cabinet = Object.FindAnyObjectByType<SlotCabinet>(FindObjectsInactive.Include);
            var battle = Object.FindAnyObjectByType<BattleController>(FindObjectsInactive.Include);
            var align = Object.FindAnyObjectByType<SlotAlignEffect>(FindObjectsInactive.Include);
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            if (cabinet == null || battle == null || align == null || font == null)
            {
                Debug.LogError("[SlotTower Setup] Game シーンの筐体・戦闘・揃った時の演出の層、または数字のフォントが見つからない。");
                return;
            }

            var parent = align.transform.parent;
            var old = parent.Find(LayerName);
            if (old != null)
            {
                Object.DestroyImmediate(old.gameObject);
            }

            var layer = new GameObject(LayerName, typeof(RectTransform)).GetComponent<RectTransform>();
            layer.gameObject.layer = align.gameObject.layer;
            layer.SetParent(parent, false);
            layer.anchorMin = Vector2.zero;
            layer.anchorMax = Vector2.one;
            layer.offsetMin = Vector2.zero;
            layer.offsetMax = Vector2.zero;
            layer.SetSiblingIndex(align.transform.GetSiblingIndex() + 1);

            var text = new GameObject("Rate", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            text.gameObject.layer = layer.gameObject.layer;
            var rect = text.rectTransform;
            rect.SetParent(layer, false);
            rect.anchorMin = new Vector2(0.2f, 0.66f);
            rect.anchorMax = new Vector2(0.8f, 0.82f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            text.font = font;
            text.text = "×1.5";
            text.enableAutoSizing = false;
            text.fontSize = 200;
            text.alignment = TextAlignmentOptions.Center;
            text.color = new Color(1f, 0.85f, 0.25f);
            text.raycastTarget = false;
            text.enabled = false;

            var label = layer.gameObject.AddComponent<MultiHitLabel>();
            var serialized = new SerializedObject(label);
            serialized.FindProperty("cabinet").objectReferenceValue = cabinet;
            serialized.FindProperty("battle").objectReferenceValue = battle;
            serialized.FindProperty("label").objectReferenceValue = text;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            var scene = layer.gameObject.scene;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[SlotTower Setup] 倍率の数字を足した（spec 018、{parent.name} の {layer.GetSiblingIndex()} 番目）。");
        }
    }
}
