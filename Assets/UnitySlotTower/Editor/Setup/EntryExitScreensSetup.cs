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
            Assign(intro, ("stageMark", Art("Stage Flag")), ("crownMark", Art("Crown")), ("bossMark", Art("Boss")), ("bandSprite", Art("Band")), ("lights", lights));
            GuiKit.ImportArt();
            BuildResult(result, lights, root);

            // 所持金は桁が増えても1行のまま縮める（FR-008）。
            var money = Ref<TMP_Text>(status, "moneyText");
            if (!money.enableAutoSizing) money.fontSizeMax = money.fontSize;
            money.enableAutoSizing = true;
            money.fontSizeMin = 20f;
            money.margin = new Vector4(0f, 0f, 8f, 0f); // 太字の最後の字が枠を少し越えるぶん
            money.textWrappingMode = TextWrappingModes.NoWrap;
            KeepFont(money);

            Save(scene);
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

            // 上の窓: ぼかした街・ロゴ・開始・音量・下端の金の破片（見本 screens/title.png、位置は見本の px）。
            GuiKit.ImportArt();
            var panel = (RectTransform)root.Find("Title Panel");
            var window = Window(panel, new Color(0.3f, 0.32f, 0.4f));
            GuiKit.Gems(window);
            window.SetAsFirstSibling();

            var logo = (RectTransform)panel.Find("Logo");
            PauseScreenSetup.Place(logo, panel, Vector2.zero, Vector2.one);
            GuiKit.At(root, logo, 268f, 200f, 780f, 408f);
            if (logo.TryGetComponent<TextMeshProUGUI>(out var words)) Object.DestroyImmediate(words);
            if (!logo.TryGetComponent<Image>(out var picture)) picture = logo.gameObject.AddComponent<Image>();
            picture.sprite = Art("Logo");
            picture.preserveAspect = true;
            picture.raycastTarget = false;
            Motion(logo.gameObject, 0.45f, 0.7f, 0f, 0.012f, 3.2f);

            var start = title.StartButton;
            PauseScreenSetup.Place((RectTransform)start.transform, panel, Vector2.zero, Vector2.one);
            GuiKit.At(root, (RectTransform)start.transform, 438f, 650f, 440f, 170f);
            PauseScreenSetup.NeonButton(start, true);
            GuiKit.ButtonMark(start, "Play", 0.62f, Color.white, "Arrow", "Flag Mark", "Play");
            Motion(start.gameObject, 0f, 1f, 0f, 0.018f, 1.6f);

            var holder = (RectTransform)volume.transform;
            PauseScreenSetup.Place(holder, panel, Vector2.zero, Vector2.one);
            GuiKit.At(root, holder, 374f, 850f, 560f, 160f);
            PauseScreenSetup.NeonVolume(holder);
            Save(scene);
        }

        // Game の筐体の 3D モデル・光・リール窓を写す。操作部は見た目だけを写す（ランプと枚数は消えている、押せない）。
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
            var parts = new SerializedObject(slot.GetComponent<SlotCabinet>());
            var bet = ((Button)parts.FindProperty("betButton").objectReferenceValue).transform;
            var lever = slot.GetComponent<SlotCabinet>().LeverRect;
            var lampsOn = parts.FindProperty("betCoins");
            var lampsOff = parts.FindProperty("betSlots");
            for (var i = 0; i < lampsOn.arraySize; i++)
            {
                ((GameObject)lampsOn.GetArrayElementAtIndex(i).objectReferenceValue).SetActive(false);
                ((GameObject)lampsOff.GetArrayElementAtIndex(i).objectReferenceValue).SetActive(true);
            }

            var credit = slot.GetComponentInChildren<SevenSegment>(true);
            credit.Value = -1;
            var keep = new[] { slot.Find("Reel Window"), slot.Find(SlotCabinetFrameSetup.WindowLightsName), slot.Find("Control Deck"), slot.Find("Coin Icon"), credit.transform, bet, lever };
            foreach (var motion in slot.GetComponentsInChildren<SlotControlDeck>(true)) Object.DestroyImmediate(motion);
            Object.DestroyImmediate(slot.GetComponent<SlotCabinet>());
            foreach (var child in slot.Cast<Transform>().ToArray())
            {
                if (!keep.Contains(child)) Object.DestroyImmediate(child.gameObject);
            }

            foreach (var part in new[] { bet, lever, slot.Find("Coin Icon"), slot.Find("Control Deck") })
            {
                foreach (var label in part.GetComponentsInChildren<TextModeLabel>(true)) Object.DestroyImmediate(label.gameObject);
                foreach (var switcher in part.GetComponentsInChildren<TextModeLayout>(true)) Object.DestroyImmediate(switcher);
                foreach (var button in part.GetComponentsInChildren<Button>(true)) Object.DestroyImmediate(button);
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

        private static void BuildResult(ResultScreen result, SlotCabinetLights lights, RectTransform root)
        {
            // 後ろの板は見えないまま下の操作を遮る。中身は筐体の上の窓の中だけに置く。
            var panel = (RectTransform)Ref<GameObject>(result, "panel").transform;
            var blocker = panel.GetComponent<Image>();
            blocker.color = Color.clear;
            blocker.raycastTarget = true;
            var clear = Ref<GameObject>(result, "clearIcon");
            var gameOver = Ref<GameObject>(result, "gameOverIcon");
            foreach (var group in new[] { clear, gameOver }) group.transform.SetParent(panel, false); // 作り直しても消えないよう窓の外へ
            var window = Window(panel, new Color(0.3f, 0.3f, 0.36f));
            window.SetAsFirstSibling();

            var win = Group(clear, window);
            Picture(win, "Glow", "Glow", new Vector2(0f, 0.3f), new Vector2(1f, 1.24f), new Color(1f, 0.66f, 0.12f, 0.4f));
            Motion(Picture(win, "Rays", "Rays", new Vector2(-0.15f, 0.15f), new Vector2(1.15f, 1.39f), new Color(1f, 0.78f, 0.25f, 0.22f)), 0f, 1f, 7f, 0f);
            var flash = Picture(win, "Flash", "Glow", new Vector2(-0.1f, 0.2f), new Vector2(1.1f, 1.34f), new Color(1f, 0.97f, 0.85f, 0f)).GetComponent<Image>();
            Motion(Picture(win, "Trophy", "Trophy", new Vector2(0.36f, 0.65f), new Vector2(0.64f, 0.98f), Color.white), 0.4f, 0.2f, 0f, 0.015f);
            GuiKit.Gems(win);
            var confetti = Child(win, "Confetti", Vector2.zero, Vector2.one).gameObject.AddComponent<UiConfetti>();
            confetti.raycastTarget = false;

            var lose = Group(gameOver, window);
            Picture(lose, "Shade", null, Vector2.zero, Vector2.one, new Color(0.13f, 0.004f, 0.012f, 0.72f));
            Picture(lose, "Glow", "Glow", new Vector2(0.1f, 0.4f), new Vector2(0.9f, 1.16f), new Color(0.8f, 0.05f, 0.08f, 0.32f));
            Motion(Picture(lose, "Heart", "Broken Heart", new Vector2(0.375f, 0.675f), new Vector2(0.625f, 0.965f), Color.white), 0.35f, 1.5f, 0f, 0f);

            foreach (var name in new[] { "Floor Icon", "Floor", "Stage Track" })
            {
                var old = panel.Find(name);
                if (old != null) Object.DestroyImmediate(old.gameObject);
            }

            var track = Child(panel, "Stage Track", Vector2.zero, Vector2.one).gameObject.AddComponent<StageTrack>();
            GuiKit.At(root, (RectTransform)track.transform, 298f, 515f, 720f, 74f);
            Assign(track, ("crown", Art("Crown")));

            // 所持金とコイン: 斜めの板に、左に絵・右に金の数字。1行ずつ滑り込む（ResultScreen）。
            var rows = new CanvasGroup[2];
            foreach (var (index, row, icon, value, art) in new[]
                     {
                         (0, "Money Row", "Money Icon", "Money", $"{GuiKit.HudArt}/Money.png"),
                         (1, "Coins Row", "Coin Icon", "Coins", $"{SlotSymbolArt.SpriteFolder}/coin.png"),
                     })
            {
                var y = 614f + index * 108f;
                var old = panel.Find(row);
                var mark = (RectTransform)(panel.Find(icon) ?? old.Find(icon));
                var number = (RectTransform)(panel.Find(value) ?? old.Find(value));
                mark.SetParent(panel, false);
                number.SetParent(panel, false);
                if (old != null) Object.DestroyImmediate(old.gameObject);
                var holder = Child(panel, row, Vector2.zero, Vector2.one);
                rows[index] = holder.gameObject.AddComponent<CanvasGroup>();
                rows[index].blocksRaycasts = false;
                GuiKit.Lean(GuiKit.At(root, GuiKit.Child(holder, "Plate"), 276f, y, 764f, 92f), GuiKit.PlateFill, GuiKit.Hex("3f5673"), 2.5f, new Vector4(24f, 0f, 24f, 0f));

                // 前の絵（お札・コインの図形）は消し、文字あり版の名前だけ残す。
                foreach (var child in mark.Cast<Transform>().ToArray())
                {
                    if (child.GetComponent<TextModeLabel>() == null) Object.DestroyImmediate(child.gameObject);
                }

                if (mark.TryGetComponent<AspectRatioFitter>(out var fitter)) Object.DestroyImmediate(fitter);
                mark.SetParent(holder, false);
                number.SetParent(holder, false);
                GuiKit.Picture(mark, art, Color.white).enabled = true;
                GuiKit.At(root, mark, 318f, y + 4f, 96f, 84f);
                foreach (var caption in mark.GetComponentsInChildren<TextModeLabel>(true))
                {
                    var rect = (RectTransform)caption.transform;
                    rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
                    rect.offsetMin = Vector2.zero;
                    rect.offsetMax = new Vector2(360f, 56f);
                    foreach (var words in caption.GetComponentsInChildren<TMP_Text>(true)) words.alignment = TextAlignmentOptions.MidlineLeft;
                }

                var text = number.GetComponent<TMP_Text>();
                GuiKit.Number(text, 74f, GuiKit.Gold, TextAlignmentOptions.MidlineRight);
                GuiKit.At(root, number, 430f, y + 4f, 574f, 84f);
                KeepFont(text);
            }

            var retry = ResultButton(result.RetryButton, panel, root, true);
            var stageRetry = ResultButton(result.StageRetryButton, panel, root, true);
            var home = ResultButton(result.TitleButton, panel, root, false);
            Assign(result, ("moneyRow", rows[0]), ("coinsRow", rows[1]));
            Assign(result, ("stageTrack", track), ("lights", lights), ("clearFlash", flash), ("stageRetryFrame", stageRetry));
            var fields = new SerializedObject(result);
            var frames = fields.FindProperty("selectionFrames");
            frames.arraySize = 2;
            frames.GetArrayElementAtIndex(0).objectReferenceValue = retry;
            frames.GetArrayElementAtIndex(1).objectReferenceValue = home;
            fields.ApplyModifiedPropertiesWithoutUndo();
        }

        private static GameObject ResultButton(Button button, RectTransform panel, RectTransform root, bool main)
        {
            PauseScreenSetup.Place((RectTransform)button.transform, panel, Vector2.zero, Vector2.one);
            GuiKit.At(root, (RectTransform)button.transform, main ? 262f : 764f, 860f, main ? 470f : 290f, 146f);
            var selected = PauseScreenSetup.NeonButton(button, main);
            GuiKit.ButtonMark(button, main ? "Retry" : "Home", 0.66f, main ? Color.white : PauseScreenSetup.IconColor, "Arrow", "Flag Mark", "Play");
            return selected;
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
