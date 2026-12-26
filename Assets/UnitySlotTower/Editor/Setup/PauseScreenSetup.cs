using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnitySlotTower.Battle;
using UnitySlotTower.Flow;
using UnitySlotTower.Ui;

namespace UnitySlotTower.Editor.Setup
{
    /// <summary>
    /// spec 026: 一時停止中の画面。暗幕と板を作り、再開ボタンを置いて、帯のヘルプ・ホームのボタンと音量を板へ移す。
    /// `Sound (spec 014)`・`Pause Menu (T423)`・`Help Screen` の Setup を再実行したら、そのあとでこれを再実行する。
    /// </summary>
    internal static class PauseScreenSetup
    {
        private const string RootName = "Pause Screen";
        private const string InputActionsPath = "Assets/InputSystem_Actions.inputactions";
        private static readonly Color ShadeColor = new Color(4f / 255f, 6f / 255f, 12f / 255f, NeonFrame.DarkAlpha(0.66f));

        // 案 C ネオンの色と大きさ（見本 pause-menu.html の値。半透明はリニア色空間でも見本どおりに見えるよう NeonFrame で補正）。
        internal const float MockRootWidth = 438f;
        internal static readonly Color IconColor = new Color(0.741f, 0.941f, 1f, 1f);
        private static readonly string[] OldLooks = { UiSkin.SkinName, "Frame", "Pause Frame", "Neon", "Selected" };

