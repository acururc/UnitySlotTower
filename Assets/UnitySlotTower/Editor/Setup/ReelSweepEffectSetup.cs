using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnitySlotTower.Battle;
using UnitySlotTower.Slot;

namespace UnitySlotTower.Editor.Setup
{
    /// <summary>
    /// spec 017 T004: 開いている Game シーンに、揃ったラインのリールの上の演出の層（<see cref="ReelSweepEffect"/>）を足す。
    /// 揃った時の演出の層（Slot Align Effect）のすぐ下（同じ親の一つ前）に置き、素材の png をつなぐ。何度実行しても同じ結果になる。
    /// </summary>
    internal static class ReelSweepEffectSetup
    {
        private const string LayerName = "Reel Sweep Effect";
        private const string Kenney = "Assets/UnitySlotTower/Art/VFX/Kenney/";
        private const string Coin = "Assets/UnitySlotTower/Art/VFX/Coin/";
        private const string Circles = "Assets/UnitySlotTower/Art/VFX/MagicCircles/";

        [MenuItem("Tools/UnitySlotTower/Setup/Build Reel Sweep Effect (017)")]
        private static void Build()
        {
            var cabinet = Object.FindAnyObjectByType<SlotCabinet>(FindObjectsInactive.Include);
            var align = Object.FindAnyObjectByType<SlotAlignEffect>(FindObjectsInactive.Include);
            if (cabinet == null || align == null)
            {
                Debug.LogError("[SlotTower Setup] Game シーンの筐体・揃った時の演出の層が見つからない。");
                return;
            }

            var parent = align.transform.parent;
            var old = parent.Find(LayerName);
            if (old != null)
            {
                Object.DestroyImmediate(old.gameObject);
            }

            var rect = new GameObject(LayerName, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.gameObject.layer = align.gameObject.layer;
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            rect.SetSiblingIndex(align.transform.GetSiblingIndex());

            var effect = rect.gameObject.AddComponent<ReelSweepEffect>();
            var serialized = new SerializedObject(effect);
            serialized.FindProperty("cabinet").objectReferenceValue = cabinet;
            // 戦闘モニターのカメラは赤7の息吹の演出と同じもの。
            var breath = Object.FindAnyObjectByType<Red7BreathEffect>(FindObjectsInactive.Include);
            var camera = breath != null ? new SerializedObject(breath).FindProperty("battleCamera").objectReferenceValue : null;
            if (camera == null)
            {
                Debug.LogError("[SlotTower Setup] 戦闘カメラが見つからない（Red7BreathEffect の battleCamera）。");
            }

            serialized.FindProperty("battleCamera").objectReferenceValue = camera;
            var shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/UnitySlotTower/Art/VFX/UiAdditive.shader");
            if (shader == null)
            {
                Debug.LogError("[SlotTower Setup] 加算シェーダーが見つからない（Art/VFX/UiAdditive.shader）。");
            }

            serialized.FindProperty("additiveShader").objectReferenceValue = shader;
            Set(serialized, "flameTexture", Kenney + "flame_01.png");
            Set(serialized, "fireTexture", Kenney + "fire_01.png");
            Set(serialized, "sparkTexture", Kenney + "spark_04.png");
            Set(serialized, "smokeTexture", Kenney + "smoke_04.png");
            Set(serialized, "starTexture", Kenney + "star_06.png");
            Set(serialized, "twinkleTexture", Kenney + "star_08.png");
            Set(serialized, "circleTexture", Kenney + "circle_05.png");
            Set(serialized, "scorchTexture", Kenney + "scorch_02.png");
            Set(serialized, "coinTexture", Coin + "Coin.png");
            Set(serialized, "coinGlowTexture", Coin + "Coin Glow.png");
            Set(serialized, "sparkleTexture", Coin + "Sparkle.png");
            Set(serialized, "greenCircleTexture", Circles + "Green7 Circle Outer.png");
            Set(serialized, "barCircleTexture", Circles + "Bar Circle.png");
            serialized.ApplyModifiedPropertiesWithoutUndo();

            var scene = rect.gameObject.scene;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[SlotTower Setup] リールの上の演出の層を足した（spec 017、{parent.name} の {rect.GetSiblingIndex()} 番目）。");
        }

        private static void Set(SerializedObject serialized, string property, string path)
        {
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (texture == null)
            {
                Debug.LogError($"[SlotTower Setup] 素材が見つからない: {path}");
            }

            serialized.FindProperty(property).objectReferenceValue = texture;
        }
    }
}
