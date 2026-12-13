using System;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnitySlotTower.Battle;
using UnitySlotTower.Core.Layout;
using UnitySlotTower.Ui;
using Object = UnityEngine.Object;

namespace UnitySlotTower.Editor.Setup
{
    /// <summary>
    /// 戦闘画面の配置の見直し（spec 021 FR-001〜FR-005・FR-010、plan「画面の配置」）。今の部品を新しい入れ物へ移す（参照はそのまま残る）。
    /// - 上の帯（Top Band）は透明にし、上中央に HP・残りの敵（下地つき）、右上はボタンのまま、左上に発動中のスキルの欄（Skill Tray）。
    /// - 札の列（Operation Bar）は開閉式の札（Card Drawer、RectMask2D）の中へ。上の端に所持金つきのつまみ（Tab）。
    /// - 文字なし・文字ありの両方の <see cref="TextModeLayout"/> を置き直す。コインの噴水の金貨を5枚にする（FR-008）。
    /// 何度実行しても同じ配置になる。実行後は古い帯・操作バーの Setup は配置を壊さないよう止まる（<see cref="BlockOld"/>）。
    /// </summary>
    internal static class BattleHudLayoutSetup
    {
        internal const string DrawerName = "Card Drawer";
        private const string TrayName = "Skill Tray";
        private const string TabName = "Tab";
        private const string PlateName = "Center Plate";

        // Portrait Root に対する割合。戦闘の領域は筐体の上端（0.375）から上（高さ 0.625）。
        private const float BattleBottom = PortraitLayout.SlotAreaTop;
        private static float BattleHeight => 1f - BattleBottom;
        private static float BandBottom => 1f - (float)PortraitLayout.HudTopInset * BattleHeight;
        private static float TabHeight => (float)PortraitLayout.HudBottomInset * BattleHeight;
        private const float BarHeight = 0.125f; // 今の操作バー（0.375〜0.5）

        // 文字ありの上の帯は少し高くする（ボタンの名前が下の段に入るため）。
        private const float TextBandScale = 1.3f;

        // 発動中のスキルの欄の拡大率。
        internal const float TrayScale = 1.5f;

        /// <summary>新しい配置が入っていれば、古い帯・操作バーの Setup を止めてエラーを出す（true を返す）。</summary>
        internal static bool BlockOld(string setup)
        {
            if (Object.FindAnyObjectByType<CardDrawer>(FindObjectsInactive.Include) == null)
            {
                return false;
            }

            Debug.LogError($"[SlotTower Setup] {setup} は spec 021 の配置（Battle HUD Layout）と合わないので実行しない。配置は BattleHudLayoutSetup で変える。");
            return true;
        }

        /// <summary>Portrait Root の下から名前で探す（札の列は Card Drawer の中に移るため）。</summary>
        internal static Transform FindDeep(Transform root, string name)
        {
            foreach (var child in root.GetComponentsInChildren<Transform>(true))
            {
                if (child.name == name)
                {
                    return child;
                }
            }

            return null;
        }

        [MenuItem("Tools/UnitySlotTower/Setup/Battle HUD Layout (spec 021)")]
        private static void Apply()
        {
            var status = Object.FindAnyObjectByType<OperationBarStatus>(FindObjectsInactive.Include);
            var battle = Object.FindAnyObjectByType<BattleController>(FindObjectsInactive.Include);
            if (status == null || battle == null)
            {
                Debug.LogError("[SlotTower Setup] Game シーンを開いてから実行する。");
                return;
            }

            var statusRect = (RectTransform)status.transform;
            var band = (RectTransform)statusRect.parent;
            var root = (RectTransform)band.parent;
            var bar = FindDeep(root, "Operation Bar") as RectTransform;
            var serialized = new SerializedObject(status);

            BuildBand(band);
            BuildCenter(statusRect, serialized);
            BuildTray(band, serialized);
            BuildDrawer(root, bar, battle, serialized);
            SetCoinFountain();

            EditorSceneManager.MarkSceneDirty(status.gameObject.scene);
            EditorSceneManager.SaveScene(status.gameObject.scene);
            Debug.Log("[SlotTower Setup] 戦闘画面の配置を spec 021 にした。");
        }

