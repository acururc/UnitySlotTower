using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnitySlotTower.Battle;
using UnitySlotTower.Core.Layout;
using UnitySlotTower.Flow;
using UnitySlotTower.Layout;
using UnitySlotTower.Slot;
using UnitySlotTower.Ui;

namespace UnitySlotTower.Editor.Setup
{
    /// <summary>
    /// spec 029: タイトル・ステージ開始・リザルトの見た目。Game を先に、Title をあとに実行する（Title は Game の筐体を写す）。
    /// 何度でも実行できる。筐体（T614）・音（spec 014）の Setup を再実行したら、そのあとで両方を再実行する。
    /// </summary>
    internal static class EntryExitScreensSetup
    {
        private const string ArtFolder = "Assets/UnitySlotTower/Art/Ui/Screens";
        private const string WindowName = "Window";

        // 筐体の上の窓（Portrait Root の割合）。下端はボタン台のすぐ上。
        private static readonly Vector2 WindowMin = new Vector2(0f, PortraitLayout.SlotAreaTop + 0.003f);

        [MenuItem("Tools/UnitySlotTower/Setup/Game Entry and Exit Screens (spec 029)")]
        private static void BuildGame()
        {
            var scene = SceneManager.GetActiveScene();
            var root = GameObject.Find("Portrait Root")?.transform as RectTransform;
            var result = Object.FindAnyObjectByType<ResultScreen>(FindObjectsInactive.Include);
            var intro = Object.FindAnyObjectByType<BattleIntroView>(FindObjectsInactive.Include);
            var lights = Object.FindAnyObjectByType<SlotCabinetLights>(FindObjectsInactive.Include);
            var status = Object.FindAnyObjectByType<OperationBarStatus>(FindObjectsInactive.Include);
            if (scene.name != GameSession.GameScene || root == null || result == null || intro == null || lights == null || status == null)
            {
                Debug.LogError("[SlotTower Setup] リザルト・開始の演出・筐体の光のある Game シーンを開いてください。");
                return;
            }

            ImportArt();
            Assign(intro, ("swordMark", Art("Sword")), ("crownMark", Art("Crown")), ("bossMark", Art("Boss")), ("bandSprite", Art("Band")), ("lights", lights));
            BuildResult(result, lights, root.rect.width / PauseScreenSetup.MockRootWidth);

            // 所持金は桁が増えても1行のまま縮める（FR-008）。
            var money = Ref<TMP_Text>(status, "moneyText");
            if (!money.enableAutoSizing) money.fontSizeMax = money.fontSize;
            money.enableAutoSizing = true;
            money.fontSizeMin = 20f;
            money.margin = new Vector4(0f, 0f, 8f, 0f); // 太字の最後の字が枠を少し越えるぶん
            money.textWrappingMode = TextWrappingModes.NoWrap;
            KeepFont(money);

            // 音量はタイトルと同じ印にそろえる。
            var volume = Object.FindAnyObjectByType<SoundVolumePanel>(FindObjectsInactive.Include);
            if (volume != null) SoundMarks((RectTransform)volume.transform);
            Save(scene);
        }

        // 音量の印（音符・スピーカー）を1枚の絵に替え、つまみを丸くする。
        private static void SoundMarks(RectTransform holder)
        {
            foreach (var (path, art) in new[] { ("Panel/Bgm Row/Note Icon", "Note"), ("Panel/Se Row/Speaker Icon", "Speaker") })
            {
                var icon = (RectTransform)holder.Find(path);
                foreach (var child in icon.Cast<Transform>().ToArray()) Object.DestroyImmediate(child.gameObject);
                Picture(icon, "Mark", art, new Vector2(0f, -0.05f), new Vector2(1f, 1.05f), PauseScreenSetup.IconColor);
            }

            foreach (var slider in holder.GetComponentsInChildren<Slider>(true))
            {
                // 高さは溝の太さが足されるので、その分を引いて正円にする。
                var knob = slider.handleRect;
                knob.sizeDelta = new Vector2(knob.sizeDelta.x, knob.sizeDelta.x - ((RectTransform)knob.parent).rect.height);
            }
        }

