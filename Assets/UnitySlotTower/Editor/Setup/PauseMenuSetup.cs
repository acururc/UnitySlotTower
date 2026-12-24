using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnitySlotTower.Battle;
using UnitySlotTower.Flow;
using UnitySlotTower.Ui;

namespace UnitySlotTower.Editor.Setup
{
    internal static class PauseMenuSetup
    {
        [MenuItem("Tools/UnitySlotTower/Setup/Pause Menu (T423)")]
        private static void Build()
        {
            var scene = SceneManager.GetActiveScene();
            var root = GameObject.Find("Portrait Root")?.transform as RectTransform;
            var status = root?.Find("Top Band/Status") as RectTransform;
            var help = root?.GetComponentInChildren<HelpScreen>(true);
            var speed = status?.Find("Speed Button");
            var battle = Object.FindAnyObjectByType<BattleController>();
            var input = Object.FindAnyObjectByType<UnitPlacementInput>();
            if (scene.name != GameSession.GameScene || root == null || root.gameObject.scene != scene ||
                help == null || help.OpenButton == null || speed == null || battle == null || input == null)
            {
                Debug.LogError("[SlotTower Setup] 帯と早見表のある Game シーンを開いてください。");
                return;
            }

            StyleHelpButton(status, help.OpenButton);
            RemoveChild(status, "Home Button");
            var home = ButtonAt(status, "Home Button", 0f, 0f, 1f, 1f);
            // Rates ends at 980 px in the icon-only HUD.
            BattleHudRestyleSetup.CornerButton(status, home.name, 990f, 1110f);
            var house = Rect(home.transform, "House", 0.24f, 0.12f, 0.76f, 0.88f);
            var roof = Rect(house, "Roof", 0f, 0.48f, 1f, 1f).gameObject.AddComponent<TriangleGraphic>();
            roof.Pointing = TriangleGraphic.Direction.Up;
            roof.raycastTarget = false;
            ImageAt(house, "Walls", 0.17f, 0f, 0.83f, 0.52f, Color.white);
            ImageAt(house, "Door", 0.42f, 0f, 0.58f, 0.29f, UiStyle.PanelFill);

            RemoveChild(root, "Quit Confirmation");
            var shade = ImageAt(root, "Quit Confirmation", 0f, 0f, 1f, 1f, new Color(0f, 0f, 0f, 0.72f));
            shade.raycastTarget = true;
            // 下の札が透けて文字と混ざらないよう、板とボタンは不透明（T423）。
            var board = ImageAt(shade.transform, "Board", 0.15f, 0.38f, 0.85f, 0.62f, Color.clear);
            var yes = ButtonAt(board.transform, "Confirm", 0.12f, 0.10f, 0.46f, 0.62f);
            var no = ButtonAt(board.transform, "Cancel", 0.54f, 0.10f, 0.88f, 0.62f);
            StyleConfirm(board.rectTransform, yes, no);

            var menu = help.GetComponent<QuitToTitle>();
            if (menu == null) menu = help.gameObject.AddComponent<QuitToTitle>();
            var fields = new SerializedObject(menu);
            fields.FindProperty("battle").objectReferenceValue = battle;
            fields.FindProperty("help").objectReferenceValue = help;

            fields.FindProperty("panel").objectReferenceValue = shade.gameObject;
            fields.FindProperty("homeButton").objectReferenceValue = home;
            fields.FindProperty("confirmButton").objectReferenceValue = yes;
            fields.FindProperty("cancelButton").objectReferenceValue = no;
            fields.ApplyModifiedPropertiesWithoutUndo();
            var placement = new SerializedObject(input);
            placement.FindProperty("quitToTitle").objectReferenceValue = menu;
            placement.ApplyModifiedPropertiesWithoutUndo();
            TextModeSetup.AddPauseLabels(root, help);
            home.gameObject.SetActive(false);
            help.OpenButton.gameObject.SetActive(false);
            shade.gameObject.SetActive(false);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        /// <summary>終了の確認の板とボタンを spec 032 の見た目にする（位置と文字あり版の名前はそのまま）。</summary>
        [MenuItem("Tools/UnitySlotTower/Setup/Quit Confirmation Look (spec 032)")]
        private static void StyleConfirm()
        {
            var scene = SceneManager.GetActiveScene();
            var menu = Object.FindAnyObjectByType<QuitToTitle>(FindObjectsInactive.Include);
            if (scene.name != GameSession.GameScene || menu == null)
            {
                Debug.LogError("[SlotTower Setup] 終了の確認のある Game シーンを開いてください。");
                return;
            }

            var yes = GuiKit.Ref<Button>(menu, "confirmButton");
            StyleConfirm((RectTransform)yes.transform.parent, yes, GuiKit.Ref<Button>(menu, "cancelButton"));
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        private static void StyleConfirm(RectTransform board, Button yes, Button no)
        {
            GuiKit.Remove(board, UiSkin.SkinName, "Frame");
            if (board.TryGetComponent<Outline>(out var outline)) Object.DestroyImmediate(outline);
            var ground = board.GetComponent<Image>();
            ground.sprite = null;
            ground.color = Color.clear;
            // 暗幕は筐体の枠の外まで覆う（Portrait Root は枠の内側だけ）。
            var shade = (RectTransform)board.parent;
            shade.offsetMin = new Vector2(-3000f, -3000f);
            shade.offsetMax = new Vector2(3000f, 3000f);
            var root = (RectTransform)shade.parent;
            GuiKit.At(root, board, 298f, 590f, 720f, 300f);
            var frame = GuiKit.Child(board, "Frame");
            frame.SetAsFirstSibling();
            GuiKit.Frame(frame, GuiKit.Hex("070c16"), GuiKit.Blue, 3.5f, 44f, 14f);
            foreach (var (button, art, tint) in new[] { (yes, "Yes", GuiKit.Hex("5df08a")), (no, "No", GuiKit.Hex("ff7a6e")) })
            {
                for (var i = button.transform.childCount - 1; i >= 0; i--)
                {
                    if (button.transform.GetChild(i).name is "Stroke" or UiSkin.SkinName) Object.DestroyImmediate(button.transform.GetChild(i).gameObject);
                }

                // 文字あり版では、上に出る文のために下へ寄せる。
                var left = button == yes;
                var rect = (RectTransform)button.transform;
                if (rect.TryGetComponent<TextModeLayout>(out var old)) Object.DestroyImmediate(old);
                rect.anchorMin = new Vector2(left ? 0.1f : 0.54f, 0.22f);
                rect.anchorMax = new Vector2(left ? 0.46f : 0.9f, 0.78f);
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                TextModeLayoutSetup.Set(button.gameObject, TextModeLayout.Parts.Rect, s =>
                {
                    s.anchorMin.y = 0.1f;
                    s.anchorMax.y = 0.62f;
                    return s;
                });
                GuiKit.ButtonFace(button, false);
                GuiKit.ButtonMark(button, art, 0.6f, tint);
            }
        }

        internal static void StyleHelpButton(RectTransform status, Button open)
        {
            open.transform.SetParent(status, false);
            RemoveChild(open.transform, UiSkin.SkinName);
            open.targetGraphic = open.GetComponent<Image>();
            BattleHudRestyleSetup.CornerButton(status, open.name, 1188f, 1306f);
        }

        private static void RemoveChild(Transform parent, string name)
        {
            var child = parent.Find(name);
            if (child != null) Object.DestroyImmediate(child.gameObject);
        }

        private static RectTransform Rect(Transform parent, string name, float left, float bottom, float right, float top)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.gameObject.layer = parent.gameObject.layer;
            rect.anchorMin = new Vector2(left, bottom);
            rect.anchorMax = new Vector2(right, top);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        private static Image ImageAt(Transform parent, string name, float left, float bottom, float right, float top, Color color)
        {
            var image = Rect(parent, name, left, bottom, right, top).gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static Button ButtonAt(Transform parent, string name, float left, float bottom, float right, float top)
        {
            var image = ImageAt(parent, name, left, bottom, right, top, UiStyle.PanelFill);
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            return button;
        }

    }
}
