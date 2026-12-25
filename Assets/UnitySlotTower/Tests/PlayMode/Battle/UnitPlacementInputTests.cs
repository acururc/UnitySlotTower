using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnitySlotTower.Battle;
using UnitySlotTower.Core.Battle;

namespace UnitySlotTower.Tests.PlayMode.Battle
{
    [Description("AC-002: マウスだけ・キーボードだけで味方を選び、マスと向きを決めて置ける")]
    public sealed class UnitPlacementInputTests
    {
        private Keyboard _keyboard;
        private Mouse _mouse;
        private readonly System.Collections.Generic.List<InputDevice> _disabled = new System.Collections.Generic.List<InputDevice>();
        private bool _runInBackground;
        private InputSettings.EditorInputBehaviorInPlayMode _editorBehavior;
        private InputSettings.BackgroundBehavior _backgroundBehavior;
        private BattleController _battle;
        private BattleFieldView _fieldView;
        private UnitPlacementInput _input;
        private Camera _camera;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            // Editor が非フォーカスでもフレームと入力が進むようにする（後で戻す）。
            _runInBackground = Application.runInBackground;
            Application.runInBackground = true;
            _editorBehavior = InputSystem.settings.editorInputBehaviorInPlayMode;
            _backgroundBehavior = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            // 実機の入力（ゲームパッドを含む）が試験中のポインターやキーに混ざらないよう全部止める。
            foreach (var device in InputSystem.devices)
            {
                if (device.enabled)
                {
                    _disabled.Add(device);
                }
            }

            foreach (var device in _disabled)
            {
                InputSystem.DisableDevice(device);
            }

            _keyboard = InputSystem.AddDevice<Keyboard>("Test Keyboard");
            _mouse = InputSystem.AddDevice<Mouse>("Test Mouse");

            // 前のテストのシーンが消えてから探す（同じフィクスチャのインスタンスが続けて使われる）。
            yield return SceneManager.LoadSceneAsync("Game");
            _battle = Object.FindAnyObjectByType<BattleController>();
            for (var i = 0; i < 300 && _battle.Deployment == null; i++)
            {
                yield return null;
            }

            Assert.That(_battle?.Deployment, Is.Not.Null, "Game シーンの戦闘が始まらない");
            yield return StageTestUtil.WaitForIntro(_battle);
            FundTo250();
            _fieldView = Object.FindAnyObjectByType<BattleFieldView>();
            _input = Object.FindAnyObjectByType<UnitPlacementInput>();
            _camera = GameObject.Find("Battle Camera").GetComponent<Camera>();
            // 物理の当たり判定が揃うまで待つ。
            yield return new WaitForFixedUpdate();
            yield return null;
        }

        [TearDown]
        public void TearDown()
        {
            InputSystem.RemoveDevice(_keyboard);
            InputSystem.RemoveDevice(_mouse);
            foreach (var device in _disabled)
            {
                InputSystem.EnableDevice(device);
            }

            _disabled.Clear();
            InputSystem.settings.editorInputBehaviorInPlayMode = _editorBehavior;
            InputSystem.settings.backgroundBehavior = _backgroundBehavior;
            Application.runInBackground = _runInBackground;
        }

        [UnityTest]
        public IEnumerator Keyboard_Alone_Selects_Places_And_Faces_A_Unit()
        {
            yield return Tap(Key.Digit1);
            var deployment = _battle.Deployment;
            var target = FirstPlaceableCell();
            yield return MoveCursorTo(target);
            yield return Tap(Key.Enter);
            yield return Tap(Key.UpArrow);
            yield return Tap(Key.Enter);

            var unit = _battle.Field.Units[0];
            Assert.That((unit.Definition.Id, unit.Cell, unit.Facing, deployment.Phase),
                Is.EqualTo(("sword", target, Facing.Up, DeployPhase.Idle)));
        }