        [MenuItem("Tools/UnitySlotTower/Setup/Title Screen (spec 029)")]
        private static void BuildTitle()
        {
            var scene = SceneManager.GetActiveScene();
            var title = Object.FindAnyObjectByType<TitleScreen>(FindObjectsInactive.Include);
            var volume = Object.FindAnyObjectByType<SoundVolumePanel>(FindObjectsInactive.Include);
            var layout = Object.FindAnyObjectByType<PortraitScreenLayout>(FindObjectsInactive.Include);
            var root = GameObject.Find("Portrait Root")?.transform as RectTransform;
            if (scene.name != GameSession.TitleScene || title == null || volume == null || layout == null || root == null || scene.isDirty)
            {
                Debug.LogError("[SlotTower Setup] 保存済みの Title シーンだけを開いてください。");
                return;
            }

            ImportArt();
            foreach (var name in new[] { SlotCabinetFrameSetup.ModelName, "Cabinet Directional Light" })
            {
                foreach (var old in scene.GetRootGameObjects().Where(g => g.name == name).ToArray()) Object.DestroyImmediate(old);
            }

            foreach (var name in new[] { "Slot Area", "Backdrop" })
            {
                var old = root.Find(name);
                if (old != null) Object.DestroyImmediate(old.gameObject);
            }

            var game = EditorSceneManager.OpenScene(scene.path.Replace(GameSession.TitleScene, GameSession.GameScene), OpenSceneMode.Additive);
            try
            {
                CopyCabinet(game, scene, root, title, layout);
            }
            finally
            {
                EditorSceneManager.CloseScene(game, true);
            }

            // 黒で塗るだけのカメラは、筐体を写すカメラより先に描く。
            GameObject.Find("Background Camera").GetComponent<Camera>().depth = -100f;

            // 上の窓: ぼかした街・ロゴ・開始・音量。
            var k = root.rect.width / PauseScreenSetup.MockRootWidth;
            var panel = (RectTransform)root.Find("Title Panel");
            var window = Window(panel, Color.white);
            window.SetAsFirstSibling();

            var logo = (RectTransform)panel.Find("Logo");
            PauseScreenSetup.Place(logo, panel, At(0.13f, 0.51f), At(0.87f, 0.965f));
            if (logo.TryGetComponent<TextMeshProUGUI>(out var words)) Object.DestroyImmediate(words);
            if (!logo.TryGetComponent<Image>(out var picture)) picture = logo.gameObject.AddComponent<Image>();
            picture.sprite = Art("Logo");
            picture.preserveAspect = true;
            picture.raycastTarget = false;
            Motion(logo.gameObject, 0.45f, 0.7f, 0f, 0.012f, 3.2f);

            var start = title.StartButton;
            PauseScreenSetup.Place((RectTransform)start.transform, panel, At(0.33f, 0.29f), At(0.67f, 0.455f));
            Mark(start, "Play", 0.8f);
            // 選べるボタンは1つだけなので、いつも選ばれた見た目にする。
            PauseScreenSetup.NeonButton(start, k).SetActive(true);
            Motion(start.gameObject, 0f, 1f, 0f, 0.018f, 1.6f);

            var holder = (RectTransform)volume.transform;
            PauseScreenSetup.Place(holder, panel, At(0.2f, 0.04f), At(0.8f, 0.225f));
            PauseScreenSetup.NeonVolume(holder, k);
            SoundMarks(holder);
            Save(scene);
        }

