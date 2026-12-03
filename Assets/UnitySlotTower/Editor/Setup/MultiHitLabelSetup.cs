using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnitySlotTower.Battle;
using UnitySlotTower.Slot;

namespace UnitySlotTower.Editor.Setup
{
    /// <summary>
    /// spec 018 T004: 開いている Game シーンに、二重・三重の倍率の数字（<see cref="MultiHitLabel"/>、案 A）を足す。
    /// 倍率の字だけを持つ静的フォント（Lilita One、`MultiHit SDF.asset`）と、縁取り・影・光のマテリアルを作る（あればマテリアルの値だけ置き直す）。
    /// 層は揃った時の演出の層（Slot Align Effect）のすぐ上（同じ親の一つ後）に、リールの上の演出の層と同じ全面で置く。何度実行しても同じ結果になる。
    /// </summary>
    internal static class MultiHitLabelSetup
    {
        private const string LayerName = "Multi Hit Label";
        private const string SourceFontPath = "Assets/UnitySlotTower/Art/Fonts/LilitaOne-Regular.ttf";
        private const string FontAssetPath = "Assets/UnitySlotTower/Art/Fonts/MultiHit SDF.asset";
        private const string Characters = "×.0123456789";
        private const string Kenney = "Assets/UnitySlotTower/Art/VFX/Kenney/";

        [MenuItem("Tools/UnitySlotTower/Setup/Multi Hit Label (018)")]
        private static void Build()
        {
            var cabinet = Object.FindAnyObjectByType<SlotCabinet>(FindObjectsInactive.Include);
            var battle = Object.FindAnyObjectByType<BattleController>(FindObjectsInactive.Include);
            var align = Object.FindAnyObjectByType<SlotAlignEffect>(FindObjectsInactive.Include);
            var sweep = Object.FindAnyObjectByType<ReelSweepEffect>(FindObjectsInactive.Include);
            if (cabinet == null || battle == null || align == null || sweep == null)
            {
                Debug.LogError("[SlotTower Setup] Game シーンの筐体・戦闘・揃った時の演出・リールの上の演出が見つからない。");
                return;
            }

            var font = CreateFont();
            if (font == null)
            {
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

            var text = new GameObject("Rate", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            text.gameObject.layer = layer.gameObject.layer;
            var rect = text.rectTransform;
            rect.SetParent(layer, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(900f, 300f);
            text.font = font;
            text.fontSharedMaterial = font.material;
            text.text = "×1.5";
            text.enableAutoSizing = false;
            text.fontSize = 120;
            text.fontStyle = FontStyles.Italic;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Overflow;
            text.color = Color.white;
            text.enableVertexGradient = true;
            text.raycastTarget = false;
            text.enabled = false;

            var label = layer.gameObject.AddComponent<MultiHitLabel>();
            var serialized = new SerializedObject(label);
            serialized.FindProperty("cabinet").objectReferenceValue = cabinet;
            serialized.FindProperty("battle").objectReferenceValue = battle;
            serialized.FindProperty("sweep").objectReferenceValue = sweep;
            serialized.FindProperty("label").objectReferenceValue = text;
            serialized.FindProperty("sparkTexture").objectReferenceValue = Load<Texture2D>(Kenney + "star_06.png");
            serialized.FindProperty("ringTexture").objectReferenceValue = Load<Texture2D>(Kenney + "circle_05.png");
            serialized.FindProperty("additiveShader").objectReferenceValue = Load<Shader>("Assets/UnitySlotTower/Art/VFX/UiAdditive.shader");
            serialized.ApplyModifiedPropertiesWithoutUndo();

            var scene = layer.gameObject.scene;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[SlotTower Setup] 倍率の数字（案 A）を足した（spec 018、{parent.name} の {layer.GetSiblingIndex()} 番目）。");
        }

        // 倍率の字だけの静的フォントと、縁取り（濃い焦げ茶）・下に落ちる影・外側の光のマテリアル。初回だけ作る。
        private static TMP_FontAsset CreateFont()
        {
            var source = AssetDatabase.LoadAssetAtPath<Font>(SourceFontPath);
            if (source == null)
            {
                Debug.LogError($"[SlotTower Setup] {SourceFontPath} がない。");
                return null;
            }

            // 既にあれば GUID を保つためにそのまま使い、マテリアルの値だけ置き直す。
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
            if (existing != null)
            {
                Style(existing.material);
                EditorUtility.SetDirty(existing.material);
                AssetDatabase.SaveAssets();
                return existing;
            }

            var font = TMP_FontAsset.CreateFontAsset(source, 120, 16, GlyphRenderMode.SDFAA, 512, 512, AtlasPopulationMode.Dynamic, false);
            font.name = Path.GetFileNameWithoutExtension(FontAssetPath);
            if (!font.TryAddCharacters(Characters, out var missing))
            {
                Debug.LogError($"[SlotTower Setup] 元フォントに字形がない文字: {missing}");
                return null;
            }

            font.atlasPopulationMode = AtlasPopulationMode.Static;
            AssetDatabase.CreateAsset(font, FontAssetPath);
            font.atlasTexture.name = font.name + " Atlas";
            font.material.name = font.name + " Material";
            AssetDatabase.AddObjectToAsset(font.atlasTexture, font);
            AssetDatabase.AddObjectToAsset(font.material, font);

            Style(font.material);
            EditorUtility.SetDirty(font);
            AssetDatabase.SaveAssets();
            return font;
        }

        private static void Style(Material material)
        {
            material.SetFloat(ShaderUtilities.ID_FaceDilate, 0.15f);
            material.SetColor(ShaderUtilities.ID_OutlineColor, new Color(0.17f, 0.05f, 0.01f, 1f));
            material.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.28f);
            material.EnableKeyword(ShaderUtilities.Keyword_Underlay);
            material.SetColor(ShaderUtilities.ID_UnderlayColor, new Color(0.08f, 0.02f, 0f, 0.95f));
            material.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0.15f);
            material.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -0.55f);
            material.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0.05f);
            material.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0.3f);
            material.EnableKeyword(ShaderUtilities.Keyword_Glow);
            material.SetColor(ShaderUtilities.ID_GlowColor, new Color(1f, 0.6f, 0.1f, 0.6f));
            material.SetFloat(ShaderUtilities.ID_GlowOuter, 0.5f);
            material.SetFloat(ShaderUtilities.ID_GlowPower, 0.6f);
        }

        private static T Load<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null)
            {
                Debug.LogError($"[SlotTower Setup] 素材が見つからない: {path}");
            }

            return asset;
        }
    }
}