        // --- 上の帯: 透明な入れ物（ボタンの位置は今のまま）。 ---
        private static void BuildBand(RectTransform band)
        {
            Undo.RecordObject(band, "HUD");
            Anchor(band, new Vector2(0f, BandBottom), Vector2.one);
            var panel = band.GetComponent<UiPanel>();
            if (panel != null)
            {
                Undo.RecordObject(panel, "HUD");
                panel.enabled = false;
            }

            var textBottom = 1f - (1f - BandBottom) * TextBandScale;
            Relayout(band.gameObject, null, s =>
            {
                s.anchorMin = new Vector2(0f, textBottom);
                s.anchorMax = Vector2.one;
                return s;
            });
        }

        // --- FR-001 上中央: HP と残りの敵（半透明の下地の上）。 ---
        private static void BuildCenter(RectTransform status, SerializedObject serialized)
        {
            var plate = status.Find(PlateName) as RectTransform;
            if (plate == null)
            {
                plate = Create(PlateName, status);
                var image = Undo.AddComponent<Image>(plate.gameObject);
                image.color = new Color(0f, 0f, 0f, 0.55f);
                image.raycastTarget = false;
            }

            plate.SetSiblingIndex(0);
            Anchor(plate, new Vector2(0.38f, 0.06f), new Vector2(0.62f, 0.94f));

            var life = (RectTransform)((TMP_Text)serialized.FindProperty("lifeText").objectReferenceValue).transform;
            var remaining = (RectTransform)((TMP_Text)serialized.FindProperty("remainingText").objectReferenceValue).transform;
            IconValue(status.Find("Life Icon") as RectTransform, life, 0.39f, 0.435f, 0.5f);
            IconValue(status.Find("Enemy Icon") as RectTransform, remaining, 0.505f, 0.55f, 0.615f);
        }

        private static void IconValue(RectTransform icon, RectTransform value, float iconX, float valueLeft, float valueRight)
        {
            Undo.RecordObject(icon, "HUD");
            icon.anchorMin = icon.anchorMax = new Vector2(iconX, 0.5f);
            icon.pivot = new Vector2(0.5f, 0.5f);
            icon.anchoredPosition = new Vector2(27f, 0f);
            icon.sizeDelta = new Vector2(54f, 54f);
            Relayout(icon.gameObject, null, s => s);
            Anchor(value, new Vector2(valueLeft, 0.06f), new Vector2(valueRight, 0.94f));
            Relayout(value.gameObject, null, s => s);
            LabelBelow(icon);
        }