        [UnityTest]
        public IEnumerator Escape_Steps_Back_From_Facing_To_Cell_To_Nothing()
        {
            yield return Tap(Key.Digit1);
            yield return MoveCursorTo(FirstPlaceableCell());
            yield return Tap(Key.Enter);
            var deployment = _battle.Deployment;

            yield return Tap(Key.Escape);
            var afterFirst = deployment.Phase;
            yield return Tap(Key.Escape);

            Assert.That((afterFirst, deployment.Phase, _battle.Field.Units.Count),
                Is.EqualTo((DeployPhase.ChoosingCell, DeployPhase.Idle, 0)));
        }

        [UnityTest]
        public IEnumerator Shift_With_A_Digit_Does_Not_Select_A_Unit()
        {
            yield return Tap(Key.LeftShift, Key.Digit1);

            Assert.That(_battle.Deployment.Phase, Is.EqualTo(DeployPhase.Idle));
        }

        [UnityTest]
        public IEnumerator Mouse_Alone_Drags_A_Unit_Onto_A_Cell_And_Clicks_Its_Facing()
        {
            var icon = Object.FindObjectsByType<UnitBarIcon>(FindObjectsSortMode.None);
            var firstIcon = System.Array.Find(icon, i => i.name == "Unit Icon 1").GetComponent<RectTransform>();
            var target = FirstPlaceableCell();
            var cellScreen = CellScreen(target);

            yield return OpenCards();
            yield return MouseAt(RectTransformUtility.WorldToScreenPoint(null, firstIcon.position), false);
            yield return MouseAt(RectTransformUtility.WorldToScreenPoint(null, firstIcon.position), true);
            yield return MouseAt(cellScreen, true);
            yield return MouseAt(cellScreen, false);
            var deployment = _battle.Deployment;
            Assert.That((deployment.Phase, deployment.Cursor), Is.EqualTo((DeployPhase.ChoosingFacing, target)));

            var left = (Vector2)_camera.WorldToScreenPoint(_fieldView.CellTopToWorld(target) - _fieldView.transform.right * 1.5f);
            yield return MouseAt(left, false);
            Assert.That((deployment.Facing, _battle.Field.Units.Count), Is.EqualTo((Facing.Left, 0)),
                "クリック前からポインターの方向を向く");

            yield return MouseAt(left, true);
            yield return MouseAt(left, false);

            var unit = _battle.Field.Units[0];
            Assert.That((unit.Definition.Id, unit.Cell, unit.Facing), Is.EqualTo(("sword", target, Facing.Left)));
        }

        [UnityTest, Description("2026-12-25: 札を選んだままつまみを押すと、札だけが閉じ、裏のマスには何もしない")]
        public IEnumerator Closing_The_Cards_While_Choosing_A_Cell_Keeps_The_Selection()
        {
            var drawer = Object.FindAnyObjectByType<CardDrawer>();
            var icon = System.Array.Find(Object.FindObjectsByType<UnitBarIcon>(FindObjectsSortMode.None), i => i.name == "Unit Icon 1");
            yield return Click(icon.transform);
            var target = FirstPlaceableCell();
            yield return MouseAt(CellScreen(target), false);
            var deployment = _battle.Deployment;
            Assert.That((deployment.Phase, deployment.Cursor), Is.EqualTo((DeployPhase.ChoosingCell, target)));

            var rejects = 0;
            void Count(UnitySlotTower.Core.Audio.SoundId id) { if (id == UnitySlotTower.Core.Audio.SoundId.Reject) rejects++; }
            GameAudio.Requested += Count;
            try
            {
                yield return Click(drawer.TabButton.transform);
            }
            finally
            {
                GameAudio.Requested -= Count;
            }

            Assert.That(drawer.IsOpening, Is.False, "札が閉じない");
            Assert.That((deployment.Phase, deployment.Selected?.Id, deployment.Cursor, rejects),
                Is.EqualTo((DeployPhase.ChoosingCell, "sword", target, 0)), "つまみの裏のマスに触れた");

            yield return new WaitForSecondsRealtime(0.4f);
            yield return MouseAt(CellScreen(target), true);
            yield return MouseAt(CellScreen(target), false);
            Assert.That((deployment.Phase, deployment.Cursor), Is.EqualTo((DeployPhase.ChoosingFacing, target)), "閉じたあとに置けない");
        }

