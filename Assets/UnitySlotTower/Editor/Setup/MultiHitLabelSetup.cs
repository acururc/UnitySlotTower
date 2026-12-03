using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnitySlotTower.Battle;
using UnitySlotTower.Slot;

namespace UnitySlotTower.Editor.Setup
{
    /// <summary>
    /// spec 018 T004: 開いている Game シーンに、二重・三重の演出（<see cref="MultiHitLabel"/>、案 A2 の数字なし）を足す。
    /// 層は揃った時の演出の層（Slot Align Effect）のすぐ上（同じ親の一つ後）に、リールの上の演出の層と同じ全面で置く。
    /// 台の光と揺らす画面（Portrait Root）をつなぐ。何度実行しても同じ結果になる。
    /// </summary>
    internal static class MultiHitLabelSetup
    {
        private const string LayerName = "Multi Hit Label";

        [MenuItem("Tools/UnitySlotTower/Setup/Multi Hit Label (018)")]
        private static void Build()
        {
            var cabinet = Object.FindAnyObjectByType<SlotCabinet>(FindObjectsInactive.Include);
            var lights = Object.FindAnyObjectByType<SlotCabinetLights>(FindObjectsInactive.Include);
            var align = Object.FindAnyObjectByType<SlotAlignEffect>(FindObjectsInactive.Include);
            var sweep = Object.FindAnyObjectByType<ReelSweepEffect>(FindObjectsInactive.Include);
            if (cabinet == null || lights == null || align == null || sweep == null)
            {
                Debug.LogError("[SlotTower Setup] Game シーンの筐体・台の光・揃った時の演出・リールの上の演出が見つからない。");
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
            var sweepRect = (RectTransform)sweep.transform;
            layer.anchorMin = sweepRect.anchorMin;
            layer.anchorMax = sweepRect.anchorMax;
            layer.pivot = sweepRect.pivot;
            layer.offsetMin = sweepRect.offsetMin;
            layer.offsetMax = sweepRect.offsetMax;
            layer.SetSiblingIndex(align.transform.GetSiblingIndex() + 1);

            var label = layer.gameObject.AddComponent<MultiHitLabel>();
            var serialized = new SerializedObject(label);
            serialized.FindProperty("cabinet").objectReferenceValue = cabinet;
            serialized.FindProperty("lights").objectReferenceValue = lights;
            serialized.FindProperty("shakeTarget").objectReferenceValue = parent as RectTransform;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            var scene = layer.gameObject.scene;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[SlotTower Setup] 二重・三重の演出（案 A2、数字なし）を足した（spec 018、{parent.name} の {layer.GetSiblingIndex()} 番目）。");
        }
    }
}
