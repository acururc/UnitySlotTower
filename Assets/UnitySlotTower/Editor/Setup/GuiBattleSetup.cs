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
using UnitySlotTower.Slot;
using UnitySlotTower.Ui;
using static UnitySlotTower.Editor.Setup.GuiKit;

namespace UnitySlotTower.Editor.Setup
{
    /// <summary>
    /// spec 032: 戦闘画面の上の枠・所持金・札・操作部を作り替える（FR-002・FR-003・FR-007〜FR-009、見本 `hud5.png`）。
    /// 参照されている部品は残して見た目と位置を替える。何度実行しても同じ結果になる。このあと
    /// `Build Cabinet Frame (T614)` → `Game Entry and Exit Screens (spec 029)` を実行する（リールを下げるため）。
    /// </summary>
    internal static class GuiBattleSetup
    {
        private const string DeckName = "Control Deck";
        private const float DrawerTop = 0.56f;
        private const float BarTop = 0.5f;
        // 札は units.csv の順（値段の安い順）。
        private static readonly string[] Units = { "sword", "tank", "archer", "buffer" };
        private static readonly Color[] Hues = { Hex("ff4b45"), Hex("a34cff"), Hex("ffb02e"), Hex("ff5aa8") };
        private static readonly Color CardFill = Hex("070b14");

        [MenuItem("Tools/UnitySlotTower/Setup/GUI Redesign Battle (spec 032)")]
        private static void Build()
        {
            var scene = SceneManager.GetActiveScene();
            var status = Object.FindAnyObjectByType<OperationBarStatus>(FindObjectsInactive.Include);
            var cabinet = Object.FindAnyObjectByType<SlotCabinet>(FindObjectsInactive.Include);
            var drawer = Object.FindAnyObjectByType<CardDrawer>(FindObjectsInactive.Include);
            var root = GameObject.Find("Portrait Root")?.transform as RectTransform;
            if (scene.name != GameSession.GameScene || status == null || cabinet == null || drawer == null || root == null)
            {
                Debug.LogError("[SlotTower Setup] Game シーンを開いてから実行する。");
                return;
            }

            ImportArt();
            BuildTop(root, status);
            BuildMoney(root, status, drawer);
            var bar = drawer.CardsRect;
            if (bar.TryGetComponent<Image>(out var back)) back.color = Color.clear;
            for (var i = 0; i < 4; i++) BuildCard(root, bar, i);
            BuildPreview(root, bar);
            BuildDetail();
            BuildDeck(root, cabinet);
            Assign(Object.FindAnyObjectByType<SlotShowcaseGuide>(FindObjectsInactive.Include), ("battle", Object.FindAnyObjectByType<BattleController>()));

            SyncTextMode(root.Find("Top Band"));
            SyncTextMode(drawer.transform);
            SyncTextMode(cabinet.transform);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[SlotTower Setup] 戦闘画面の GUI を spec 032 にした。");
        }

        // ---------------- 上の枠3つ ----------------

