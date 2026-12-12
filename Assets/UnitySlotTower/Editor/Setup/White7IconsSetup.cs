using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnitySlotTower.Battle;
using UnitySlotTower.Core.Slot;
using UnitySlotTower.Ui;

namespace UnitySlotTower.Editor.Setup
{
    /// <summary>
    /// spec 023: 開いている Game シーンに白7と残りのアイコンを当てはめる。何度実行しても同じ結果になる。
    /// 1. リールのマス（6図柄の子を持つもの）に白7の子を末尾に足す（FR-001、SlotReelView は子の番号で図柄を切り替える）。
    /// 2. 欄の停止の部品の絵を白7にし、それを複製して青7の攻撃速度の部品（稲妻の人、FR-006）を作る。
    /// 3. ライフの印をハート、バーの攻撃力の印を拳にする（FR-007）。
    /// 早見表は続けて Rebuild Help (spec 016) で作り直す。
    /// </summary>
    internal static class White7IconsSetup
    {
        private const string SpeedName = "Speed Effect";
        private const string FistName = "Fist";

        [MenuItem("Tools/UnitySlotTower/Setup/Apply White7 And Icons (spec 023)")]
        private static void Apply()
        {
            SlotSymbolSpriteSetup.ImportSprites();
            var status = Object.FindAnyObjectByType<OperationBarStatus>(FindObjectsInactive.Include);
            if (status == null)
            {
                Debug.LogError("[SlotTower Setup] Game シーンを開いてから実行する。");
                return;
            }

            var scene = status.gameObject.scene;
            var cells = AddWhiteToReelCells(scene);
            var serialized = new SerializedObject(status);
            if (!BuildSpeedItem(serialized))
            {
                return;
            }

            SetLifeHeart(status);
            SetAttackFist(serialized);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[SlotTower Setup] 白7とアイコンを当てはめた（白7を足したマス {cells} 個）。続けて Rebuild Help (spec 016)。");
        }

        // 子の名前が6図柄（白7より前）の順に並ぶマスに、白7の子を末尾に足す。
        private static int AddWhiteToReelCells(Scene scene)
        {
            var added = 0;
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var cell in root.GetComponentsInChildren<RectTransform>(true))
                {
                    if (!IsSixSymbolCell(cell))
                    {
                        continue;
                    }

                    var white = SlotSymbolArt.Create(SlotSymbol.White7, cell);
                    white.SetAsLastSibling();
                    white.gameObject.SetActive(false);
                    added++;
                }
            }