        [UnityTest]
        public IEnumerator Clicking_Near_The_Cell_While_Choosing_The_Facing_Returns_To_Choosing_A_Cell()
        {
            yield return Tap(Key.Digit1);
            var target = FirstPlaceableCell();
            yield return MoveCursorTo(target);
            yield return Tap(Key.Enter);

            var cellScreen = CellScreen(target);
            yield return MouseAt(cellScreen, false);
            yield return MouseAt(cellScreen, true);
            yield return MouseAt(cellScreen, false);

            Assert.That((_battle.Deployment.Phase, _battle.Field.Units.Count), Is.EqualTo((DeployPhase.ChoosingCell, 0)));
        }

        [UnityTest]
        public IEnumerator Keyboard_Upgrades_With_Shift_Digit_And_Retreats_With_Tab_And_X()
        {
            yield return Tap(Key.Digit1);
            yield return MoveCursorTo(FirstPlaceableCell());
            yield return Tap(Key.Enter);
            yield return Tap(Key.Enter);
            var placed = _battle.Field.Units[0];
            var afterSummon = _battle.Wallet.Coins;
            yield return Tap(Key.Tab);
            Assert.That(_input.SelectedUnit, Is.SameAs(placed), "Tab で配置中の味方を選ぶ");

            yield return Tap(Key.X);
            var refund = (int)System.Math.Floor(placed.Definition.Cost * 0.5);
            Assert.That((_battle.Field.Units.Count, _battle.Wallet.Coins - afterSummon, _input.SelectedUnit),
                Is.EqualTo((0, refund, (BattleUnit)null)), "X で撤退して返還する");

            // T617 で強化の費用を上げたので、強化の分を足す（操作の確認が目的）。
            _battle.Wallet.Add(_battle.Upgrades.NextCost("sword").Value);
            var coins = _battle.Wallet.Coins;
            yield return Tap(Key.LeftShift, Key.Digit1);
            Assert.That((_battle.Upgrades.Level("sword"), coins - _battle.Wallet.Coins),
                Is.EqualTo((2, _battle.Upgrades.Current("sword").Cost)), "Shift + 1 で強化する");
        }

        [UnityTest]
        public IEnumerator Mouse_Upgrades_Selects_And_Retreats_A_Unit_From_The_Bar()
        {
            yield return Tap(Key.Digit1);
            var target = FirstPlaceableCell();
            yield return MoveCursorTo(target);
            yield return Tap(Key.Enter);
            yield return Tap(Key.Enter);
            yield return MouseAt(CellScreen(target), false);
            yield return MouseAt(CellScreen(target), true);
            yield return MouseAt(CellScreen(target), false);
            Assert.That(_input.SelectedUnit, Is.SameAs(_battle.Field.Units[0]), "味方をクリックで選ぶ");
            yield return null;
            Assert.That(Object.FindAnyObjectByType<UnitDetailPanel>().IsShown, Is.True, "選んだ味方の詳細の板が出る（T384）");

            yield return Click(RetreatButton());
            Assert.That((_battle.Field.Units.Count, RetreatButton().gameObject.activeInHierarchy),
                Is.EqualTo((0, false)), "撤退ボタン（詳細の板）で撤退し、選びがなくなると板ごと隠す");

            _battle.Wallet.Add(_battle.Upgrades.NextCost("sword").Value);
            yield return Click(GameObject.Find("Upgrade Icon 1").transform);
            Assert.That(_battle.Upgrades.Level("sword"), Is.EqualTo(2), "強化アイコンで強化する");
        }

        [UnityTest]
        [Description("AC-025: 向きを選ぶ間は範囲が出て、置いた後は出ない。置いた味方をクリックするとその範囲だけが出て、もう一度押すと消える")]
        public IEnumerator Range_Shows_Only_While_Facing_Or_For_The_Clicked_Unit()
        {
            yield return Tap(Key.Digit1);
            var target = FirstPlaceableCell();
            yield return MoveCursorTo(target);
            yield return Tap(Key.Enter);
            var whileFacing = ShownRangeCells();
            yield return Tap(Key.Enter);
            var placed = _battle.Field.Units[0];
            var expected = 0;
            foreach (var cell in placed.RangeCells)
            {
                expected += _fieldView.Map.Contains(cell) ? 1 : 0;
            }

            var afterPlacing = ShownRangeCells();
            yield return MouseAt(CellScreen(target), false);
            yield return MouseAt(CellScreen(target), true);
            yield return MouseAt(CellScreen(target), false);
            var selected = ShownRangeCells();
            yield return MouseAt(CellScreen(target), true);
            yield return MouseAt(CellScreen(target), false);

            Assert.That((whileFacing > 0, afterPlacing, selected, ShownRangeCells(), _input.SelectedUnit),
                Is.EqualTo((true, 0, expected, 0, (BattleUnit)null)));
        }