        // --- FR-002 左上: 発動中のスキルの欄。 ---
        private static void BuildTray(RectTransform band, SerializedObject serialized)
        {
            var tray = band.Find(TrayName) as RectTransform;
            if (tray == null)
            {
                tray = Create(TrayName, band);
                Undo.AddComponent<SlotSkillTray>(tray.gameObject);
            }

            Anchor(tray, new Vector2(0.008f, 0.06f), new Vector2(0.36f, 0.94f));
            // 2026-12-13 ユーザー: 効果のアイコンをもっと大きく。欄ごと左上を基準に拡大する（部品の大きさは揃いの演出が弾ませるので触らない）。
            tray.pivot = new Vector2(0f, 1f);
            tray.localScale = Vector3.one * TrayScale;
            var items = new[]
            {
                (CanvasGroup)serialized.FindProperty("attackRateGroup").objectReferenceValue,
                (CanvasGroup)serialized.FindProperty("moneyRateGroup").objectReferenceValue,
                (CanvasGroup)serialized.FindProperty("stopEffectGroup").objectReferenceValue,
                (CanvasGroup)serialized.FindProperty("poisonEffectGroup").objectReferenceValue,
                (CanvasGroup)serialized.FindProperty("speedEffectGroup").objectReferenceValue, // spec 023（Apply White7 And Icons が作る、なければ null）
            };
            var oldParents = new Transform[items.Length];
            // 変更3 D-09: 欄の上端から下へ縦に並べる。高さは帯の欄の高さ（1つ目は帯の中、2つ目からは帯の下の戦闘部分に重なる）。
            Canvas.ForceUpdateCanvases();
            var height = tray.rect.height;
            for (var i = 0; i < items.Length; i++)
            {
                // 変更10 D-23: お金の倍率は時間がないので欄に並べず、所持金の隣（BuildDrawer）へ。
                if (i == SlotSkillTray.Money || items[i] == null)
                {
                    continue;
                }

                var rect = (RectTransform)items[i].transform;
                oldParents[i] = rect.parent;
                // 倍率 128 px、停止・毒 66 px。左端に揃える。
                var width = i < 2 ? 128f : 66f;
                Undo.SetTransformParent(rect, tray, "HUD");
                Undo.RecordObject(rect, "HUD");
                rect.anchorMin = new Vector2(0f, 1f);
                rect.anchorMax = new Vector2(0f, 1f);
                rect.pivot = new Vector2(0f, 1f);
                rect.sizeDelta = new Vector2(width, height);
                rect.anchoredPosition = Vector2.zero;
                rect.localScale = Vector3.one;
                // 位置・濃さはトレイが動かすので、文字ありの切り替えは Rect と表示を持たない（何も残らなければ部品ごと外す）。
                Relayout(rect.gameObject, TextModeLayout.Parts.Font | TextModeLayout.Parts.Color, s => s, keepParts: false);
                var own = rect.GetComponent<TextModeLayout>();
                if (own != null && own.Affected == TextModeLayout.Parts.None)
                {
                    Undo.DestroyObjectImmediate(own);
                }

                // 幅が変わって自動の字の大きさが変わるので、中の文字の文字なし版の値を取り直す。
                Canvas.ForceUpdateCanvases();
                foreach (var tmp in rect.GetComponentsInChildren<TMP_Text>(true))
                {
                    tmp.ForceMeshUpdate();
                    if (tmp.GetComponentInParent<TextModeLabel>() == null)
                    {
                        Relayout(tmp.gameObject, null, s => s);
                    }
                }

                foreach (Transform child in rect)
                {
                    if (child.GetComponent<TextModeLabel>() != null)
                    {
                        // 縦に並ぶので、文字ありの名前は下ではなく右に出す（変更3 D-09）。
                        Label((RectTransform)child, new Vector2(1f, 0f), Vector2.one, new Vector2(6f, 0f), new Vector2(170f, 0f));
                    }
                }
            }

            var trayComponent = tray.GetComponent<SlotSkillTray>();
            var traySerialized = new SerializedObject(trayComponent);
            var array = traySerialized.FindProperty("items");
            array.arraySize = items.Length;
            for (var i = 0; i < items.Length; i++)
            {
                array.GetArrayElementAtIndex(i).objectReferenceValue = i == SlotSkillTray.Money ? null : items[i];
            }

            traySerialized.FindProperty("spacing").floatValue = -20f; // 2026-12-13 ユーザー: 縦の間隔が多い（枠はアイコンより縦に長い）
            traySerialized.ApplyModifiedProperties();
            serialized.FindProperty("skillTray").objectReferenceValue = trayComponent;
            serialized.ApplyModifiedProperties();

            // 空になった古い入れ物（Rates・Slot Effects）を消す。
            foreach (var parent in oldParents)
            {
                if (parent != null && parent != tray && parent.childCount == 0)
                {
                    Undo.DestroyObjectImmediate(parent.gameObject);
                }
            }
        }

