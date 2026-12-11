using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace UnitySlotTower.Editor.Setup
{
    /// <summary>
    /// 図柄の仮の絵（2026-12-05 のアイコン）を当てはめる: Symbols フォルダの画像を UI 用の Sprite として取り込み、
    /// 開いているシーンにある旧図柄（文字の7・黒い帯・金色の二重丸）を同じ GameObject のまま画像に置き換える。
    /// 子の順番は変えない（SlotReelView は子の番号で図柄を切り替える）。何度実行しても同じ結果になる。
    /// </summary>
    internal static class SlotSymbolSpriteSetup
    {
        [MenuItem("Tools/UnitySlotTower/Setup/Apply Symbol Sprites (icons 1205)")]
        private static void Apply()
        {
            ImportSprites();
            var replaced = 0;
            for (var i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (!scene.isLoaded) continue;
                var count = 0;
                foreach (var root in scene.GetRootGameObjects())
                {
                    foreach (var t in root.GetComponentsInChildren<RectTransform>(true))
                    {
                        if (t != null && TryReplace(t)) count++;
                    }
                }

                if (count > 0)
                {
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                }

                replaced += count;
            }

            Debug.Log($"[SlotTower Setup] 図柄を画像に置き換えた: {replaced} 個。");
        }

        /// <summary>Symbols フォルダの PNG を UI 用の Sprite（ミップマップなし・透過あり）にする。</summary>
        public static void ImportSprites()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { SlotSymbolArt.SpriteFolder }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetImporter.GetAtPath(path) is not TextureImporter importer) continue;
                if (importer.textureType == TextureImporterType.Sprite && importer.spriteImportMode == SpriteImportMode.Single &&
                    !importer.mipmapEnabled && importer.alphaIsTransparency && importer.maxTextureSize == 1024)
                {
                    continue;
                }

                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.maxTextureSize = 1024;
                importer.SaveAndReimport();
            }
        }

        // 旧図柄なら画像に置き換えて true。
        private static bool TryReplace(RectTransform t)
        {
            var go = t.gameObject;
            string file;
            if (go.TryGetComponent<TextMeshProUGUI>(out var text) && text.text == "7" && t.childCount == 0 &&
                SlotSymbolArt.SevenFile(go.name, out file))
            {
                Object.DestroyImmediate(text);
            }
            else if (go.name == "Bar" && t.childCount == 0 && go.TryGetComponent<Image>(out var bar) && bar.sprite != null &&
                     bar.sprite.name == "UISprite")
            {
                file = "bar";
                t.anchorMin = Vector2.zero;
                t.anchorMax = Vector2.one;
                t.offsetMin = t.offsetMax = Vector2.zero;
            }
            else if (go.name == "Coin" && go.TryGetComponent<AspectRatioFitter>(out var fitter) && t.Find("Circle") != null &&
                     t.Find("Inner") != null)
            {
                file = "coin";
                for (var k = t.childCount - 1; k >= 0; k--) Object.DestroyImmediate(t.GetChild(k).gameObject);
                Object.DestroyImmediate(fitter);
                t.localScale = Vector3.one;
                t.anchorMin = Vector2.zero;
                t.anchorMax = Vector2.one;
                t.offsetMin = t.offsetMax = Vector2.zero;
            }
            else
            {
                return false;
            }

            var image = go.GetComponent<Image>() ?? go.AddComponent<Image>();
            SlotSymbolArt.SetSprite(image, file);
            return true;
        }
    }
}
