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
        private static readonly Color Line = new Color(0.373f, 0.816f, 1f, 1f);
        private static readonly Color LineSelected = new Color(0.788f, 0.949f, 1f, 1f);
        internal static readonly Color IconColor = new Color(0.741f, 0.941f, 1f, 1f);
        private static readonly Color BoardFill = new Color(8f / 255f, 14f / 255f, 24f / 255f, NeonFrame.DarkAlpha(0.82f));
        private static readonly Color ButtonFill = new Color(0.373f, 0.816f, 1f, NeonFrame.LightAlpha(0.06f));
        private static readonly Color SelectedFill = new Color(0.373f, 0.816f, 1f, NeonFrame.LightAlpha(0.22f));
        private static readonly Color TrackColor = new Color(0.373f, 0.816f, 1f, NeonFrame.LightAlpha(0.2f));
        private static readonly Color KnobColor = new Color(0.875f, 0.969f, 1f, 1f);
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
            var old = root?.Find(RootName);
            // Sound の Setup を再実行すると音量は Portrait Root の直下に作り直されるので、そちらを優先する（板の中の古いものは板と一緒に消える）。
            var volume = root != null ? root.Find("Sound Volume")?.GetComponent<SoundVolumePanel>() : null;
            if (volume == null && old != null) volume = old.GetComponentInChildren<SoundVolumePanel>(true);
            if (scene.name != GameSession.GameScene || root == null || band == null || help == null || help.OpenButton == null ||
                quit == null || quit.HomeButton == null || battle == null || volume == null)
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

            // 見た目は案 C ネオン（D4、Artifacts/design/pause-menu.html）。見本の px を Portrait Root の幅に合わせて拡大する。
            var k = root.rect.width / MockRootWidth;
            var board = ImageAt(panel, "Board", new Vector2(0.09f, 0.28f), new Vector2(0.91f, 0.86f), Color.clear);
            board.raycastTarget = true;
            Neon(board.transform, BoardFill, Line, 14f * k, 2f * k, 14f * k, 0.75f, 14f * k, 0.25f);

            var resume = ButtonAt(board.transform, "Resume Button", new Vector2(0.096f, 0.651f), new Vector2(0.904f, 0.914f));
            var mark = Rect(resume.transform, "Mark", new Vector2(0.44f, 0.22f), new Vector2(0.56f, 0.78f))
                .gameObject.AddComponent<TriangleGraphic>();
            mark.Pointing = TriangleGraphic.Direction.Right;
            mark.color = IconColor;
            mark.raycastTarget = false;

            var open = (RectTransform)help.OpenButton.transform;
            var home = (RectTransform)quit.HomeButton.transform;
            Place(open, board.transform, new Vector2(0.096f, 0.394f), new Vector2(0.477f, 0.594f));
            Place(home, board.transform, new Vector2(0.523f, 0.394f), new Vector2(0.904f, 0.594f));

            var frames = new GameObject[3];
            var buttons = new[] { resume, help.OpenButton, quit.HomeButton };
            for (var i = 0; i < buttons.Length; i++)
            {
                frames[i] = NeonButton(buttons[i], k);
            }

            var holder = (RectTransform)volume.transform;
            Place(holder, board.transform, new Vector2(0.096f, 0.05f), new Vector2(0.904f, 0.30f));
            NeonVolume(holder, k);

            var component = screen.gameObject.AddComponent<PauseScreen>();
            var fields = new SerializedObject(component);
            fields.FindProperty("inputActions").objectReferenceValue = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsPath);
            fields.FindProperty("battle").objectReferenceValue = battle;
            fields.FindProperty("help").objectReferenceValue = help;
            fields.FindProperty("quit").objectReferenceValue = quit;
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

        internal static NeonFrame Neon(Transform parent, Color fill, Color line, float radius, float width,
            float glowOut, float glowOutAlpha, float glowIn, float glowInAlpha, string name = "Neon")
        {
            var frame = Rect(parent, name, Vector2.zero, Vector2.one).gameObject.AddComponent<NeonFrame>();
            frame.color = fill;
            frame.raycastTarget = false;
            frame.Configure(radius, width, line, glowOut, glowOutAlpha, glowIn, glowInAlpha);
            frame.transform.SetAsFirstSibling();
            return frame;
        }

        /// <summary>ボタンを光る線の枠にし、キーボードで選んだときの明るい枠（返り値、最初は隠す）を重ねる。印は薄い水色。</summary>
        internal static GameObject NeonButton(Button button, float k)
        {
            foreach (var name in OldLooks)
            {
                var old = button.transform.Find(name);
                if (old != null) Object.DestroyImmediate(old.gameObject);
            }

            var image = button.GetComponent<Image>();
            image.sprite = null;
            image.color = Color.clear;
            image.raycastTarget = true;
            foreach (var graphic in button.GetComponentsInChildren<Graphic>(true))
            {
                if (graphic.name is "Mark" or "Walls" or "Roof") graphic.color = IconColor;
            }

            var selected = Neon(button.transform, SelectedFill, LineSelected, 10f * k, 2f * k, 18f * k, 0.95f, 0f, 0f, "Selected");
            var normal = Neon(button.transform, ButtonFill, Line, 10f * k, 2f * k, 10f * k, 0.6f, 0f, 0f);
            normal.transform.SetAsFirstSibling();
            selected.transform.SetSiblingIndex(1);
            selected.gameObject.SetActive(false);
            button.targetGraphic = normal;
            return selected.gameObject;
        }

        /// <summary>音量の箱をなくし、細い水色の線とつまみにする（Sound の Setup が作った作りのまま色と太さだけ変える）。</summary>
        internal static void NeonVolume(RectTransform holder, float k)
        {
            var board = holder.Find("Panel");
            var skin = board != null ? board.Find(UiSkin.SkinName) : null;
            if (skin != null) Object.DestroyImmediate(skin.gameObject);
            if (board != null && board.TryGetComponent<Image>(out var boardImage)) boardImage.color = Color.clear;

            foreach (var slider in holder.GetComponentsInChildren<Slider>(true))
            {
                var area = (RectTransform)slider.transform;
                area.anchorMin = new Vector2(0.2f, 0.5f);
                area.anchorMax = new Vector2(1f, 0.5f);
                area.offsetMin = new Vector2(0f, -3f * k);
                area.offsetMax = new Vector2(0f, 3f * k);
                if (slider.TryGetComponent<Image>(out var track)) track.color = TrackColor;
                if (slider.fillRect != null && slider.fillRect.TryGetComponent<Image>(out var fill)) fill.color = Line;
                if (slider.handleRect != null)
                {
                    slider.handleRect.anchorMin = new Vector2(slider.handleRect.anchorMin.x, 0.5f);
                    slider.handleRect.anchorMax = new Vector2(slider.handleRect.anchorMax.x, 0.5f);
                    slider.handleRect.sizeDelta = new Vector2(20f * k, 20f * k);
                    if (slider.handleRect.TryGetComponent<Image>(out var knob)) knob.color = KnobColor;
                }
            }

            foreach (var name in new[] { "Note Icon", "Speaker Icon" })
            {
                foreach (var row in new[] { "Panel/Bgm Row/", "Panel/Se Row/" })
                {
                    var icon = holder.Find(row + name);
                    if (icon == null) continue;
                    foreach (var graphic in icon.GetComponentsInChildren<Graphic>(true)) graphic.color = IconColor;
                }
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