        // 盤面に出ている範囲の印の数（UnitPlacementView の「Range Preview」。BattleActorsView はもう範囲を出さない）。
        private static int ShownRangeCells()
        {
            var count = 0;
            foreach (var marker in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                if (marker.name == "Range Preview")
                {
                    count++;
                }
            }

            return count;
        }

        [UnityTest]
        [Description("T612 (AC-111, FR-115): マスを選ぶ間は置けるマスが全部緑、カーソル下の置けるマスは別の色、置けないマスの上では色が増えない")]
        public IEnumerator Placeable_Cells_Show_Green_And_Cursor_Only_Over_Placeable_Cells()
        {
            yield return null;
            var beforeSelect = ShownMarkers("Placeable Cell").Count;
            yield return Tap(Key.Digit1);
            var deployment = _battle.Deployment;
            var map = _fieldView.Map;
            var expected = new System.Collections.Generic.List<Vector3>();
            var blocked = new GridPoint(-1, -1);
            for (var y = 0; y < map.Height; y++)
            {
                for (var x = 0; x < map.Width; x++)
                {
                    var cell = new GridPoint(x, y);
                    if (deployment.CanPlace(cell))
                    {
                        expected.Add(_fieldView.CellTopToWorld(cell));
                    }
                    else if (blocked.X < 0)
                    {
                        blocked = cell;
                    }
                }
            }

            Assert.That((expected.Count > 0, blocked.X >= 0), Is.EqualTo((true, true)), "置けるマスか置けないマスがない");

            yield return MoveCursorTo(FirstPlaceableCell());
            var plates = ShownMarkers("Placeable Cell");
            Assert.That(plates.Count, Is.EqualTo(expected.Count), "置けるマスの数と緑の板の数が合わない");
            foreach (var plate in plates)
            {
                var onPlaceable = expected.Exists(top => Mathf.Abs(top.x - plate.position.x) < 0.01f &&
                                                         Mathf.Abs(top.z - plate.position.z) < 0.01f);
                Assert.That(onPlaceable, Is.True, $"緑の板が置けないマスにある: {plate.position}");
            }

            var plateColor = MarkerColor(plates[0]);
            var cursors = ShownMarkers("Placement Cursor");
            Assert.That(cursors.Count, Is.EqualTo(1), "置けるマスの上でカーソルが出ない");
            var cursorColor = MarkerColor(cursors[0]);
            Assert.That((plateColor.g > plateColor.r && plateColor.g > plateColor.b, cursorColor != plateColor),
                Is.EqualTo((true, true)), $"板が緑でないか、カーソルが板と同じ色: 板 {plateColor} カーソル {cursorColor}");

            yield return MoveCursorTo(blocked);
            Assert.That((ShownMarkers("Placement Cursor").Count, ShownMarkers("Placeable Cell").Count),
                Is.EqualTo((0, expected.Count)), "置けないマスの上で色が増えた");

            yield return MoveCursorTo(FirstPlaceableCell());
            yield return Tap(Key.Enter);
            var whileFacing = ShownMarkers("Placeable Cell").Count;
            yield return Tap(Key.Escape);
            yield return Tap(Key.Escape);

            Assert.That((beforeSelect, whileFacing, ShownMarkers("Placeable Cell").Count), Is.EqualTo((0, 0, 0)),
                "札を選ぶ前・向きを選ぶ間・取り消した後に緑の板が残る");
        }

        private static System.Collections.Generic.List<Transform> ShownMarkers(string markerName)
        {
            var found = new System.Collections.Generic.List<Transform>();
            foreach (var marker in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                if (marker.name == markerName)
                {
                    found.Add(marker);
                }
            }

            return found;
        }

