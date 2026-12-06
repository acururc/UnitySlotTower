using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnitySlotTower.Battle;
using UnitySlotTower.Flow;
using UnitySlotTower.Slot;

namespace UnitySlotTower.Editor.Setup
{
    /// <summary>
    /// spec 009（T1303、plan 3章）: 自作の金貨・きらめき・光の絵を作り、開いている Game シーンの UI Canvas にコインの噴水の演出の層
    /// （<see cref="CoinFountainEffect"/>）を足す。揃った時の演出の層と同じく、ヘルプ・リザルトより下に置く。何度実行しても同じ結果になる
    /// （Inspector の調整値は初期値に戻る）。
    /// </summary>
    internal static class CoinFountainEffectSetup
    {
        private const string LayerName = "Coin Fountain Effect";
        private const string FrameLayerName = "Gold Frame Layer";

        [MenuItem("Tools/UnitySlotTower/Setup/Build Coin Fountain Effect (spec 009)")]
        private static void Build()
        {
            var cabinet = Object.FindAnyObjectByType<SlotCabinet>(FindObjectsInactive.Include);
            var battle = Object.FindAnyObjectByType<BattleController>(FindObjectsInactive.Include);
            var fieldView = Object.FindAnyObjectByType<BattleFieldView>(FindObjectsInactive.Include);
            var status = Object.FindAnyObjectByType<OperationBarStatus>(FindObjectsInactive.Include);
            var camera = fieldView != null
                ? new SerializedObject(fieldView).FindProperty("battleCamera").objectReferenceValue as Camera
                : null;
            var canvas = status != null ? status.GetComponentInParent<Canvas>(true)?.rootCanvas : null;
            if (cabinet == null || battle == null || fieldView == null || status == null || camera == null || canvas == null)
            {
                Debug.LogError("[SlotTower Setup] Game シーンの筐体・戦闘・フィールド・操作バー・戦闘カメラ・UI Canvas が見つからない。");
                return;
            }

            var coin = CoinFountainTextures.Coin();
            var bill = CoinFountainTextures.Bill();
            var sparkle = CoinFountainTextures.Sparkle();
            var glow = CoinFountainTextures.Glow();

            // 縦長の画面の親（Portrait Root）の中、早見表（Help）のすぐ前。ヘルプ・リザルトはこの演出より上に出る。
            var help = Object.FindAnyObjectByType<HelpScreen>(FindObjectsInactive.Include);
            var root = help != null ? (RectTransform)help.transform.parent : (RectTransform)canvas.transform;
            foreach (var parent in new[] { (Transform)canvas.transform, root })
            {
                var oldFrame = parent.Find(FrameLayerName);
                if (oldFrame != null)
                {
                    Object.DestroyImmediate(oldFrame.gameObject);
                }

                var old = parent.Find(LayerName);
                if (old != null)
                {
                    Object.DestroyImmediate(old.gameObject);
                }
            }

            var rect = new GameObject(LayerName, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.gameObject.layer = root.gameObject.layer;
            rect.SetParent(root, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            rect.SetSiblingIndex(help != null ? help.transform.GetSiblingIndex() : root.childCount - 1);

            var effect = rect.gameObject.AddComponent<CoinFountainEffect>();
            var serialized = new SerializedObject(effect);
            serialized.FindProperty("cabinet").objectReferenceValue = cabinet;
            serialized.FindProperty("battle").objectReferenceValue = battle;
            serialized.FindProperty("fieldView").objectReferenceValue = fieldView;
            serialized.FindProperty("status").objectReferenceValue = status;
            serialized.FindProperty("battleCamera").objectReferenceValue = camera;
            serialized.FindProperty("coinSprite").objectReferenceValue = coin;
            serialized.FindProperty("billSprite").objectReferenceValue = bill;
            serialized.FindProperty("sparkleSprite").objectReferenceValue = sparkle;
            serialized.FindProperty("glowSprite").objectReferenceValue = glow;
            // spec 021 変更7: 黄金の縁の結晶の帯・きらめき。変更8: 縁は HUD より後ろの層に描き、札の列とつまみを避ける。
            serialized.FindProperty("frameSprite").objectReferenceValue = GoldFrameTextures.CrystalStrip();
            // 変更9: 角の絵（内角・外角）と、左の縁の内側へ寄せる発動中のスキルの欄。
            serialized.FindProperty("frameInnerCornerSprite").objectReferenceValue = GoldFrameTextures.InnerCorner();
            serialized.FindProperty("frameOuterCornerSprite").objectReferenceValue = GoldFrameTextures.OuterCorner();
            var tray = Object.FindAnyObjectByType<SlotSkillTray>(FindObjectsInactive.Include);
            serialized.FindProperty("skillTray").objectReferenceValue = tray != null ? (RectTransform)tray.transform : null;

            serialized.FindProperty("frameGlintSprite").objectReferenceValue = GoldFrameTextures.Glint();
            serialized.FindProperty("drawer").objectReferenceValue = Object.FindAnyObjectByType<CardDrawer>(FindObjectsInactive.Include);
            serialized.FindProperty("frameLayer").objectReferenceValue = BuildFrameLayer(root, status);
            serialized.ApplyModifiedPropertiesWithoutUndo();

            var scene = root.gameObject.scene;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[SlotTower Setup] コインの噴水の演出の層を足した（spec 009、{root.name} の {rect.GetSiblingIndex()} 番目、絵 {(coin != null && bill != null && sparkle != null && glow != null ? "4枚" : "不足")}）。");
        }

        // 黄金の縁の層（spec 021 変更8）: 演出の層と同じ親で画面いっぱい。HUD（発動中スキル・ボタンの帯と札）の手前の子より前に置き、HUD を縁の上に重ねる。
        private static RectTransform BuildFrameLayer(RectTransform root, OperationBarStatus status)
        {
            var frame = new GameObject(FrameLayerName, typeof(RectTransform)).GetComponent<RectTransform>();
            frame.gameObject.layer = root.gameObject.layer;
            frame.SetParent(root, false);
            frame.anchorMin = Vector2.zero;
            frame.anchorMax = Vector2.one;
            frame.offsetMin = Vector2.zero;
            frame.offsetMax = Vector2.zero;
            var index = root.childCount - 1;
            var drawer = Object.FindAnyObjectByType<CardDrawer>(FindObjectsInactive.Include);
            foreach (var hud in new[] { status != null ? status.transform : null, drawer != null ? drawer.transform : null })
            {
                var child = hud;
                while (child != null && child.parent != root)
                {
                    child = child.parent;
                }

                if (child != null)
                {
                    index = Mathf.Min(index, child.GetSiblingIndex());
                }
            }

            frame.SetSiblingIndex(index);
            return frame;
        }
    }
}
