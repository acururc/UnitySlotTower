using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnitySlotTower.Core.Ui;

namespace UnitySlotTower.Editor.Setup
{
    /// <summary>
    /// 数字と記号だけを含む静的な TextMeshPro フォントアセットを作り、TMP の既定フォントにする（T007、plan 8章）。
    /// それ以外の文字は字形がないため表示できない。
    /// </summary>
    internal static class NumericFontSetup
    {
        public const string FontAssetPath = "Assets/UnitySlotTower/Art/Fonts/NumericOnly SDF.asset";
        private const string SourceFontPath = "Assets/TextMesh Pro/Fonts/LiberationSans.ttf";
        private const string TmpSettingsPath = "Assets/TextMesh Pro/Resources/TMP Settings.asset";

        [MenuItem("Tools/UnitySlotTower/Setup/Import TMP Essentials")]
        private static void ImportEssentials()
        {
            if (File.Exists(TmpSettingsPath))
            {
                Debug.LogWarning("[SlotTower Setup] TMP Essential Resources は導入済み。");
                return;
            }

            TMP_PackageResourceImporter.ImportResources(true, false, false);
        }

        [MenuItem("Tools/UnitySlotTower/Setup/Create Numeric Font")]
        private static void CreateNumericFont()
        {
            if (File.Exists(FontAssetPath))
            {
                Debug.LogWarning($"[SlotTower Setup] {FontAssetPath} は既にあるため作成しない。");
                return;
            }

            var source = AssetDatabase.LoadAssetAtPath<Font>(SourceFontPath);
            if (source == null)
            {
                Debug.LogError($"[SlotTower Setup] {SourceFontPath} がない。先に Import TMP Essentials を実行する。");
                return;
            }

            // 2枚目以降のアトラスは保存されないので、全字が1枚に入る大きさにし、複数アトラスは使わない（T308）。
            var font = TMP_FontAsset.CreateFontAsset(source, 90, 9, GlyphRenderMode.SDFAA, 512, 512,
                AtlasPopulationMode.Dynamic, false);
            font.name = Path.GetFileNameWithoutExtension(FontAssetPath);
            if (!font.TryAddCharacters(NumericText.AllowedCharacters, out var missing))
            {
                Debug.LogError($"[SlotTower Setup] 元フォントに字形がない文字: {missing}");
                return;
            }

            font.atlasPopulationMode = AtlasPopulationMode.Static;

            Directory.CreateDirectory(Path.GetDirectoryName(FontAssetPath));
            AssetDatabase.CreateAsset(font, FontAssetPath);
            font.atlasTexture.name = font.name + " Atlas";
            font.material.name = font.name + " Material";
            AssetDatabase.AddObjectToAsset(font.atlasTexture, font);
            AssetDatabase.AddObjectToAsset(font.material, font);

            var settings = AssetDatabase.LoadAssetAtPath<TMP_Settings>(TmpSettingsPath);
            if (settings != null)
            {
                var serialized = new SerializedObject(settings);
                serialized.FindProperty("m_defaultFontAsset").objectReferenceValue = font;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(settings);
            }

            EditorUtility.SetDirty(font);
            AssetDatabase.SaveAssets();
            Debug.Log($"[SlotTower Setup] {FontAssetPath} を作成し、TMP の既定フォントにした。");
        }

        private const string MetalFontPath = "Assets/UnitySlotTower/Art/Fonts/BarlowSemiCondensed-BoldItalic.ttf";
        private const string MetalFacePath = "Assets/UnitySlotTower/Art/Fonts/Metal Face.png";