        private static Color MarkerColor(Transform marker)
        {
            var block = new MaterialPropertyBlock();
            marker.GetComponent<Renderer>().GetPropertyBlock(block);
            return block.GetColor("_BaseColor");
        }

        [UnityTest]
        [Description("FR-019, plan 17.2: 準備フェーズがないので操作バーに ▶ とウェーブ n/2 はない")]
        public IEnumerator Bar_Has_No_Start_Button_Or_Wave_Count()
        {
            yield return null;
            var bar = Object.FindAnyObjectByType<OperationBarStatus>().transform;

            Assert.That((bar.Find("Start Button") == null, bar.Find("Wave") == null, bar.Find("Wave Icon") == null),
                Is.EqualTo((true, true, true)));
        }

        [UnityTest]
        [Description("2026-12-03 案 A: 札の強化ボタンはお金が足りれば Ready（金色・矢印が揺れる）、足りなければ Short（値段が出たまま）、最大で Max（星、値段を消す）")]
        public IEnumerator Upgrade_Button_Shows_Ready_Short_And_Max()
        {
            var icon = GameObject.Find("Upgrade Icon 1").GetComponent<UnitUpgradeIcon>();
            var cost = GameObject.Find("Upgrade Icon 1").transform.Find("Cost").gameObject;
            var star = GameObject.Find("Upgrade Icon 1").transform.Find("Max Star").gameObject;
            var wallet = _battle.Wallet;

            wallet.TrySpend(wallet.Coins);
            yield return null;
            var poor = (icon.Shown, cost.activeSelf, star.activeSelf);

            wallet.Add(_battle.Upgrades.NextCost("sword").Value);
            yield return null;
            var ready = (icon.Shown, cost.activeSelf, star.activeSelf);

            for (var i = 0; i < 10 && _battle.Upgrades.NextCost("sword").HasValue; i++)
            {
                wallet.Add(_battle.Upgrades.NextCost("sword").Value);
                _battle.Upgrades.TryUpgrade("sword");
            }

            yield return null;
            var max = (icon.Shown, cost.activeSelf, star.activeSelf);

            Assert.That((poor, ready, max), Is.EqualTo((
                (UnitUpgradeIcon.Look.Short, true, false),
                (UnitUpgradeIcon.Look.Ready, true, false),
                (UnitUpgradeIcon.Look.Max, false, true))));
        }

        [UnityTest]
        [Description("spec 037 FR-006: 強化の面に乗せると次の段で伸びるものだけを「いま→次」で出し、買うとその場で次の中身に替わる。離すか最大で消える")]
        public IEnumerator Hovering_The_Upgrade_Shows_What_The_Next_Level_Raises()
        {
            yield return OpenCards();
            var preview = Object.FindAnyObjectByType<UnitUpgradePreview>();
            var content = preview.transform.Find("Content");
            Assert.That(content.gameObject.activeSelf, Is.False, "乗せる前から出ている");

            var sword = GameObject.Find("Upgrade Icon 1").transform;
            _battle.Wallet.Add(10000);
            yield return MouseAt(RectTransformUtility.WorldToScreenPoint(null, sword.position), false);
            Assert.That((preview.Shown, PreviewRow(content, "Attack"), PreviewRow(content, "Speed"), PreviewRow(content, "Hp"), PreviewRow(content, "Block")),
                Is.EqualTo((UpgradeGains.Attack | UpgradeGains.Speed | UpgradeGains.Hp, "1>2", "2>2.5", "20>28", "")));

            yield return Click(sword);
            Assert.That((_battle.Upgrades.Level("sword"), preview.Shown, PreviewRow(content, "Block"), PreviewRow(content, "Speed")),
                Is.EqualTo((2, UpgradeGains.Attack | UpgradeGains.Block | UpgradeGains.Hp, "2>3", "")), "買ったあとに次の段の中身へ替わらない");

            yield return MouseAt(RectTransformUtility.WorldToScreenPoint(null, GameObject.Find("Upgrade Icon 4").transform.position), false);
            Assert.That((preview.Shown, PreviewRow(content, "Buff")), Is.EqualTo((UpgradeGains.Buff | UpgradeGains.Hp, "×2>×2.5")), "隣の札へ移ったとき");

            while (_battle.Upgrades.NextCost("buffer").HasValue) _battle.Upgrades.GrantLevel("buffer");
            yield return null;
            Assert.That(content.gameObject.activeSelf, Is.False, "最大の段で出ている");

            yield return MouseAt(RectTransformUtility.WorldToScreenPoint(null, sword.position), false);
            Assert.That(content.gameObject.activeSelf, Is.True);
            yield return MouseAt(RectTransformUtility.WorldToScreenPoint(null, GameObject.Find("Unit Icon 1").transform.position), false);
            Assert.That((content.gameObject.activeSelf, preview.Shown), Is.EqualTo((false, UpgradeGains.None)), "離しても残っている");
        }