        [MenuItem("Tools/UnitySlotTower/Setup/Pause Screen (spec 026)")]
        private static void Build()
        {
            var scene = SceneManager.GetActiveScene();
            var root = GameObject.Find("Portrait Root")?.transform as RectTransform;
            var band = root?.Find("Top Band") as RectTransform;
            var help = root?.GetComponentInChildren<HelpScreen>(true);
            var quit = help != null ? help.GetComponent<QuitToTitle>() : null;
            var battle = Object.FindAnyObjectByType<BattleController>();
            var run = Object.FindAnyObjectByType<RunController>();
            var old = root?.Find(RootName);
            // Sound の Setup を再実行すると音量は Portrait Root の直下に作り直されるので、そちらを優先する（板の中の古いものは板と一緒に消える）。
            var volume = root != null ? root.Find("Sound Volume")?.GetComponent<SoundVolumePanel>() : null;
            if (volume == null && old != null) volume = old.GetComponentInChildren<SoundVolumePanel>(true);
            if (scene.name != GameSession.GameScene || root == null || band == null || help == null || help.OpenButton == null ||
                quit == null || quit.HomeButton == null || battle == null || run == null || volume == null)
            {
                Debug.LogError("[SlotTower Setup] 帯・早見表・確認・音量のある Game シーンを開いてください。");
                return;
            }

            // 作り直すときは、いま使われているものを外へ戻してから古い画面を消す（作り直された古いボタン・音量は一緒に消える）。
            if (old != null)
            {
                if (volume.transform.IsChildOf(old)) volume.transform.SetParent(root, false);
                if (help.OpenButton.transform.IsChildOf(old)) help.OpenButton.transform.SetParent(band.Find("Status"), false);
                if (quit.HomeButton.transform.IsChildOf(old)) quit.HomeButton.transform.SetParent(band.Find("Status"), false);
                Object.DestroyImmediate(old.gameObject);
            }

            var screen = Rect(root, RootName, Vector2.zero, Vector2.one);
            // 一時停止できるのは結果・3択の外で、ヘルプと確認の間は板を隠すので、いちばん上に置いて案内の印なども覆う。
            screen.SetAsLastSibling();
            var panel = Rect(screen, "Panel", Vector2.zero, Vector2.one);

            // 暗幕は見た目だけ。クリックを止めるのは帯より下だけにして、帯の一時停止ボタンを押せるままにする（FR-003）。
            // Portrait Root は筐体の枠の内側だけなので、暗幕は外へ広げて画面全体を覆う（FR-001）。
            var shade = ImageAt(panel, "Shade", Vector2.zero, Vector2.one, ShadeColor).rectTransform;
            shade.offsetMin = new Vector2(-3000f, -3000f);
            shade.offsetMax = new Vector2(3000f, 3000f);
            var corners = new Vector3[4];
            band.GetWorldCorners(corners);
            var bandBottom = Mathf.Clamp01(Rect01(root, root.InverseTransformPoint(corners[0])).y);
            var blocker = ImageAt(panel, "Blocker", Vector2.zero, new Vector2(1f, bandBottom), Color.clear);
            blocker.raycastTarget = true;

            // 見た目は spec 032（見本 screens/pause.png）。位置は見本の px。
            var board = ImageAt(panel, "Board", Vector2.zero, Vector2.one, Color.clear);
            board.raycastTarget = true;
            GuiKit.At(root, board.rectTransform, 318f, 300f, 680f, 720f);
            GuiKit.Frame(GuiKit.Child(board.transform, "Frame"), GuiKit.PlateFill, GuiKit.Blue, 3.5f, 44f, 14f);

            var resume = ButtonAt(board.transform, "Resume Button", Vector2.zero, Vector2.one);
            var retry = ButtonAt(board.transform, "Retry Button", Vector2.zero, Vector2.one);
            var open = (RectTransform)help.OpenButton.transform;
            var home = (RectTransform)quit.HomeButton.transform;
            Place(open, board.transform, Vector2.zero, Vector2.one);
            Place(home, board.transform, Vector2.zero, Vector2.one);
            GuiKit.At(root, (RectTransform)resume.transform, 370f, 356f, 576f, 210f);
            GuiKit.At(root, open, 370f, 600f, 176f, 150f);
            GuiKit.At(root, (RectTransform)retry.transform, 570f, 600f, 176f, 150f);
            GuiKit.At(root, home, 770f, 600f, 176f, 150f);

            var frames = new GameObject[4];
            var buttons = new[] { resume, help.OpenButton, retry, quit.HomeButton };
            for (var i = 0; i < buttons.Length; i++) frames[i] = NeonButton(buttons[i], i == 0);
            GuiKit.ButtonMark(resume, "Play", 0.6f, Color.white);
            GuiKit.ButtonMark(retry, "Retry", 0.62f, IconColor);
            GuiKit.ButtonMark(quit.HomeButton, "Home", 0.62f, IconColor, "House");

            var holder = (RectTransform)volume.transform;
            Place(holder, board.transform, Vector2.zero, Vector2.one);
            GuiKit.At(root, holder, 384f, 794f, 548f, 176f);
            NeonVolume(holder);

            var component = screen.gameObject.AddComponent<PauseScreen>();
            var fields = new SerializedObject(component);
            fields.FindProperty("inputActions").objectReferenceValue = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsPath);
            fields.FindProperty("battle").objectReferenceValue = battle;
            fields.FindProperty("help").objectReferenceValue = help;
            fields.FindProperty("quit").objectReferenceValue = quit;
            fields.FindProperty("run").objectReferenceValue = run;
            fields.FindProperty("retryButton").objectReferenceValue = retry;
            fields.FindProperty("panel").objectReferenceValue = panel.gameObject;
            fields.FindProperty("resumeButton").objectReferenceValue = resume;
            var frameList = fields.FindProperty("frames");
            frameList.arraySize = frames.Length;
            for (var i = 0; i < frames.Length; i++) frameList.GetArrayElementAtIndex(i).objectReferenceValue = frames[i];
            fields.ApplyModifiedPropertiesWithoutUndo();

            panel.gameObject.SetActive(false);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[SlotTower Setup] 一時停止中の画面を作った（spec 026）。");
        }

        private static Vector2 Rect01(RectTransform root, Vector3 local)
        {
            var r = root.rect;
            return new Vector2((local.x - r.xMin) / r.width, (local.y - r.yMin) / r.height);
        }