            return added;
        }

        private static bool IsSixSymbolCell(RectTransform cell)
        {
            if (cell.childCount != (int)SlotSymbol.White7)
            {
                return false;
            }

            for (var s = 0; s < (int)SlotSymbol.White7; s++)
            {
                var symbol = (SlotSymbol)s;
                var name = symbol switch { SlotSymbol.Bar => "Bar", SlotSymbol.Coin => "Coin", _ => SlotSymbols.Ids[s] };
                if (cell.GetChild(s).name != name)
                {
                    return false;
                }
            }

            return true;
        }

        // 停止の部品の図柄を白7にし、複製して攻撃速度の部品を作って OperationBarStatus と欄につなぐ。
        private static bool BuildSpeedItem(SerializedObject serialized)
        {
            var stop = (CanvasGroup)serialized.FindProperty("stopEffectGroup").objectReferenceValue;
            var stopRing = (Image)serialized.FindProperty("stopEffectRing").objectReferenceValue;
            var tray = (SlotSkillTray)serialized.FindProperty("skillTray").objectReferenceValue;
            if (stop == null || stopRing == null || tray == null)
            {
                Debug.LogError("[SlotTower Setup] 停止の部品か欄がない（先に Battle HUD Layout (spec 021)）。");
                return false;
            }

            SetSymbolArt(stop.transform, SlotSymbols.Ids[(int)SlotSymbol.White7], "white7");

            var old = stop.transform.parent.Find(SpeedName);
            if (old != null)
            {
                Object.DestroyImmediate(old.gameObject);
            }

            var speed = Object.Instantiate(stop.gameObject, stop.transform.parent);
            speed.name = SpeedName;
            speed.transform.SetSiblingIndex(stop.transform.GetSiblingIndex() + 1);
            SetSymbolArt(speed.transform, SlotSymbols.Ids[(int)SlotSymbol.White7], "runner");
            foreach (var label in speed.GetComponentsInChildren<TextModeLabel>(true))
            {
                var labelSerialized = new SerializedObject(label);
                labelSerialized.FindProperty("id").stringValue = "bar_attack_speed";
                labelSerialized.ApplyModifiedPropertiesWithoutUndo();
            }

            var ringPath = AnimationUtility.CalculateTransformPath(stopRing.transform, stop.transform);
            var speedRing = speed.transform.Find(ringPath).GetComponent<Image>();
            serialized.FindProperty("speedEffectGroup").objectReferenceValue = speed.GetComponent<CanvasGroup>();
            serialized.FindProperty("speedEffectRing").objectReferenceValue = speedRing;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            var traySerialized = new SerializedObject(tray);
            var items = traySerialized.FindProperty("items");
            items.arraySize = SlotSkillTray.Count;
            items.GetArrayElementAtIndex(SlotSkillTray.Speed).objectReferenceValue = speed.GetComponent<CanvasGroup>();
            traySerialized.ApplyModifiedPropertiesWithoutUndo();
            return true;
        }

        // 部品の中の図柄の絵（名前が図柄 ID の Image）を別の絵に替える。名前は ID のまま（何度実行しても見つかるように）。
        private static void SetSymbolArt(Transform item, string imageName, string file)
        {
            foreach (var image in item.GetComponentsInChildren<Image>(true))
            {
                var name = image.gameObject.name;
                if (name == imageName || name == SlotSymbols.Ids[(int)SlotSymbol.Blue7])
                {
                    image.gameObject.name = imageName;
                    SlotSymbolArt.SetSprite(image, file);
                    return;
                }
            }

            Debug.LogError($"[SlotTower Setup] {item.name} に図柄の絵がない。");
        }

        // ライフの印（赤い丸）をハートの絵にする。点滅の色は OperationBarStatus が起動時に読み直す。
        private static void SetLifeHeart(OperationBarStatus status)
        {
            var lifeText = (TMP_Text)new SerializedObject(status).FindProperty("lifeText").objectReferenceValue;
            var icon = lifeText != null ? lifeText.transform.parent.Find("Life Icon") : null;
            if (icon == null || !icon.TryGetComponent<Image>(out var image))
            {
                Debug.LogError("[SlotTower Setup] Life Icon の Image がない。");
                return;
            }

            SlotSymbolArt.SetSprite(image, "heart");
        }

        // 攻撃力の印（赤丸に上矢印）を隠し、拳の絵を同じ場所に置く。残り時間の円（Ring）はそのまま。
        private static void SetAttackFist(SerializedObject serialized)
        {
            var group = (CanvasGroup)serialized.FindProperty("attackRateGroup").objectReferenceValue;
            var icon = group != null ? group.transform.Find("Icon") as RectTransform : null;
            if (icon == null)
            {
                Debug.LogError("[SlotTower Setup] 攻撃力の印（Attack Rate の Icon）がない。");
                return;
            }

            var attack = icon.Find("Attack");
            if (attack != null)
            {
                attack.gameObject.SetActive(false);
            }

            var fist = icon.Find(FistName) as RectTransform;
            if (fist == null)
            {
                fist = new GameObject(FistName, typeof(RectTransform)).GetComponent<RectTransform>();
                fist.gameObject.layer = icon.gameObject.layer;
                fist.SetParent(icon, false);
            }

            fist.anchorMin = Vector2.zero;
            fist.anchorMax = Vector2.one;
            fist.offsetMin = fist.offsetMax = Vector2.zero;
            fist.localScale = new Vector3(0.9f, 0.9f, 1f);
            var image = fist.GetComponent<Image>() ?? fist.gameObject.AddComponent<Image>();
            SlotSymbolArt.SetSprite(image, "fist");
        }
    }
}