        // 板の1行を「いま>次」で読む。出ていなければ空。
        private static string PreviewRow(Transform content, string name)
        {
            var row = content.Find(name);
            return row.gameObject.activeInHierarchy ? Text(row, "Now") + ">" + Text(row, "Next") : "";
        }

        [UnityTest]
        public IEnumerator Bar_Shows_Cost_Life_Coins_And_Upgrade_Cost_As_Numbers()
        {
            yield return null;
            var status = Object.FindAnyObjectByType<OperationBarStatus>().transform;
            var icon = GameObject.Find("Unit Icon 3").transform;
            var upgrade = GameObject.Find("Upgrade Icon 3").transform;

            Assert.That(
                (Text(icon, "Cost"), Text(status, "Life"), Text(Object.FindAnyObjectByType<CardDrawer>().transform, "Tab/Coins"), Text(upgrade, "Cost")),
                Is.EqualTo(("¥" + _battle.Units.Get("archer").Cost, _battle.Field.Life.ToString(),
                    "¥" + _battle.Wallet.Coins, _battle.Upgrades.NextCost("archer").ToString())));
        }

        [UnityTest]
        [Description("spec 032 AC-003: 札は units.csv の値段の順。足りない札は光らず、青い棒が 所持金÷値段 の長さになる。足りると光る")]
        public IEnumerator Cards_Are_In_Price_Order_And_Show_How_Close_The_Money_Is()
        {
            var units = _battle.Units.All;
            for (var i = 1; i < units.Count; i++) Assert.That(units[i].Cost, Is.GreaterThan(units[i - 1].Cost), "札が値段の順でない");
            Assert.That(_battle.Wallet.TrySpend(_battle.Wallet.Coins - 75), Is.True);
            yield return null;
            var card = GameObject.Find("Unit Icon 4").GetComponent<UnitBarIcon>();
            Assert.That((card.IsLit, card.AffordRatio), Is.EqualTo((false, 0.5f)), "足りない札の見た目");
            _battle.Wallet.Add(75);
            yield return null;
            Assert.That((card.IsLit, card.AffordRatio), Is.EqualTo((true, 1f)), "足りた札の見た目");
        }

        [UnityTest]
        [Description("AC-053: 詳細の板にブロック数が出る（札からは 2026-12-03 に外した）。向き選びの間はブロック数の印を出さない（2026-11-27）。スキルのゲージと絵はない（AC-112）")]
        public IEnumerator Block_Count_Shows_In_Detail_Not_On_Cards()
        {
            var block = _battle.Units.Get("sword").Block.ToString();
            Assert.That((GameObject.Find("Card Frame 1").transform.Find("Block"), GameObject.Find("Card Frame 3").transform.Find("Block")),
                Is.EqualTo(((Transform)null, (Transform)null)), "札にブロック数が残っている");
            Assert.That(GameObject.Find("Skill Gauge 1"), Is.Null, "スキルゲージが残っている");
            Assert.That(GameObject.Find("Placement Block"), Is.Null, "向き選びのブロック数の印が残っている");

            yield return Tap(Key.Digit1);
            var target = FirstPlaceableCell();
            yield return MoveCursorTo(target);
            yield return Tap(Key.Enter);
            yield return Tap(Key.Enter);
            yield return null;

            yield return MouseAt(CellScreen(target), false);
            yield return MouseAt(CellScreen(target), true);
            yield return MouseAt(CellScreen(target), false);
            yield return null;
            var detail = Object.FindAnyObjectByType<UnitDetailPanel>();
            Assert.That((detail.IsShown, Text(detail.transform, "Content/Block/Icon/Value"), detail.transform.Find("Content/Skill")),
                Is.EqualTo((true, block, (Transform)null)), "配置済みの味方を押すと詳細にブロック数が出て、スキルの枠はない");
        }