        internal static void Place(RectTransform rect, Transform parent, Vector2 min, Vector2 max)
        {
            rect.SetParent(parent, false);
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            rect.localScale = Vector3.one;
            rect.localRotation = Quaternion.identity;

            // 帯のボタンは文字あり版の切り替え（TextModeLayout）が帯の位置を持っているので、板の中の位置に書き換える。
            var layout = rect.GetComponent<TextModeLayout>();
            if (layout == null) return;

            var now = TextModeLayout.Read(rect.gameObject);
            var text = layout.Text;
            text.anchorMin = now.anchorMin;
            text.anchorMax = now.anchorMax;
            text.offsetMin = now.offsetMin;
            text.offsetMax = now.offsetMax;
            text.pivot = now.pivot;
            var noText = layout.NoText;
            noText.anchorMin = now.anchorMin;
            noText.anchorMax = now.anchorMax;
            noText.offsetMin = now.offsetMin;
            noText.offsetMax = now.offsetMax;
            noText.pivot = now.pivot;
            layout.Configure(layout.Affected, noText, text);
            EditorUtility.SetDirty(layout);
        }

        /// <summary>ボタンを spec 032 の面にし、キーボードで選んだときの明るい縁（返り値、最初は隠す）を重ねる。</summary>
        internal static GameObject NeonButton(Button button, bool main)
        {
            GuiKit.Remove(button.transform, OldLooks);
            return GuiKit.ButtonFace(button, main);
        }

        /// <summary>音量を、斜めの目盛り10本にする（Sound の Setup が作ったスライダーはそのまま使い、溝とつまみは描かない）。</summary>
        internal static void NeonVolume(RectTransform holder)
        {
            var board = holder.Find("Panel");
            var skin = board != null ? board.Find(UiSkin.SkinName) : null;
            if (skin != null) Object.DestroyImmediate(skin.gameObject);
            if (board != null && board.TryGetComponent<Image>(out var boardImage)) boardImage.color = Color.clear;

            foreach (var slider in holder.GetComponentsInChildren<Slider>(true))
            {
                var area = (RectTransform)slider.transform;
                area.anchorMin = new Vector2(0.17f, 0.5f);
                area.anchorMax = new Vector2(1f, 0.5f);
                area.offsetMin = new Vector2(0f, -17f * GuiKit.U);
                area.offsetMax = new Vector2(0f, 17f * GuiKit.U);
                foreach (var graphic in new[] { slider.transform, slider.fillRect, slider.handleRect })
                {
                    if (graphic != null && graphic.TryGetComponent<Image>(out var image)) image.color = Color.clear;
                }

                GuiKit.Remove(area, "Segments");
                var bar = GuiKit.Child(area, "Segments");
                bar.SetAsFirstSibling();
                var segments = new Graphic[10];
                for (var i = 0; i < segments.Length; i++)
                {
                    var segment = GuiKit.Child(bar, $"Segment {i + 1}");
                    segment.anchorMin = new Vector2(i * 0.1f, 0f);
                    segment.anchorMax = new Vector2(i * 0.1f + 0.098f, 1f);
                    segments[i] = GuiKit.Lean(segment, GuiKit.OffFill, GuiKit.Hex("2a3b52"), 2f, new Vector4(8f, 0f, 8f, 0f));
                }

                GuiKit.Bar(bar.gameObject, segments, GuiKit.Blue, GuiKit.OffFill, slider);
            }

            foreach (var (path, art) in new[] { ("Panel/Bgm Row/Note Icon", "Note"), ("Panel/Se Row/Speaker Icon", "Speaker") })
            {
                var icon = (RectTransform)holder.Find(path);
                for (var i = icon.childCount - 1; i >= 0; i--) Object.DestroyImmediate(icon.GetChild(i).gameObject);
                GuiKit.Icon(GuiKit.Child(icon, "Mark"), art, IconColor);
            }
        }

        private static RectTransform Rect(Transform parent, string name, Vector2 min, Vector2 max)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.gameObject.layer = parent.gameObject.layer;
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        private static Image ImageAt(Transform parent, string name, Vector2 min, Vector2 max, Color color)
        {
            var image = Rect(parent, name, min, max).gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static Button ButtonAt(Transform parent, string name, Vector2 min, Vector2 max)
        {
            var image = ImageAt(parent, name, min, max, UiStyle.PanelFill);
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            return button;
        }
    }
}