        // --- FR-004・FR-005 開閉式の札と、所持金つきのつまみ。 ---
        private static void BuildDrawer(RectTransform root, RectTransform bar, BattleController battle, SerializedObject serialized)
        {
            var drawer = root.Find(DrawerName) as RectTransform;
            if (drawer == null)
            {
                drawer = Create(DrawerName, root);
                drawer.SetSiblingIndex(bar.GetSiblingIndex());
                Undo.AddComponent<RectMask2D>(drawer.gameObject);
                Undo.AddComponent<CardDrawer>(drawer.gameObject);
            }

            var drawerHeight = BarHeight + TabHeight;
            Anchor(drawer, new Vector2(0f, BattleBottom), new Vector2(1f, BattleBottom + drawerHeight));
            Undo.SetTransformParent(bar, drawer, "HUD");
            Anchor(bar, Vector2.zero, new Vector2(1f, BarHeight / drawerHeight));
            Undo.RecordObject(bar, "HUD");
            bar.anchoredPosition = Vector2.zero;

            var tab = drawer.Find(TabName) as RectTransform;
            if (tab == null)
            {
                tab = Create(TabName, drawer);
                var image = Undo.AddComponent<Image>(tab.gameObject);
                image.color = new Color(0.1f, 0.11f, 0.14f, 0.96f);
                var outline = Undo.AddComponent<Outline>(tab.gameObject);
                outline.effectColor = new Color(0.29f, 0.76f, 1f, 1f);
                outline.effectDistance = new Vector2(3f, 3f);
                var mark = Create("Open Mark", tab);
                var triangle = Undo.AddComponent<TriangleGraphic>(mark.gameObject);
                triangle.Pointing = TriangleGraphic.Direction.Up;
                triangle.color = new Color(0.29f, 0.76f, 1f, 1f);
                triangle.raycastTarget = false;
            }

            // 変更10 D-23: つまみは横を詰める（0.44 → 0.32 幅）。中は 所持金のアイコン・所持金・お金の倍率・矢印。
            Anchor(tab, new Vector2(0.34f, BarHeight / drawerHeight), new Vector2(0.66f, 1f));
            Undo.RecordObject(tab, "HUD");
            tab.anchoredPosition = Vector2.zero;
            Anchor(tab.Find("Open Mark") as RectTransform, new Vector2(0.88f, 0.25f), new Vector2(0.96f, 0.75f));

            var coins = (RectTransform)((TMP_Text)serialized.FindProperty("moneyText").objectReferenceValue).transform;
            var coinIcon = coins.parent.Find("Coin Icon") as RectTransform;
            Undo.SetTransformParent(coinIcon, tab, "HUD");
            Undo.SetTransformParent(coins, tab, "HUD");
            Undo.RecordObject(coinIcon, "HUD");
            coinIcon.anchorMin = coinIcon.anchorMax = new Vector2(0.11f, 0.5f);
            coinIcon.pivot = new Vector2(0.5f, 0.5f);
            coinIcon.anchoredPosition = Vector2.zero;
            coinIcon.sizeDelta = new Vector2(46f, 46f);
            Relayout(coinIcon.gameObject, null, s => s);
            Anchor(coins, new Vector2(0.19f, 0.04f), new Vector2(0.6f, 0.96f));
            var text = coins.GetComponent<TMP_Text>();
            Undo.RecordObject(text, "HUD");
            text.alignment = TextAlignmentOptions.MidlineLeft;
            text.enableAutoSizing = false;
            text.fontSize = 46f;
            Relayout(coins.gameObject, null, s => s);
            // 文字ありの「所持金」はアイコンの左。
            foreach (Transform child in coinIcon)
            {
                if (child.GetComponent<TextModeLabel>() != null)
                {
                    Label((RectTransform)child, Vector2.zero, new Vector2(0f, 1f), new Vector2(-150f, 0f), new Vector2(-8f, 0f));
                }
            }

            BuildMoneyRate(tab, serialized);

            // 変更2（D-08）: つまみのクリックで開閉する。
            var button = tab.GetComponent<Button>();
            if (button == null)
            {
                button = Undo.AddComponent<Button>(tab.gameObject);
            }

            button.targetGraphic = tab.GetComponent<Image>();
            var drawerSerialized = new SerializedObject(drawer.GetComponent<CardDrawer>());
            drawerSerialized.FindProperty("cards").objectReferenceValue = bar;
            drawerSerialized.FindProperty("tab").objectReferenceValue = tab;
            drawerSerialized.FindProperty("tabButton").objectReferenceValue = button;
            drawerSerialized.FindProperty("arrow").objectReferenceValue = tab.Find("Open Mark").GetComponent<TriangleGraphic>();
            drawerSerialized.FindProperty("battle").objectReferenceValue = battle;
            drawerSerialized.ApplyModifiedProperties();
        }

        // 変更10 D-23: お金の倍率は所持金の隣に「×1.2」と出す（倍率が上がっている間だけ、OperationBarStatus が濃さを決める）。
        // つまみの中に金色の字だけを置き、欄で使っていた金貨のアイコンは隠す（所持金のアイコンと並ぶので）。
        private static void BuildMoneyRate(RectTransform tab, SerializedObject serialized)
        {
            var rate = (RectTransform)((CanvasGroup)serialized.FindProperty("moneyRateGroup").objectReferenceValue).transform;
            var oldParent = rate.parent;
            Undo.SetTransformParent(rate, tab, "HUD");
            Undo.RecordObject(rate, "HUD");
            rate.pivot = new Vector2(0.5f, 0.5f);
            rate.localScale = Vector3.one;
            Anchor(rate, new Vector2(0.6f, 0.04f), new Vector2(0.87f, 0.96f));
            var icon = rate.Find("Icon");
            if (icon != null)
            {
                Undo.RecordObject(icon.gameObject, "HUD");
                icon.gameObject.SetActive(false);
            }

            var value = (TMP_Text)serialized.FindProperty("moneyRateText").objectReferenceValue;
            Anchor(value.rectTransform, Vector2.zero, Vector2.one);
            Undo.RecordObject(value, "HUD");
            value.alignment = TextAlignmentOptions.MidlineLeft;
            value.enableAutoSizing = false;
            value.fontSize = 40f;
            value.color = new Color(1f, 0.84f, 0.3f, 1f);
            Relayout(value.gameObject, null, s => s);
            Relayout(rate.gameObject, null, s => s);
            foreach (Transform child in rate)
            {
                if (child.GetComponent<TextModeLabel>() != null)
                {
                    // 文字ありの「お金の倍率」は倍率の上（戦闘の側）。
                    Label((RectTransform)child, new Vector2(0f, 1f), Vector2.one, new Vector2(-40f, 4f), new Vector2(60f, 40f));
                }
            }

            if (oldParent != null && oldParent != tab && oldParent.childCount == 0 && oldParent.GetComponent<SlotSkillTray>() == null)
            {
                Undo.DestroyObjectImmediate(oldParent.gameObject);
            }
        }