        [UnityTest]
        [Description("2026-11-27: 向きを選ぶ間だけマスの右上に × が出て、押すと置かずに配置をやめる（味方の選びも外れる）")]
        public IEnumerator Cancel_Button_Shows_While_Choosing_Facing_And_Stops_Placement()
        {
            var cancel = Object.FindAnyObjectByType<PlacementCancelButton>();
            var coins = _battle.Wallet.Coins;
            yield return Tap(Key.Digit1);
            var target = FirstPlaceableCell();
            yield return MoveCursorTo(target);
            Assert.That(cancel.IsShown, Is.False, "マスを選んでいる間は出さない");
            yield return Tap(Key.Enter);
            yield return null;
            Assert.That(cancel.IsShown, Is.True, "向きを選ぶ間に × が出る");
            var screen = RectTransformUtility.WorldToScreenPoint(null, cancel.Button.transform.position);
            var cell = CellScreen(target);
            Assert.That((screen.x > cell.x, screen.y > cell.y), Is.EqualTo((true, true)), "× がマスの右上にない");

            yield return Click(cancel.Button.transform);
            yield return null;
            Assert.That((_battle.Deployment.Phase, _battle.Deployment.Selected, _battle.Field.Units.Count, _battle.Wallet.Coins),
                Is.EqualTo((DeployPhase.Idle, (UnitDefinition)null, 0, coins)), "× で置かずに選びが外れ、お金も減らない");
            Assert.That(cancel.IsShown, Is.False, "やめたら消える");
        }

        [UnityTest]
        [Description("T355:戦闘中に召喚すると待ち時間の残り秒数がアイコンに出て、待ち時間中に押すと選ばれずに赤く光る")]
        public IEnumerator Cooldown_Shows_Seconds_And_Clicking_During_It_Flashes_Instead_Of_Selecting()
        {
            var icon = GameObject.Find("Unit Icon 1").GetComponent<UnitBarIcon>();
            Assert.That(icon.CooldownText.enabled, Is.False, "召喚する前に待ち時間の数字が出ている");

            yield return PlaceFirst(_ => { });
            yield return null;
            var cooldown = _battle.Units.Get("sword").Cooldown;
            var remaining = _battle.Summoner.CooldownRemaining("sword");
            Assert.That((icon.CooldownText.enabled, icon.CooldownText.text),
                Is.EqualTo((true, ((int)System.Math.Ceiling(remaining)).ToString())), "待ち時間の秒数が出ない");
            Assert.That(remaining, Is.GreaterThan(cooldown - 1d), "待ち時間が始まっていない");

            yield return Click(icon.transform);
            Assert.That((_battle.Deployment.Phase, icon.IsShowingReject), Is.EqualTo((DeployPhase.Idle, true)),
                "待ち時間中に押して選べたか、光らない");
        }

        [UnityTest]
        [Description("T617 (FR-108): ステージ1の無料の召喚は game_config.csv で0なので、最初から札は units.csv の費用（開始時の所持金100は RunControllerTests で見る）")]
        public IEnumerator Cards_Show_Their_Cost_From_The_Start_Of_Stage_One()
        {
            yield return null;
            Assert.That(_battle.Summoner.FreeSummons, Is.Zero, "ステージ1の開始時に無料の召喚が残っている");
            var icons = Object.FindObjectsByType<UnitBarIcon>(FindObjectsSortMode.None);
            Assert.That(icons.Length, Is.EqualTo(_battle.Units.All.Count), "札の数が職の数と合わない");
            foreach (var icon in icons)
            {
                Assert.That(icon.CostText.text, Is.EqualTo($"¥{_battle.Units.All[icon.Slot].Cost}"),
                    $"{icon.name} が開始時に units.csv の費用でない");
            }
        }