        /// <summary>
        /// 数字専用フォントの中身を、縁取りのある金属の斜めの数字に差し替える（spec 032 FR-003）。名前・GUID・材質の参照は
        /// そのままなので、全画面の数字が一度に替わる。面に貼る明暗の帯は文字の色に掛かるので、色は今までどおり文字の色で決める。
        /// </summary>
        [MenuItem("Tools/UnitySlotTower/Setup/Metal Numbers (spec 032)")]
        private static void MakeMetal()
        {
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
            var source = AssetDatabase.LoadAssetAtPath<Font>(MetalFontPath);
            if (font == null || source == null)
            {
                Debug.LogError($"[SlotTower Setup] {FontAssetPath} か {MetalFontPath} がない。");
                return;
            }

            var made = TMP_FontAsset.CreateFontAsset(source, 180, 28, GlyphRenderMode.SDFAA, 2048, 1024, AtlasPopulationMode.Dynamic, false);
            if (!made.TryAddCharacters(NumericText.AllowedCharacters, out var missing))
            {
                Debug.LogError($"[SlotTower Setup] 元フォントに字形がない文字: {missing}");
                return;
            }

            made.atlasPopulationMode = AtlasPopulationMode.Static;
            var name = font.name;
            var atlas = font.atlasTexture;
            var material = font.material;
            var atlasName = atlas.name;
            var materialName = material.name;
            EditorUtility.CopySerialized(made.atlasTexture, atlas);
            EditorUtility.CopySerialized(made.material, material);
            EditorUtility.CopySerialized(made, font);
            font.name = name;
            atlas.name = atlasName;
            material.name = materialName;
            font.atlasTextures = new[] { atlas };
            font.material = material;
            font.boldStyle = 0f; // 元の字が太字なので、太字の指定で更に太らせない
            font.boldSpacing = 0f;

            material.shader = Shader.Find("TextMeshPro/Distance Field");
            material.SetTexture(ShaderUtilities.ID_MainTex, atlas);
            material.SetTexture(ShaderUtilities.ID_FaceTex, MetalFace());
            material.SetColor(ShaderUtilities.ID_FaceColor, Color.white);
            material.SetFloat(ShaderUtilities.ID_FaceDilate, 0.3f);
            material.SetColor(ShaderUtilities.ID_OutlineColor, new Color(0.02f, 0.03f, 0.06f, 1f));
            material.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.3f);
            EditorUtility.SetDirty(font);
            EditorUtility.SetDirty(atlas);
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssets();
            Debug.Log("[SlotTower Setup] 数字を金属の見た目にした（spec 032）。");
        }

        // 上が白、まん中のすぐ下で暗く折れて、下へまた明るくなる帯。
        private static Texture2D MetalFace()
        {
            const int height = 128;
            var texture = new Texture2D(4, height, TextureFormat.RGBA32, false);
            var stops = new[] { (0f, 1f), (0.2f, 1f), (0.49f, 0.9f), (0.53f, 0.6f), (0.8f, 0.96f), (1f, 1f) };
            for (var y = 0; y < height; y++)
            {
                var down = 1f - (y + 0.5f) / height;
                var i = 1;
                while (i < stops.Length - 1 && stops[i].Item1 < down) i++;
                var light = Mathf.Lerp(stops[i - 1].Item2, stops[i].Item2, Mathf.InverseLerp(stops[i - 1].Item1, stops[i].Item1, down));
                for (var x = 0; x < 4; x++) texture.SetPixel(x, y, new Color(light, light, light, 1f));
            }

            File.WriteAllBytes(MetalFacePath, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(MetalFacePath);
            var importer = (TextureImporter)AssetImporter.GetAtPath(MetalFacePath);
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(MetalFacePath);
        }

        /// <summary>許可文字（<see cref="NumericText.AllowedCharacters"/>）に増えた字を既存のフォントに足す（T316 の小数点）。</summary>
        [MenuItem("Tools/UnitySlotTower/Setup/Add Missing Characters To Numeric Font")]
        private static void AddMissingCharacters()
        {
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
            if (font == null)
            {
                Debug.LogError($"[SlotTower Setup] {FontAssetPath} がない。先に Create Numeric Font を実行する。");
                return;
            }

            if (font.HasCharacters(NumericText.AllowedCharacters))
            {
                Debug.LogWarning("[SlotTower Setup] 数字専用フォントは許可文字をすべて持っている。");
                return;
            }

            font.atlasPopulationMode = AtlasPopulationMode.Dynamic;
            var added = font.TryAddCharacters(NumericText.AllowedCharacters, out var missing);
            font.atlasPopulationMode = AtlasPopulationMode.Static;
            EditorUtility.SetDirty(font);
            AssetDatabase.SaveAssets();
            if (!added)
            {
                Debug.LogError($"[SlotTower Setup] 足せなかった文字: {missing}");
                return;
            }

            Debug.Log("[SlotTower Setup] 数字専用フォントに足りない文字を足した。");
        }
    }
}