        // --- FR-008 噴水の金貨は数枚だけ。 ---
        private static void SetCoinFountain()
        {
            var effect = Object.FindAnyObjectByType<CoinFountainEffect>(FindObjectsInactive.Include);
            if (effect == null)
            {
                Debug.LogWarning("[SlotTower Setup] CoinFountainEffect がない。");
                return;
            }

            var serialized = new SerializedObject(effect);
            serialized.FindProperty("fountainCoins").intValue = 5;
            serialized.ApplyModifiedProperties();
        }

        // --- 文字あり版 ---

        // 部品の名前（文字ありだけ出る）を部品の下に置く。上の帯は画面の上端なので、名前は上ではなく下（戦闘の上）に出す。
        private static void LabelBelow(RectTransform owner, RectTransform label = null)
        {
            if (label == null)
            {
                foreach (Transform child in owner)
                {
                    if (child.GetComponent<TextModeLabel>() != null)
                    {
                        label = (RectTransform)child;
                        break;
                    }
                }
            }

            if (label != null)
            {
                Label(label, Vector2.zero, new Vector2(1f, 0f), new Vector2(-70f, -50f), new Vector2(70f, -6f));
            }
        }

        private static void Label(RectTransform label, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            var layout = label.GetComponent<TextModeLayout>();
            if (layout == null)
            {
                return;
            }

            // 文字なしでは隠れている。文字ありの位置だけ変える（表示の切り替えはそのまま）。
            Undo.RecordObject(layout, "HUD");
            var text = layout.Text;
            text.anchorMin = anchorMin;
            text.anchorMax = anchorMax;
            text.offsetMin = offsetMin;
            text.offsetMax = offsetMax;
            layout.Configure(layout.Affected | TextModeLayout.Parts.Rect, layout.NoText, text);
            EditorUtility.SetDirty(layout);
        }

        /// <summary>
        /// 部品の文字なし版の値を今のシーンの値で置き直し、文字あり版は文字なし版から <paramref name="text"/> で作る（字の大きさ・色は前の文字あり版を引き継ぐ）。
        /// <paramref name="parts"/> が null なら今の項目のまま。<paramref name="keepParts"/> が false なら項目を <paramref name="parts"/> にする。
        /// </summary>
        private static void Relayout(GameObject target, TextModeLayout.Parts? parts, Func<TextModeLayout.State, TextModeLayout.State> text,
            bool keepParts = true)
        {
            var layout = target.GetComponent<TextModeLayout>();
            if (layout == null)
            {
                return;
            }

            Undo.RecordObject(layout, "HUD");
            var noText = TextModeLayout.Read(target);
            var oldText = layout.Text;
            var affected = keepParts ? layout.Affected : parts ?? layout.Affected;
            var next = text(noText);
            if ((layout.Affected & TextModeLayout.Parts.Font) != 0)
            {
                next.fontSize = oldText.fontSize;
                next.autoSize = oldText.autoSize;
                next.fontSizeMin = oldText.fontSizeMin;
                next.fontSizeMax = oldText.fontSizeMax;
            }

            if ((layout.Affected & TextModeLayout.Parts.Color) != 0)
            {
                next.color = oldText.color;
            }

            if (!keepParts && parts.HasValue)
            {
                affected = layout.Affected & parts.Value;
            }

            layout.Configure(affected, noText, next);
            EditorUtility.SetDirty(layout);
        }

        private static RectTransform Create(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            Undo.RegisterCreatedObjectUndo(go, "HUD");
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            return rect;
        }

        private static void Anchor(RectTransform rect, Vector2 min, Vector2 max)
        {
            Undo.RecordObject(rect, "HUD");
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }
    }
}