        /// <summary>
        /// どのテストも所持金を 002 より前の初期の所持金（250）にしてから始める（SetUp で呼ぶ）。
        /// T617 からステージ1の開始時は所持金100・無料の召喚なしで、タンク（130）を置けないため。
        /// </summary>
        private void FundTo250()
        {
            Assert.That(_battle.Summoner.FreeSummons, Is.Zero, "ステージ1に無料の召喚が残っている");
            _battle.Wallet.Add(250 - _battle.Wallet.Coins);
        }

        private IEnumerator PlaceFirst(System.Action<BattleUnit> placed)
        {
            yield return Tap(Key.Digit1);
            yield return MoveCursorTo(FirstPlaceableCell());
            yield return Tap(Key.Enter);
            yield return Tap(Key.Enter);
            Assert.That(_battle.Field.Units.Count, Is.EqualTo(1), "1枚目の札の味方を置けない");
            placed(_battle.Field.Units[0]);
        }

        private static string Text(Transform parent, string child) =>
            parent.Find(child).GetComponent<TMPro.TMP_Text>().text;

        // spec 021: 札は開閉式。札の中を押す前に、つまみをクリックして開く（変更2 D-08）。
        private IEnumerator OpenCards()
        {
            var drawer = Object.FindAnyObjectByType<CardDrawer>();
            if (drawer == null || drawer.IsOpen)
            {
                yield break;
            }

            var tab = RectTransformUtility.WorldToScreenPoint(null, drawer.transform.Find("Tab").position);
            yield return MouseAt(tab, false);
            yield return MouseAt(tab, true);
            yield return MouseAt(tab, false);
            var until = Time.realtimeSinceStartup + 2f;
            while (!drawer.IsOpen && Time.realtimeSinceStartup < until)
            {
                yield return null;
            }

            Assert.That(drawer.IsOpen, Is.True, "つまみをクリックしても札が開かない");
        }

        private IEnumerator Click(Transform target)
        {
            if (target.GetComponentInParent<CardDrawer>() != null)
            {
                yield return OpenCards();
            }

            var screen = RectTransformUtility.WorldToScreenPoint(null, target.position);
            yield return MouseAt(screen, false);
            yield return MouseAt(screen, true);
            yield return MouseAt(screen, false);
        }

        private GridPoint FirstPlaceableCell()
        {
            var map = _fieldView.Map;
            for (var y = 0; y < map.Height; y++)
            {
                for (var x = 0; x < map.Width; x++)
                {
                    if (UnitPlacement.CanPlace(map, new GridPoint(x, y), _battle.Units.Get("tank")))
                    {
                        return new GridPoint(x, y);
                    }
                }
            }

            Assert.Fail("置けるマスがない");
            return default;
        }

        private Vector2 CellScreen(GridPoint cell) => _camera.WorldToScreenPoint(_fieldView.CellTopToWorld(cell));

        private IEnumerator MoveCursorTo(GridPoint target)
        {
            var deployment = _battle.Deployment;
            while (deployment.Cursor.X != target.X)
            {
                yield return Tap(deployment.Cursor.X < target.X ? Key.RightArrow : Key.LeftArrow);
            }

            while (deployment.Cursor.Y != target.Y)
            {
                yield return Tap(deployment.Cursor.Y < target.Y ? Key.DownArrow : Key.UpArrow);
            }
        }

        private IEnumerator Tap(params Key[] keys)
        {
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(keys));
            yield return null;
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            yield return null;
        }

        private IEnumerator MouseAt(Vector2 position, bool pressed)
        {
            var state = new MouseState { position = position };
            if (pressed)
            {
                state = state.WithButton(MouseButton.Left);
            }

            InputSystem.QueueStateEvent(_mouse, state);
            yield return null;
            yield return null;
        }

        // 撤退ボタンは T384 から選んだ味方の詳細の板の中。
        private static Transform RetreatButton() =>
            Object.FindAnyObjectByType<UnitDetailPanel>().transform.Find("Content/Retreat Button");
    }
}