        private static void BuildTop(RectTransform root, OperationBarStatus status)
        {
            var area = (RectTransform)status.transform;
            Remove(area, "Center Plate", "Stage Plate", "Life Plate", "Wave Plate", "Speed Plate", "Life Bar", "Stage Bar", "Stage", "Flag Icon");
            Plate(root, area, "Speed Plate", 1020f, 168f, 216f, 72f, new Vector4(0f, 0f, 0f, 30f));
            Plate(root, area, "Wave Plate", 452f, 168f, 412f, 58f, new Vector4(0f, 0f, 26f, 26f));
            Plate(root, area, "Life Plate", 80f, 168f, 292f, 72f, new Vector4(0f, 0f, 32f, 0f));

            var life = Ref<TMP_Text>(status, "lifeText");
            HudIcon(root, area.Find("Life Icon"), "Life", 121f, 205f, 50f, Hex("ff4a6a"));
            Number(life, 60f, Steel, TextAlignmentOptions.MidlineLeft);
            At(root, life.rectTransform, 156f, 172f, 76f, 66f);
            var lifeBar = Segments(root, area, "Life Bar", 10, k => new Rect(231f + 9f * k, 190f, 19f, 30f), 13f, Hex("ff4a6a"), Hex("35202c"));

            HudIcon(root, Child(area, "Flag Icon"), "Flag", 518f, 197f, 42f, Hex("ffd34d"));
            var stage = Child(area, "Stage").gameObject.AddComponent<TextMeshProUGUI>();
            stage.text = "1/8";
            Number(stage, 44f, Steel, TextAlignmentOptions.MidlineLeft);
            At(root, stage.rectTransform, 540f, 172f, 74f, 50f);
            var stageBar = Segments(root, area, "Stage Bar", 8, k => new Rect(616f + 13f * k, 184f, 16f, 26f), 7f, Hex("ffd34d"), Hex("2a3950"));

            var remaining = Ref<TMP_Text>(status, "remainingText");
            HudIcon(root, area.Find("Enemy Icon"), "Foe", 752f, 197f, 42f, Hex("ff5a4d"));
            Number(remaining, 46f, Steel, TextAlignmentOptions.MidlineLeft);
            At(root, remaining.rectTransform, 777f, 172f, 72f, 50f);

            var line = Child(area.Find("Speed Plate"), "Divider");
            Swap<Image>(line.gameObject).color = Hex("33506b");
            line.GetComponent<Image>().raycastTarget = false;
            At(root, line, 1135f, 176f, 3f, 56f);
            var speed = CornerButton(root, area, "Speed Button", 1036f, 100f);
            var speedText = Ref<TMP_Text>(status, "speedText");
            Number(speedText, 42f, Steel, TextAlignmentOptions.Midline);
            PauseScreenSetup.Place(speedText.rectTransform, speed, Vector2.zero, Vector2.one);
            var pause = CornerButton(root, area, "Pause Button", 1136f, 100f);
            Remove(pause, "Bar Left", "Bar Right");
            Icon(At(root, Child(pause, "Icon"), 1164f, 182f, 44f, 44f), "Pause", Hex("eaf6ff"));

            // 発動中の効果の欄は、ライフの枠の下へ下げる。
            var tray = (RectTransform)area.parent.Find("Skill Tray");
            tray.anchorMin = new Vector2(tray.anchorMin.x, -0.842f);
            tray.anchorMax = new Vector2(tray.anchorMax.x, 0.038f);
            tray.offsetMin = tray.offsetMax = Vector2.zero;

            Assign(status, ("stageText", stage), ("lifeBar", lifeBar), ("stageBar", stageBar));
            var fields = new SerializedObject(status);
            fields.FindProperty("pausedColor").colorValue = Alpha(GoldLine, 0.3f);
            fields.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void Plate(RectTransform root, RectTransform area, string name, float x, float y, float w, float h, Vector4 lean)
        {
            var rect = At(root, Child(area, name), x, y, w, h);
            rect.SetAsFirstSibling();
            Lean(rect, PlateFill, Blue, 3.5f, lean, 12f);
        }

        // 前の部品（丸や三角で組んだ絵）を1枚の絵に替える。文字あり版の名前は残す。
        private static void HudIcon(RectTransform root, Transform target, string art, float cx, float cy, float size, Color color)
        {
            var rect = (RectTransform)target;
            foreach (var child in rect.Cast<Transform>().Where(c => c.GetComponent<TextModeLabel>() == null).ToArray()) Object.DestroyImmediate(child.gameObject);
            Icon(rect, art, color).enabled = true;
            At(root, rect, cx - size * 0.5f, cy - size * 0.5f, size, size);
        }

        private static RectTransform CornerButton(RectTransform root, RectTransform area, string name, float x, float w)
        {
            var button = (RectTransform)area.Find(name);
            Remove(button, "Frame");
            var image = button.GetComponent<Image>();
            image.sprite = null;
            image.color = Color.clear;
            At(root, button, x, 168f, w, 72f);
            button.SetAsLastSibling();
            return button;
        }

        private static SegmentBar Segments(RectTransform root, RectTransform area, string name, int count, System.Func<int, Rect> at, float lean, Color on, Color off)
        {
            Remove(area, name);
            var holder = Child(area, name);
            var parts = new Graphic[count];
            for (var k = 0; k < count; k++)
            {
                var r = at(k);
                parts[k] = Lean(At(root, Child(holder, $"Segment {k + 1}"), r.x, r.y, r.width, r.height), off, Color.clear, 0f, new Vector4(lean, 0f, lean, 0f));
            }

            return Bar(holder.gameObject, parts, on, off);
        }

        // ---------------- 所持金の枠 ----------------

        private static void BuildMoney(RectTransform root, OperationBarStatus status, CardDrawer drawer)
        {
            var bottom = PortraitLayout.SlotAreaTop;
            var holder = (RectTransform)drawer.transform;
            holder.anchorMin = new Vector2(0f, bottom);
            holder.anchorMax = new Vector2(1f, DrawerTop);
            holder.offsetMin = holder.offsetMax = Vector2.zero;
            var bar = drawer.CardsRect;
            bar.anchorMin = Vector2.zero;
            bar.anchorMax = new Vector2(1f, (BarTop - bottom) / (DrawerTop - bottom));
            bar.offsetMin = bar.offsetMax = Vector2.zero;

            var tab = drawer.TabRect;
            if (tab.TryGetComponent<Outline>(out var outline)) Object.DestroyImmediate(outline);
            tab.GetComponent<Image>().color = Color.clear;
            Remove(tab, "Deploy Plate", "Plate", "Plate Shine", "Deploy Bar");
            foreach (var old in tab.Cast<Transform>().Where(c => c.name.StartsWith("Deploy")).ToArray()) Object.DestroyImmediate(old.gameObject);
            At(root, tab, 392f, 866f, 572f, 74f);
            var shine = At(root, Child(tab, "Plate Shine"), 412f, 872f, 194f, 62f);
            Lean(shine, Alpha(Hex("ffc23c"), NeonFrame.LightAlpha(0.22f)), Color.clear, 0f, new Vector4(38f, 0f, 36f, 0f)).transform.SetAsFirstSibling();
            var plate = At(root, Child(tab, "Plate"), 392f, 866f, 572f, 74f);
            Lean(plate, PlateFill, GoldLine, 3.5f, new Vector4(44f, 44f, 0f, 0f), 12f).transform.SetAsFirstSibling();

            var money = Ref<TMP_Text>(status, "moneyText");
            Number(money, 68f, Gold, TextAlignmentOptions.MidlineLeft);
            At(root, money.rectTransform, 466f, 870f, 230f, 68f);
            // お札の絵は数字の ¥ と重なるので出さない（勝利の帯が写すので、部品は残して隠す）。
            tab.Find("Coin Icon").gameObject.SetActive(false);

            var rate = (RectTransform)Ref<CanvasGroup>(status, "moneyRateGroup").transform;
            At(root, rate, 698f, 880f, 114f, 48f);
            Remove(rate, "Badge");
            Lean(Child(rate, "Badge"), Hex("7a1fd0"), Hex("d9a6ff"), 3f, new Vector4(16f, 0f, 16f, 0f)).transform.SetAsFirstSibling();
            var value = Ref<TMP_Text>(status, "moneyRateText");
            Number(value, 36f, Steel, TextAlignmentOptions.Midline);
            PauseScreenSetup.Place(value.rectTransform, rate, Vector2.zero, Vector2.one);

            var deploy = Segments(root, tab, "Deploy Bar", 8, k => new Rect(828f + k % 4 * 14f - (k > 3 ? 6f : 0f), k > 3 ? 906f : 882f, 16f, 18f), 6f, Blue, Hex("26344a"));
            var mark = (RectTransform)tab.Find("Open Mark");
            mark.GetComponent<Graphic>().color = Blue;
            At(root, mark, 902f, 892f, 28f, 20f);
            Assign(status, ("deployBar", deploy));
        }

        // ---------------- 札 ----------------

        private static void BuildCard(RectTransform root, RectTransform bar, int i)
        {
            const float w = 276f;
            const float h = 172f;
            var x = 86f + i * 288f;
            const float y = 950f;
            var n = i + 1;

            // 地: 暗い板 → 役割の色の面と斜めの照り → 強化の面と仕切り。
            var card = At(root, (RectTransform)bar.Find($"Card Frame {n}"), x, y, w, h);
            for (var c = card.childCount - 1; c >= 0; c--) Object.DestroyImmediate(card.GetChild(c).gameObject);
            Frame(card, CardFill, Color.clear, 0f, 20f);
            var hue = Lean(At(root, Child(card, "Hue"), x, y, 190f, h), Color.Lerp(CardFill, Hues[i], 0.62f), Color.clear, 0f, new Vector4(0f, 0f, 30f, 0f));
            hue.Shape(UiPanel.Corners.TopLeft, new Vector4(0f, 0f, 30f, 0f) * U).Configure(20f * U, 0f, Color.clear, 0f, 0f, 0f, 0f);
            hue.Shade(new Color(0.16f, 0.16f, 0.18f, 1f));
            Lean(At(root, Child(card, "Streak"), x + 30f, y, 106f, h), new Color(1f, 1f, 1f, NeonFrame.LightAlpha(0.2f)), Color.clear, 0f, new Vector4(70f, 0f, 70f, 0f));
            var upgradeFace = Lean(At(root, Child(card, "Upgrade Face"), x + 166f, y, 110f, h), Hex("0e1523"), Color.clear, 0f, Vector4.zero);
            upgradeFace.Shape(UiPanel.Corners.BottomRight, new Vector4(30f, 0f, 0f, 0f) * U).Configure(20f * U, 0f, Color.clear, 0f, 0f, 0f, 0f);
            Lean(At(root, Child(card, "Divider"), x + 161.5f, y, 33f, h), Hex("4a90ba"), Color.clear, 0f, new Vector4(30f, 0f, 30f, 0f));

            // 左の面: 役割の絵・待ち時間・値段・青い棒。押す所は面と同じ大きさ。
            var icon = At(root, (RectTransform)bar.Find($"Unit Icon {n}"), x, y, 178f, h);
            Remove(icon, "Cost Back", "Selected Frame", "Afford");
            icon.GetComponent<Image>().color = Color.clear;
            var art = At(root, (RectTransform)icon.Find("Job Art"), x + 34f, y + 8f, 102f, 102f);
            for (var c = art.childCount - 1; c >= 0; c--) Object.DestroyImmediate(art.GetChild(c).gameObject);
            var role = Icon(Child(art, "Role"), "Role " + Units[i], Color.white);
            // 文字あり版の名前も、その枠の職に合わせる。
            foreach (var label in icon.GetComponentsInChildren<TextModeLabel>(true))
            {
                if (!label.Id.StartsWith("unit_")) continue;
                var labelFields = new SerializedObject(label);
                labelFields.FindProperty("id").stringValue = "unit_" + Units[i];
                labelFields.ApplyModifiedPropertiesWithoutUndo();
                label.name = "Text Label unit_" + Units[i];
            }

            var gauge = At(root, (RectTransform)icon.Find("Cooldown Gauge"), x, y, 190f, h).GetComponent<Image>();
            gauge.sprite = Sprite($"{HudArt}/Card Left.png");
            gauge.color = new Color(0.01f, 0.02f, 0.05f, 0.72f);
            var cost = icon.Find("Cost").GetComponent<TMP_Text>();
            Number(cost, 50f, Steel, TextAlignmentOptions.Midline);
            At(root, cost.rectTransform, x + 8f, y + 112f, 152f, 50f);
            var track = At(root, Child(icon, "Afford"), x + 8f, y + h - 9f, 146f, 7f);
            var trackImage = Swap<Image>(track.gameObject);
            trackImage.color = Hex("1c2a40");
            trackImage.raycastTarget = false;
            var fill = Child(track, "Fill");
            var fillImage = Swap<Image>(fill.gameObject);
            fillImage.color = Blue;
            fillImage.raycastTarget = false;
            track.gameObject.SetActive(false);

            // 縁は一番上に描く。
            Remove(bar, $"Card Line {n}", $"Card Selected {n}");
            var line = Frame(At(root, Child(bar, $"Card Line {n}"), x, y, w, h), Color.clear, Hex("8fe0ff"), 4f, 20f, 12f);
            var selected = Frame(At(root, Child(bar, $"Card Selected {n}"), x, y, w, h), new Color(1f, 1f, 1f, NeonFrame.LightAlpha(0.16f)), Color.white, 6f, 20f, 20f, 0.9f);
            selected.enabled = false;

            var barIcon = icon.GetComponent<UnitBarIcon>();
            Assign(barIcon, ("body", hue), ("selectedFrame", selected), ("cardFrame", line), ("roleArt", role), ("affordTrack", track.gameObject), ("affordFill", fill), ("stateFrame", null));
            var iconFields = new SerializedObject(barIcon);
            iconFields.FindProperty("cooldownFontSize").floatValue = 76f;
            iconFields.ApplyModifiedPropertiesWithoutUndo();

            BuildUpgrade(root, (RectTransform)bar.Find($"Upgrade Icon {n}"), upgradeFace, x, y, h);
        }

        // 詳細の板の職の絵も、札と同じ素材・同じ順にする。
        private static void BuildDetail()
        {
            var panel = Object.FindAnyObjectByType<UnitDetailPanel>(FindObjectsInactive.Include);
            var arts = new SerializedObject(panel).FindProperty("jobArts");
            for (var i = 0; i < arts.arraySize; i++)
            {
                var art = ((GameObject)arts.GetArrayElementAtIndex(i).objectReferenceValue).transform;
                for (var c = art.childCount - 1; c >= 0; c--) Object.DestroyImmediate(art.GetChild(c).gameObject);
                Icon((RectTransform)art, "Role " + Units[i], Color.Lerp(Hues[i], Color.white, 0.35f));
            }
        }

        private static void BuildUpgrade(RectTransform root, RectTransform button, Graphic face, float x, float y, float h)
        {
            At(root, button, x + 178f, y, 98f, h);
            button.GetComponent<Image>().color = Color.clear;
            var chevrons = (RectTransform)button.Find("Chevrons");
            Remove(chevrons, "Arrow Back");
            var arrow = Icon((RectTransform)chevrons.Find("Arrow"), "Upgrade", Gold);
            At(root, arrow.rectTransform, x + 199f, y + 13f, 62f, 62f);
            var cost = button.Find("Cost").GetComponent<TMP_Text>();
            Number(cost, 34f, Gold, TextAlignmentOptions.Midline);
            At(root, cost.rectTransform, x + 182f, y + 110f, 84f, 40f);
            At(root, (RectTransform)button.Find("Max Star"), x + 198f, y + 12f, 64f, 62f);
            // 押せる合図の照りは、矢印・段・値段の後ろを薄く通す。
            var shine = button.Find("Shine");
            shine.SetAsFirstSibling();
            shine.GetComponent<Graphic>().color = new Color(1f, 1f, 1f, NeonFrame.LightAlpha(0.35f));
            var pips = new Object[5];
            for (var k = 0; k < pips.Length; k++)
            {
                pips[k] = Lean(At(root, (RectTransform)button.Find($"Level {k + 1}"), x + 186f + 16f * k, y + 86f, 16f, 13f), Gold, Color.clear, 0f, new Vector4(4f, 0f, 4f, 0f));
            }

            var fields = new SerializedObject(button.GetComponent<UnitUpgradeIcon>());
            fields.FindProperty("background").objectReferenceValue = face;
            fields.FindProperty("arrow").objectReferenceValue = arrow;
            fields.FindProperty("arrowBack").objectReferenceValue = null;
            Array(fields.FindProperty("levelPips"), pips);
            fields.FindProperty("readyFill").colorValue = Hex("6a4708");
            fields.FindProperty("readyInk").colorValue = Hex("ffd34d");
            fields.FindProperty("shortFill").colorValue = Hex("0e1523");
            fields.FindProperty("shortInk").colorValue = Hex("3d4c63");
            fields.FindProperty("shortCost").colorValue = Dim;
            fields.FindProperty("maxFill").colorValue = Hex("33270a");
            fields.FindProperty("gold").colorValue = Hex("ffd34d");
            fields.ApplyModifiedPropertiesWithoutUndo();
        }

        // 強化を買う前の板（spec 037 FR-006、見本 B）。札の枠は RectMask2D の中なので、板はその外（操作部の手前）に置く。
        private static void BuildPreview(RectTransform root, RectTransform bar)
        {
            const string hostName = "Upgrade Preview";
            Remove(root, hostName);
            var host = Child(root, hostName);
            host.SetSiblingIndex(root.Find("Slot Area").GetSiblingIndex());

            var spots = new Object[4];
            var hovers = new Object[4];
            for (var i = 0; i < 4; i++)
            {
                var x = 86f + i * 288f;
                // 真ん中の2枚は、買うかどうかを決める所持金に重ならないよう、つまみの上に出す。
                spots[i] = Point(root, Child(host, $"Spot {i + 1}"), x + 138f, i is 1 or 2 ? 852f : 930f, 0f, 0f, 0f);
                var name = $"Upgrade Hover {i + 1}";
                Remove(bar, name);
                var hover = Lean(At(root, Child(bar, name), x + 166f, 950f, 110f, 172f), Color.clear, Color.white, 5f, Vector4.zero);
                hover.Shape(UiPanel.Corners.BottomRight, new Vector4(30f, 0f, 0f, 0f) * U).Configure(20f * U, 5f * U, Color.white, 0f, 0f, 0f, 0f);
                hover.enabled = false;
                hovers[i] = hover;
            }

            var content = Point(root, Child(host, "Content"), 224f, 930f, 276f, 200f, 0f);
            Frame(content, Alpha(Hex("07101c"), NeonFrame.DarkAlpha(0.95f)), Hex("8fe0ff"), 4f, 0f, 12f);
            var tip = Child(content, "Tip");
            tip.anchorMin = tip.anchorMax = new Vector2(0.8f, 0f);
            tip.pivot = new Vector2(0.5f, 1f);
            tip.sizeDelta = new Vector2(30f, 16f) * U;
            tip.anchoredPosition = Vector2.zero;
            var tipMark = Swap<TriangleGraphic>(tip.gameObject);
            tipMark.Pointing = TriangleGraphic.Direction.Down;
            tipMark.color = Hex("8fe0ff");
            tipMark.raycastTarget = false;

            const float rowHeight = 56f;
            const string speedArt = "Assets/UnitySlotTower/Art/Icons/Kenney/fastForward.png";
            ImportSprite(speedArt);
            var icons = new[]
            {
                ("Attack", "Assets/UnitySlotTower/Art/Icons/Symbols/fist.png"), ("Speed", speedArt),
                ("Block", "Assets/UnitySlotTower/Art/Ui/Help/Wall.png"), ("Buff", $"{HudArt}/Role buffer.png"), ("Hp", $"{HudArt}/Life.png"),
            };
            var preview = host.gameObject.AddComponent<UnitUpgradePreview>();
            var fields = new SerializedObject(preview);
            var rows = fields.FindProperty("rows");
            rows.arraySize = icons.Length;
            for (var i = 0; i < icons.Length; i++)
            {
                var row = Child(content, icons[i].Item1);
                row.anchorMin = new Vector2(0f, 1f);
                row.anchorMax = Vector2.one;
                row.pivot = new Vector2(0.5f, 1f);
                row.sizeDelta = new Vector2(-8f * U, rowHeight * U);
                row.anchoredPosition = Vector2.zero;
                var highlight = Lean(Child(row, "Highlight"), Alpha(Gold, NeonFrame.LightAlpha(0.16f)), Color.clear, 0f, Vector4.zero);
                Picture(Part(row, "Icon", 14f, 46f, 46f), icons[i].Item2, Color.white);
                var now = Number(Part(row, "Now", 66f, 80f, rowHeight).gameObject.AddComponent<TextMeshProUGUI>(), 44f, Hex("aab7c9"), TextAlignmentOptions.MidlineRight);
                var arrow = Swap<TriangleGraphic>(Part(row, "Arrow", 157f, 16f, 20f).gameObject);
                arrow.color = Hex("6f86a3");
                arrow.raycastTarget = false;
                var next = Number(Part(row, "Next", 184f, 80f, rowHeight).gameObject.AddComponent<TextMeshProUGUI>(), 44f, Hex("5dff8a"), TextAlignmentOptions.MidlineLeft);
                now.text = next.text = "0";
                var element = rows.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("root").objectReferenceValue = row;
                element.FindPropertyRelative("now").objectReferenceValue = now;
                element.FindPropertyRelative("next").objectReferenceValue = next;
                element.FindPropertyRelative("highlight").objectReferenceValue = highlight;
            }

            fields.FindProperty("battle").objectReferenceValue = Object.FindAnyObjectByType<BattleController>();
            fields.FindProperty("content").objectReferenceValue = content;
            Array(fields.FindProperty("spots"), spots);
            Array(fields.FindProperty("hoverFrames"), hovers);
            fields.FindProperty("rowHeight").floatValue = rowHeight * U;
            fields.FindProperty("padding").floatValue = 10f * U;
            fields.ApplyModifiedPropertiesWithoutUndo();
            content.gameObject.SetActive(false);
            for (var i = 0; i < 4; i++) Assign(bar.Find($"Upgrade Icon {i + 1}").GetComponent<UnitUpgradeIcon>(), ("preview", preview));
        }

        // 板の行の部品: 左からの px と大きさ、高さは行の中央。
        private static RectTransform Part(RectTransform row, string name, float x, float w, float h)
        {
            var part = Child(row, name);
            part.anchorMin = part.anchorMax = new Vector2(0f, 0.5f);
            part.pivot = new Vector2(0f, 0.5f);
            part.sizeDelta = new Vector2(w, h) * U;
            part.anchoredPosition = new Vector2(x * U, 0f);
            return part;
        }

        // ---------------- 操作部 ----------------

        private static void BuildDeck(RectTransform root, SlotCabinet cabinet)
        {
            var area = (RectTransform)cabinet.transform;
            LowerReels(area);
            Remove(area, DeckName, "Lever Hint");
            var window = area.Find("Reel Window");

            var deck = Child(area, DeckName);
            deck.SetSiblingIndex(window.GetSiblingIndex() + 1);
            At(root, deck, 0f, 1136f, 1316f, 172f);
            var board = Icon(Child(deck, "Board"), "Deck", Color.white);
            board.preserveAspect = false;
            board.raycastTarget = true; // 段の上のクリックを盤面へ通さない
            var glowLine = Frame(At(root, Child(deck, "Glow Line"), 34f, 1290f, 1248f, 5f), Blue, Color.clear, 0f, 0f);
            glowLine.Configure(0f, 1f, Blue, 12f * U, 0.7f, 0f, 0f);

            var lights = new Object[3];
            for (var i = 0; i < 3; i++)
            {
                var cx = 423f + 235f * i;
                Icon(At(root, Child(deck, $"Stop {i + 1}"), cx - 64f, 1168f, 128f, 116f), "Stop Off", Color.white);
                lights[i] = Icon(At(root, Child(deck, $"Stop {i + 1} Light"), cx - 64f, 1168f, 128f, 116f), "Stop On", Color.white);
                ((Graphic)lights[i]).enabled = false;
            }

            // レバー: 絵は全部ボタンの子にして、見せ場で一緒に脈打つようにする。
            var lever = (RectTransform)cabinet.LeverRect;
            foreach (var old in lever.Cast<Transform>().Where(c => c.GetComponent<TextModeLabel>() == null).ToArray()) Object.DestroyImmediate(old.gameObject);
            var leverImage = lever.GetComponent<Image>();
            leverImage.sprite = null;
            leverImage.color = Color.clear;
            At(root, lever, 42f, 1138f, 116f, 148f);
            Icon(At(root, Child(lever, "Base"), 33.5f, 1190f, 133f, 100f), "Lever Base", Color.white);
            var ring = Icon(At(root, Child(lever, "Ring"), 33.5f, 1190f, 133f, 100f), "Lever Ring", Blue);
            var stick = Point(root, Child(lever, "Stick"), 100f, 1244f, 20f, 66f, 0f);
            Icon(stick, "Lever Stick", Color.white).preserveAspect = false;
            var knob = Point(root, Child(lever, "Knob"), 100f, 1178f, 78f, 78f, 0.5f);
            Icon(knob, "Lever Knob", Color.white);

            // 賭けボタン: 青い面に、斜めの金のランプ3つ。
            var bet = Ref<Button>(cabinet, "betButton");
            var betRect = (RectTransform)bet.transform;
            for (var c = betRect.childCount - 1; c >= 0; c--)
            {
                if (betRect.GetChild(c).GetComponent<TextModeLabel>() == null) Object.DestroyImmediate(betRect.GetChild(c).gameObject);
            }

            var betImage = betRect.GetComponent<Image>();
            betImage.sprite = null;
            betImage.color = Color.clear;
            At(root, betRect, 189f, 1188f, 141f, 74f);
            var slant = new Vector4(9f, 0f, 9f, 0f);
            Lean(At(root, Child(betRect, "Shadow"), 188f, 1196f, 141f, 74f), Hex("05080f"), Color.clear, 0f, slant);
            var face = Lean(At(root, Child(betRect, "Face"), 189f, 1188f, 141f, 74f), BlueFace, Pale, 3f, slant, 10f).Shade(BlueShade, 0.3f);
            bet.targetGraphic = face;
            var on = new Object[3];
            var off = new Object[3];
            for (var k = 0; k < 3; k++)
            {
                var lx = 204.5f + 38f * k;
                var lean = new Vector4(5.5f, 0f, 5.5f, 0f);
                off[k] = Lean(At(root, Child(betRect, $"Lamp {k + 1} Off"), lx, 1201f, 35.5f, 48f), Hex("07111d"), Hex("33506b"), 2.5f, lean).gameObject;
                on[k] = Lean(At(root, Child(betRect, $"Lamp {k + 1} On"), lx, 1201f, 35.5f, 48f), LampFace, Hex("fff3b8"), 2.5f, lean, 9f).Shade(LampShade, 0.45f).gameObject;
            }

            // コインの枚数: 黒い板に絵と7セグ。
            Lean(At(root, Child(deck, "Credit Plate"), 1026f, 1179f, 184f, 92f), Hex("03060b"), Hex("8b9db3"), 3.5f, new Vector4(11.5f, 0f, 11.5f, 0f));
            var coin = Picture((RectTransform)area.Find("Coin Icon"), $"{SlotSymbolArt.SpriteFolder}/coin.png", Color.white);
            At(root, coin.rectTransform, 1040f, 1194f, 68f, 60f);
            var credit = (RectTransform)area.Find("Credit");
            if (credit.TryGetComponent<TextModeLayout>(out var layout)) Object.DestroyImmediate(layout);
            var digits = Swap<SevenSegment>(credit.gameObject);
            digits.color = Hex("8df0ff");
            digits.raycastTarget = false;
            digits.Value = 10;
            At(root, credit, 1112f, 1196f, 84f, 58f);

            var parts = new SerializedObject(cabinet);
            parts.FindProperty("credit").objectReferenceValue = digits;
            parts.FindProperty("coinIcon").objectReferenceValue = coin;
            parts.FindProperty("leverHint").objectReferenceValue = null;
            Array(parts.FindProperty("betCoins"), on);
            Array(parts.FindProperty("betSlots"), off);
            parts.ApplyModifiedPropertiesWithoutUndo();

            var motion = deck.gameObject.AddComponent<SlotControlDeck>();
            Assign(motion, ("cabinet", cabinet), ("knob", knob), ("stick", stick), ("betFace", face),
                ("lights", Object.FindAnyObjectByType<SlotCabinetLights>(FindObjectsInactive.Include)), ("ring", ring), ("glowLine", glowLine));
            var fields = new SerializedObject(motion);
            Array(fields.FindProperty("stopLights"), lights);
            fields.FindProperty("betReady").colorValue = BlueFace;
            fields.FindProperty("betLocked").colorValue = Hex("3a4c68");
            fields.FindProperty("accent").colorValue = Blue;
            fields.FindProperty("leverDrop").floatValue = 28f * U;
            fields.ApplyModifiedPropertiesWithoutUndo();
        }

        // 点に置いて大きさを px で持つ（動かす部品）。
        private static RectTransform Point(RectTransform root, RectTransform rect, float x, float y, float w, float h, float pivotY)
        {
            At(root, rect, x, y, 0f, 0f);
            rect.pivot = new Vector2(0.5f, pivotY);
            rect.sizeDelta = new Vector2(w, h) * U;
            rect.anchoredPosition = Vector2.zero;
            return rect;
        }

        // リール窓と有効ラインの印を GameSceneSetup.ReelWindowPx の高さへ動かす。
        private static void LowerReels(RectTransform area)
        {
            var size = new Vector2(PortraitLayout.ReferenceWidth, PortraitLayout.ReferenceHeight * PortraitLayout.SlotAreaTop);
            var window = (RectTransform)area.Find("Reel Window");
            var move = GameSceneSetup.ReelWindowPx.yMin / size.y - window.anchorMin.y;
            if (Mathf.Abs(move) < 0.0001f) return;
            foreach (Transform child in area)
            {
                if (child.name != "Reel Window" && !child.name.StartsWith("Line Mark") && !child.name.StartsWith("Payline Mark") &&
                    child.name != SlotCabinetFrameSetup.WindowLightsName) continue;
                var rect = (RectTransform)child;
                rect.anchorMin += new Vector2(0f, move);
                rect.anchorMax += new Vector2(0f, move);
            }
        }
    }
}