        // Game の筐体の 3D モデル・光・リール窓を写す。操作（レバー・BET・コイン）は写さない。
        private static void CopyCabinet(Scene game, Scene scene, RectTransform root, TitleScreen title, PortraitScreenLayout layout)
        {
            var roots = game.GetRootGameObjects();
            var sourceModel = roots.First(g => g.name == SlotCabinetFrameSetup.ModelName);
            var sourceSun = roots.First(g => g.name == "Directional Light");
            var sourceRoot = (RectTransform)roots.First(g => g.name == "UI Canvas").transform.Find("Portrait Root");
            var sourceSlot = (RectTransform)sourceRoot.Find("Slot Area");

            root.anchorMin = sourceRoot.anchorMin;
            root.anchorMax = sourceRoot.anchorMax;
            root.pivot = sourceRoot.pivot;
            root.anchoredPosition = sourceRoot.anchoredPosition;
            root.sizeDelta = sourceRoot.sizeDelta;

            var model = Object.Instantiate(sourceModel);
            model.name = sourceModel.name;
            SceneManager.MoveGameObjectToScene(model, scene);
            var sun = Object.Instantiate(sourceSun);
            sun.name = "Cabinet Directional Light";
            SceneManager.MoveGameObjectToScene(sun, scene);

            var slot = Object.Instantiate(sourceSlot.gameObject, root, false).GetComponent<RectTransform>();
            slot.name = sourceSlot.name;
            slot.SetAsFirstSibling();
            Object.DestroyImmediate(slot.GetComponent<SlotCabinet>());
            foreach (var child in slot.Cast<Transform>().ToArray())
            {
                if (child.name != "Reel Window" && child.name != SlotCabinetFrameSetup.WindowLightsName) Object.DestroyImmediate(child.gameObject);
            }

            foreach (var graphic in slot.GetComponentsInChildren<Graphic>(true)) graphic.raycastTarget = false;

            // 写したモデルの光は元のシーンの UI を指したままなので、写した方へ結び直す。
            var source = new SerializedObject(sourceModel.GetComponent<SlotCabinetLights>());
            var lights = model.GetComponent<SlotCabinetLights>();
            var copy = new SerializedObject(lights);
            copy.FindProperty("cabinet").objectReferenceValue = null;
            copy.FindProperty("waveOrigin").objectReferenceValue = slot.Find("Reel Window");
            foreach (var name in new[] { "windowLights", "windowGlows" })
            {
                var from = source.FindProperty(name);
                var to = copy.FindProperty(name);
                for (var i = 0; i < from.arraySize; i++)
                {
                    var original = ((Image)from.GetArrayElementAtIndex(i).objectReferenceValue).transform;
                    to.GetArrayElementAtIndex(i).objectReferenceValue = slot.Find(PathFrom(sourceSlot, original)).GetComponent<Image>();
                }
            }

            copy.ApplyModifiedPropertiesWithoutUndo();
            Assign(layout, ("cabinetCamera", model.GetComponentInChildren<Camera>(true)));

            var reels = slot.GetComponentsInChildren<SlotReelView>(true).OrderBy(r => r.transform.position.x).ToArray();
            var speeds = new[] { 0.55f, 0.75f, 0.65f };
            for (var i = 0; i < reels.Length; i++)
            {
                // ゆっくりなので残像は要らない。
                var reel = new SerializedObject(reels[i]);
                reel.FindProperty("symbolsPerSecond").floatValue = speeds[i % speeds.Length];
                reel.FindProperty("blurAlphas").arraySize = 0;
                reel.ApplyModifiedPropertiesWithoutUndo();
            }

            if (!title.TryGetComponent<TitleReels>(out var idle)) idle = title.gameObject.AddComponent<TitleReels>();
            var fields = new SerializedObject(idle);
            fields.FindProperty("lights").objectReferenceValue = lights;
            var list = fields.FindProperty("reels");
            list.arraySize = reels.Length;
            for (var i = 0; i < reels.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = reels[i];
            fields.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildResult(ResultScreen result, SlotCabinetLights lights, float k)
        {
            // 後ろの板は見えないまま下の操作を遮る。中身は筐体の上の窓の中だけに置く。
            var panel = (RectTransform)Ref<GameObject>(result, "panel").transform;
            var blocker = panel.GetComponent<Image>();
            blocker.color = Color.clear;
            blocker.raycastTarget = true;
            var clear = Ref<GameObject>(result, "clearIcon");
            var gameOver = Ref<GameObject>(result, "gameOverIcon");
            foreach (var group in new[] { clear, gameOver }) group.transform.SetParent(panel, false); // 作り直しても消えないよう窓の外へ
            var window = Window(panel, new Color(0.62f, 0.62f, 0.66f));
            window.SetAsFirstSibling();

            var win = Group(clear, window);
            Picture(win, "Glow", "Glow", new Vector2(0f, 0.3f), new Vector2(1f, 1.24f), new Color(1f, 0.66f, 0.12f, 0.4f));
            Motion(Picture(win, "Rays", "Rays", new Vector2(-0.15f, 0.15f), new Vector2(1.15f, 1.39f), new Color(1f, 0.78f, 0.25f, 0.22f)), 0f, 1f, 7f, 0f);
            var flash = Picture(win, "Flash", "Glow", new Vector2(-0.1f, 0.2f), new Vector2(1.1f, 1.34f), new Color(1f, 0.97f, 0.85f, 0f)).GetComponent<Image>();
            Motion(Picture(win, "Trophy", "Trophy", new Vector2(0.32f, 0.585f), new Vector2(0.68f, 0.965f), Color.white), 0.4f, 0.2f, 0f, 0.015f);
            var confetti = Child(win, "Confetti", Vector2.zero, Vector2.one).gameObject.AddComponent<UiConfetti>();
            confetti.raycastTarget = false;

            var lose = Group(gameOver, window);
            Picture(lose, "Shade", null, Vector2.zero, Vector2.one, new Color(0.13f, 0.004f, 0.012f, 0.72f));
            Picture(lose, "Glow", "Glow", new Vector2(0.1f, 0.4f), new Vector2(0.9f, 1.16f), new Color(0.8f, 0.05f, 0.08f, 0.32f));
            Motion(Picture(lose, "Heart", "Broken Heart", new Vector2(0.34f, 0.628f), new Vector2(0.66f, 0.932f), Color.white), 0.35f, 1.5f, 0f, 0f);

            foreach (var name in new[] { "Floor Icon", "Floor", "Stage Track" })
            {
                var old = panel.Find(name);
                if (old != null) Object.DestroyImmediate(old.gameObject);
            }

            var track = Child(panel, "Stage Track", At(0.17f, 0.475f), At(0.83f, 0.565f)).gameObject.AddComponent<StageTrack>();
            Assign(track, ("crown", Art("Crown")));

            foreach (var (name, min, max) in new[]
                     {
                         ("Money Icon", At(0.17f, 0.325f), At(0.26f, 0.405f)), ("Money", At(0.28f, 0.31f), At(0.6f, 0.42f)),
                         ("Coin Icon", At(0.64f, 0.325f), At(0.72f, 0.405f)), ("Coins", At(0.74f, 0.31f), At(0.93f, 0.42f)),
                     })
            {
                PauseScreenSetup.Place((RectTransform)panel.Find(name), panel, min, max);
            }

            // 文字あり版の欄の名前は、絵の上に左をそろえて置く。
            foreach (var name in new[] { "Money Icon", "Coin Icon" })
            {
                foreach (var caption in panel.Find(name).GetComponentsInChildren<TextModeLabel>(true))
                {
                    var rect = (RectTransform)caption.transform;
                    rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
                    rect.offsetMin = Vector2.zero;
                    rect.offsetMax = new Vector2(360f, 56f);
                    foreach (var words in caption.GetComponentsInChildren<TMP_Text>(true)) words.alignment = TextAlignmentOptions.MidlineLeft;
                }
            }

            foreach (var text in new[] { Ref<TMP_Text>(result, "moneyText"), Ref<TMP_Text>(result, "slotCoinsText") })
            {
                text.textWrappingMode = TextWrappingModes.NoWrap;
                text.fontSizeMax = 84f;
                text.fontStyle = FontStyles.Bold;
                text.alignment = TextAlignmentOptions.MidlineLeft;
                KeepFont(text);
            }

            var left = (At(0.12f, 0.075f), At(0.56f, 0.24f));
            var retry = ResultButton(result.RetryButton, panel, left, "Retry", k);
            var stageRetry = ResultButton(result.StageRetryButton, panel, left, "Retry", k);
            var home = ResultButton(result.TitleButton, panel, (At(0.61f, 0.075f), At(0.88f, 0.24f)), "Home", k);
            Assign(result, ("stageTrack", track), ("lights", lights), ("clearFlash", flash), ("stageRetryFrame", stageRetry));
            var fields = new SerializedObject(result);
            var frames = fields.FindProperty("selectionFrames");
            frames.arraySize = 2;
            frames.GetArrayElementAtIndex(0).objectReferenceValue = retry;
            frames.GetArrayElementAtIndex(1).objectReferenceValue = home;
            fields.ApplyModifiedPropertiesWithoutUndo();
        }

        private static GameObject ResultButton(Button button, RectTransform panel, (Vector2 min, Vector2 max) at, string mark, float k)
        {
            PauseScreenSetup.Place((RectTransform)button.transform, panel, at.min, at.max);
            Mark(button, mark, 0.8f);
            return PauseScreenSetup.NeonButton(button, k);
        }

        // ボタンの印を絵に替える（前の三角・旗は消す）。
        private static void Mark(Button button, string art, float size)
        {
            foreach (var name in new[] { "Arrow", "Flag Mark", "Play", "Mark" })
            {
                var old = button.transform.Find(name);
                if (old != null) Object.DestroyImmediate(old.gameObject);
            }

            var half = size * 0.5f;
            Picture((RectTransform)button.transform, "Mark", art, new Vector2(0f, 0.5f - half), new Vector2(1f, 0.5f + half), PauseScreenSetup.IconColor);
        }

        // 結果ごとの絵の入れ物。文字あり版の見出しだけ残し、ほかは作り直す。
        private static RectTransform Group(GameObject target, RectTransform window)
        {
            var rect = (RectTransform)target.transform;
            foreach (var child in rect.Cast<Transform>().ToArray())
            {
                if (child.GetComponent<TextModeLabel>() == null)
                {
                    Object.DestroyImmediate(child.gameObject);
                    continue;
                }

                var label = (RectTransform)child;
                label.anchorMin = new Vector2(0.2f, 0.56f);
                label.anchorMax = new Vector2(0.8f, 0.64f);
                label.offsetMin = label.offsetMax = Vector2.zero;
            }

            if (target.TryGetComponent<Image>(out var medal)) Object.DestroyImmediate(medal);
            PauseScreenSetup.Place(rect, window, Vector2.zero, Vector2.one);
            return rect;
        }

        // 窓の地（ぼかした街）。はみ出す絵は窓で切る。
        private static RectTransform Window(RectTransform panel, Color tint)
        {
            var old = panel.Find(WindowName);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var window = Child(panel, WindowName, WindowMin, Vector2.one);
            window.gameObject.AddComponent<RectMask2D>();
            Motion(Picture(window, "City", "City", Vector2.zero, Vector2.one, tint, false), 0f, 1f, 0f, 0f);
            // 端が見えないよう少し大きく置き、ゆっくり寄り引きする。
            var city = (RectTransform)window.Find("City");
            city.anchorMin = new Vector2(-0.05f, -0.05f);
            city.anchorMax = new Vector2(1.05f, 1.05f);
            city.GetComponent<UiMotion>().Configure(0f, 1f, 0f, 0.03f, 18f);
            return window;
        }

        // 窓の中の割合を Portrait Root の割合にする。
        private static Vector2 At(float x, float y) => new Vector2(x, Mathf.Lerp(WindowMin.y, 1f, y));

        private static GameObject Picture(RectTransform parent, string name, string art, Vector2 min, Vector2 max, Color color, bool keepAspect = true)
        {
            var image = Child(parent, name, min, max).gameObject.AddComponent<Image>();
            image.sprite = art != null ? Art(art) : null;
            image.color = color;
            image.preserveAspect = keepAspect && art != null;
            image.raycastTarget = false;
            return image.gameObject;
        }

        private static void Motion(GameObject target, float popSeconds, float popFrom, float spin, float pulse, float pulseSeconds = 2.4f)
        {
            if (!target.TryGetComponent<UiMotion>(out var motion)) motion = target.AddComponent<UiMotion>();
            motion.Configure(popSeconds, popFrom, spin, pulse, pulseSeconds);
            EditorUtility.SetDirty(motion);
        }

        private static RectTransform Child(RectTransform parent, string name, Vector2 min, Vector2 max)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.gameObject.layer = parent.gameObject.layer;
            rect.SetParent(parent, false);
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        private static string PathFrom(Transform root, Transform target)
        {
            var names = new List<string>();
            for (var t = target; t != root; t = t.parent) names.Insert(0, t.name);
            return string.Join("/", names);
        }

        private static Sprite Art(string name)
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{ArtFolder}/{name}.png");
            if (sprite == null) throw new System.InvalidOperationException($"絵がない: {ArtFolder}/{name}.png");
            return sprite;
        }

        private static void ImportArt()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { ArtFolder }))
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid));
                if (importer.textureType == TextureImporterType.Sprite && importer.textureCompression == TextureImporterCompression.Uncompressed) continue;
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = true; // 縮めて出すときのぎざぎざを防ぐ
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.textureCompression = TextureImporterCompression.Uncompressed; // 圧縮すると印の周りに点のごみが出る
                importer.SaveAndReimport();
            }
        }

        // 文字あり版の切り替えは Play の開始時に、持っている字の大きさを書き戻す。いまの設定を両方の版に持たせる。
        private static void KeepFont(TMP_Text label)
        {
            EditorUtility.SetDirty(label);
            if (!label.TryGetComponent<TextModeLayout>(out var layout)) return;
            var now = TextModeLayout.Read(label.gameObject);
            TextModeLayout.State With(TextModeLayout.State state)
            {
                state.autoSize = now.autoSize;
                state.fontSize = now.fontSize;
                state.fontSizeMin = now.fontSizeMin;
                state.fontSizeMax = now.fontSizeMax;
                return state;
            }

            layout.Configure(layout.Affected, With(layout.NoText), With(layout.Text));
            EditorUtility.SetDirty(layout);
        }

        private static T Ref<T>(Object target, string name) where T : Object =>
            new SerializedObject(target).FindProperty(name).objectReferenceValue as T;

        private static void Assign(Object target, params (string name, Object value)[] values)
        {
            var fields = new SerializedObject(target);
            foreach (var (name, value) in values) fields.FindProperty(name).objectReferenceValue = value;
            fields.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void Save(Scene scene)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[SlotTower Setup] {scene.name} の入口と出口の画面を作った（spec 029）。");
        }
    }
}
