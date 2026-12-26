using System;
using System.Collections.Generic;
using UnityEngine;
using UnitySlotTower.Core.Battle;
using UnitySlotTower.Core.Data;

namespace UnitySlotTower.Battle
{
    /// <summary>
    /// 上部の戦闘フィールドの仮表示（T201、plan 2・7章）。マップ CSV のマスを 1 単位の箱で並べ、経路を線で示す。
    /// グリッドの中心をこのオブジェクトの原点に置き、CSV の上の行ほど奥（+z）にする。
    /// マップは id（maps/&lt;id&gt;.csv）で読み（<see cref="LoadMap"/>）、戦闘マスごとに <see cref="Show"/> で表示を差し替える。
    /// </summary>
    public sealed class BattleFieldView : MonoBehaviour
    {
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        [Header("Tables")]
        [Tooltip("戦闘マップ（maps/*.csv）。名前がマップ id。最初のマップを起動時に表示する。")]
        [SerializeField] private TextAsset[] mapTables;
        [SerializeField] private TextAsset pathsTable;

        [Header("View")]
        [Tooltip("マップ全体が収まるよう、マップを表示するたびに置き直すカメラ（D-71）。未設定なら動かさない。")]
        [SerializeField] private Camera battleCamera;
        [Tooltip("マスや道の箱に使う URP のマテリアル（Greybox.mat）。URP の既定マテリアルは Editor 専用で、未設定だとプレイヤーでマゼンタになる。")]
        [SerializeField] private Material primitiveMaterial;
        [SerializeField] private float groundHeight = 0.1f;
        [SerializeField] private float highGroundHeight = 0.5f;
        [SerializeField] private float airPathHeight = 1.2f;
        [SerializeField] private Color groundColor = new Color(0.55f, 0.58f, 0.52f);
        [SerializeField] private Color highGroundColor = new Color(0.45f, 0.5f, 0.68f);
        [SerializeField] private Color blockedColor = new Color(0.18f, 0.18f, 0.2f);
        [SerializeField] private Color spawnColor = new Color(0.85f, 0.25f, 0.2f);
        [SerializeField] private Color goalColor = new Color(0.2f, 0.55f, 0.95f);
        [SerializeField] private Color groundPathColor = new Color(1f, 0.82f, 0.2f);
        [SerializeField] private Color airPathColor = new Color(0.4f, 0.95f, 1f);

        // T502: マスの見た目のモデル（1マス＝1×1）。空なら色付きの立方体で描く。立方体はクリック判定のため残す。
        [Header("Tile models (T502)")]
        [SerializeField] private GameObject groundModel;
        [SerializeField] private GameObject highGroundModel;
        [SerializeField] private GameObject spawnModel;
        [SerializeField] private GameObject goalModel;
        [SerializeField] private GameObject[] blockedModels;
        [Tooltip("本拠地のマスの上に下から順に積む。")]
        [SerializeField] private GameObject[] baseTowerModels;
        [SerializeField] private float baseTowerScale = 0.6f;
        [Tooltip("モデルの土台の厚み。これより上は飾り（木・岩）として扱う。")]
        [SerializeField] private float modelBaseHeight = 0.2f;
        // モデルはマスの隙間がなく区切りが見えないので、置けるマス（地上・高台）の上面に格子線を引く（仮の見た目）。
        [SerializeField] private Color gridColor = new Color(0.12f, 0.1f, 0.08f);
        [SerializeField] private float gridLineWidth = 0.03f;

        // spec 022: 舞台ごとの見た目。Show に渡す theme の値で選び、なければ上の既定値で描く。
        [Header("Stage looks (spec 022)")]
        [SerializeField] private StageLook[] looks;
        [Tooltip("マップの外に飾りを置く範囲の上限（マップの縁からのマス数）。")]
        [SerializeField] private int outerReach = 8;

        private StageLook _look;
        private Transform _outerRoot;
        private Color? _defaultBackground;

        private MaterialPropertyBlock _block;
        private CsvTable _paths;
        private Transform _tilesRoot;
        private Transform _modelsRoot;
        private Mesh _gridMesh;
        private Mesh _edgeMesh;
        private Transform _pathsRoot;
        private Transform _markersRoot;
        private Battlefield _observed;
        private sealed class PathLine
        {
            public Transform Root;
            public Vector3[] Points;
            public Quaternion[] Headings;
            public Transform[] Arrows;
            // 矢印1つにつき腕2本。
            public Renderer[] Arms;
            public Color Color;
            public Transform[] Shadows;
            public float Offset;
            public float Remaining;
            public double LastSpawn = double.NegativeInfinity;
            // ボスの登場で赤く塗ったまま（spec 034）。
            public bool Red;
        }

        private readonly Dictionary<string, PathLine> _lines = new Dictionary<string, PathLine>();
        private double _battleTime;
        internal bool ShowingAllPaths { get; private set; }

        private sealed class Marker
        {
            public Renderer[] Parts;
            public float Until;
            public Color Normal;
            // spec 022: モデルの本拠地は光っていない間はマテリアルの色のまま（色の上書きを外す）。
            public bool KeepMaterials;
            public bool Painted;
        }
        private readonly System.Collections.Generic.Dictionary<GridPoint, Marker> _exits =
            new System.Collections.Generic.Dictionary<GridPoint, Marker>();
        private readonly System.Collections.Generic.Dictionary<GridPoint, Marker> _bases =
            new System.Collections.Generic.Dictionary<GridPoint, Marker>();

        public bool HasExitMarker(GridPoint cell) => _exits.ContainsKey(cell);
        public bool IsExitFlashing(GridPoint cell) => _exits.TryGetValue(cell, out var m) && m.Until > Time.unscaledTime;
        public bool IsBaseFlashing(GridPoint cell) => _bases.TryGetValue(cell, out var m) && m.Until > Time.unscaledTime;

        public void Observe(Battlefield field)
        {
            if (_observed != null)
            {
                _observed.EnemySpawned -= OnSpawn;
                _observed.BaseReached -= OnArrival;
            }
            _observed = field;
            ResetPathCues();
            if (field != null)
            {
                field.EnemySpawned += OnSpawn;
                field.BaseReached += OnArrival;
            }
            foreach (var marker in _exits.Values) marker.Until = 0f;
            foreach (var marker in _bases.Values) marker.Until = 0f;
        }

        private void OnDestroy()
        {
            if (_gridMesh != null) Destroy(_gridMesh);
            if (_edgeMesh != null) Destroy(_edgeMesh);
            _lines.Clear();
            Observe(null);
        }

        private void OnSpawn(MapPath path)
        {
            var cell = path.Cells[0];
            if (ShowingAllPaths) EndAllPaths();
            if (_lines.TryGetValue(path.Id, out var line))
            {
                if (_battleTime - line.LastSpawn >= BattlePresentationTiming.PathCueGap)
                    ShowPath(path.Id, BattlePresentationTiming.PathCue);
                line.LastSpawn = _battleTime;
            }
            if (_exits.TryGetValue(cell, out var marker)) marker.Until = Time.unscaledTime + BattlePresentationTiming.ExitFlash;
        }
        private void OnArrival(GridPoint cell)
        {
            if (_bases.TryGetValue(cell, out var marker)) marker.Until = Time.unscaledTime + BattlePresentationTiming.BaseFlash;
        }

        private void LateUpdate()
        {
            var delta = Time.deltaTime;
            _battleTime += delta;
            foreach (var line in _lines.Values)
            {
                if (!line.Root.gameObject.activeSelf || delta <= 0f) continue;
                line.Remaining -= delta;
                if (line.Remaining <= -BattlePresentationTiming.PathCueFade)
                {
                    line.Root.gameObject.SetActive(false);
                    continue;
                }
                line.Offset = Mathf.Repeat(line.Offset + delta * 1.5f, line.Headings.Length);
                PositionArrows(line);
                if (line.Remaining < 0f)
                    ScaleLine(line, 1f + line.Remaining / BattlePresentationTiming.PathCueFade);
            }
            foreach (var marker in _exits.Values) PaintMarker(marker, Color.white);
            foreach (var marker in _bases.Values) PaintMarker(marker, UnitySlotTower.Ui.UiStyle.Danger);
        }

        private void PaintMarker(Marker marker, Color flash)
        {
            var flashing = marker.Until > Time.unscaledTime;
            if (marker.KeepMaterials && !flashing)
            {
                if (!marker.Painted) return;
                for (var i = 0; i < marker.Parts.Length; i++) marker.Parts[i].SetPropertyBlock(null);
                marker.Painted = false;
                return;
            }

            _block.SetColor(BaseColor, flashing ? flash : marker.Normal);
            for (var i = 0; i < marker.Parts.Length; i++) marker.Parts[i].SetPropertyBlock(_block);
            marker.Painted = true;
        }

        public BattleMap Map { get; private set; }

        /// <summary>マスの中心（地面の高さ 0）のワールド座標。</summary>
        public Vector3 CellToWorld(GridPoint point) => transform.TransformPoint(CellToLocal(point));

        /// <summary>マスの箱の上面の中心（カーソルや味方を置く高さ）のワールド座標。</summary>
        public Vector3 CellTopToWorld(GridPoint point) =>
            transform.TransformPoint(CellToLocal(point) + Vector3.up * (TileHeight(Map.TileAt(point)) - groundHeight));

        /// <summary>
        /// 敵の位置（マス単位の連続値。マス (x, y) の中心が (x, y)）のワールド座標。地上は地面の上面、空中は空中経路の高さ。
        /// </summary>
        public Vector3 PositionToWorld(double x, double y, bool air) =>
            transform.TransformPoint(new Vector3((float)x - (Map.Width - 1) * 0.5f, air ? airPathHeight : 0f,
                ((Map.Height - 1) * 0.5f - (float)y) * CellDepth));

        /// <summary>マスの奥行き（横幅 1 に対するローカルの z の長さ、spec 021 変更3 D-11）。</summary>
        public static float CellDepth => BattleCameraFit.CellDepth;

        /// <summary>ワールド座標の真下（フィールドの水平面上）のマス。マップ外なら false。</summary>
        public bool TryGetCell(Vector3 world, out GridPoint cell)
        {
            var local = transform.InverseTransformPoint(world);
            cell = new GridPoint(Mathf.RoundToInt(local.x + (Map.Width - 1) * 0.5f),
                Mathf.RoundToInt((Map.Height - 1) * 0.5f - local.z / CellDepth));
            return Map.Contains(cell);
        }

        private void Awake()
        {
            try
            {
                if (pathsTable == null)
                {
                    throw new InvalidOperationException("経路の表が設定されていない");
                }

                _paths = CsvParser.Parse(BattleMap.PathsFileName, pathsTable.text);
                _block = new MaterialPropertyBlock();
                if (mapTables == null || mapTables.Length == 0 || mapTables[0] == null)
                {
                    throw new InvalidOperationException("マップの表が設定されていない");
                }

                Show(LoadMap(mapTables[0].name));
            }
            catch (Exception e)
            {
                Debug.LogException(e, this);
                enabled = false;
            }
        }

        /// <summary>マップ id（maps/&lt;id&gt;.csv のファイル名）のマップを読む。表示は変えない。</summary>
        public BattleMap LoadMap(string id)
        {
            foreach (var table in mapTables)
            {
                if (table != null && table.name == id)
                {
                    return BattleMap.Load(id, table.text, _paths);
                }
            }

            throw new InvalidOperationException($"マップ '{id}' の表が設定されていない");
        }

        /// <summary>今の舞台の見た目（spec 022）。なければ null（既定の立方体）。</summary>
        public StageLook Look => _look;

        /// <summary>マップの表示を作り直す（ステージの切り替え）。theme は stages.csv の舞台（spec 022）で、合う見た目がなければ既定の見た目。</summary>
        public void Show(BattleMap map, string theme = null)
        {
            ResetPathCues();
            var look = FindLook(theme);
            if (map == Map && look == _look)
            {
                return;
            }

            if (_outerRoot != null) Destroy(_outerRoot.gameObject);
            Map = map;
            _look = look;
            _collapsed = false;
            BuildInside();
            FitCamera();
            BuildRoads();
            BuildOuter();
        }

        private bool _collapsed;

        /// <summary>同じマップのマスが崩れて変わったとき（spec 031 FR-001）、マス・経路・印だけを作り直す。カメラとマップの外はそのまま。</summary>
        public void Rebuild()
        {
            ResetPathCues();
            _collapsed = true;
            BuildInside();
            BuildRoads();
        }

        private void BuildInside()
        {
            if (_tilesRoot != null)
            {
                Destroy(_tilesRoot.gameObject);
                Destroy(_modelsRoot.gameObject);
                Destroy(_pathsRoot.gameObject);
                Destroy(_markersRoot.gameObject);
            }

            _lines.Clear();
            _exits.Clear();
            _bases.Clear();
            BuildTiles();
            BuildPaths();
        }

        private Transform _roadsRoot;
        private readonly HashSet<GridPoint> _roadCells = new HashSet<GridPoint>();
        // 画面の端を過ぎてからさらに離す距離（画面の幅・高さに対する割合。敵の体と HP ゲージが隠れるまで）。
        private const float EntryMargin = 0.06f;
        private const int MaxRoadCells = 14;

        /// <summary>敵が入ってくる向き（出口のマスから見た画面の外の向き、ワールド）。最初の一歩の反対（spec 040 FR-005）。</summary>
        public Vector3 EntryDirection(MapPath path) => transform.TransformDirection(OutwardOf(path, out _));

        /// <summary>出口のマスの中心から、敵が映らなくなる所までの距離（マス）。</summary>
        public float EntryCells(MapPath path)
        {
            var outward = OutwardOf(path, out var step);
            var from = CellToLocal(path.Cells[0]) + Vector3.up * (path.IsAir ? airPathHeight : 0f);
            const float interval = 0.25f;
            for (var cells = 1f; cells < MaxRoadCells; cells += interval)
            {
                var view = battleCamera.WorldToViewportPoint(transform.TransformPoint(from + outward * (cells * step)));
                if (view.x < -EntryMargin || view.x > 1f + EntryMargin || view.y > 1f + EntryMargin || view.y < -EntryMargin) return cells;
            }

            return MaxRoadCells;
        }

        // 画面の外への向き（ローカル）と、その向きの1マスの長さ。
        private static Vector3 OutwardOf(MapPath path, out float step)
        {
            var x = path.Cells[0].X - path.Cells[1].X;
            var y = path.Cells[0].Y - path.Cells[1].Y;
            step = y != 0 ? CellDepth : 1f;
            return new Vector3(x, 0f, -y);
        }

        // 出口のマスから伸ばす道の元になる経路。同じ出口に地上と飛行があれば地上。
        private MapPath PathFrom(GridPoint spawn)
        {
            MapPath found = null;
            foreach (var path in Map.Paths)
            {
                if (path.Cells[0].Equals(spawn) && (found == null || (found.IsAir && !path.IsAir))) found = path;
            }

            return found;
        }

        /// <summary>spec 040 FR-004: 出口の先に、映らなくなる所まで道の床を伸ばす。両脇は出口と同じ赤の細い線。</summary>
        private void BuildRoads()
        {
            if (_roadsRoot != null) Destroy(_roadsRoot.gameObject);
            _roadsRoot = new GameObject("Entry Roads").transform;
            _roadsRoot.SetParent(transform, false);
            _roadCells.Clear();
            if (battleCamera == null) return;
            foreach (var spawn in _exits.Keys)
            {
                var path = PathFrom(spawn);
                if (path == null) continue;
                var dx = path.Cells[0].X - path.Cells[1].X;
                var dy = path.Cells[0].Y - path.Cells[1].Y;
                var length = Mathf.CeilToInt(EntryCells(path)) + 1;
                for (var i = 1; i <= length; i++)
                {
                    var point = new GridPoint(spawn.X + dx * i, spawn.Y + dy * i);
                    if (Map.Contains(point) || !_roadCells.Add(point)) continue;
                    var floor = CreateCube($"Road {point.X},{point.Y}", _roadsRoot, VariedTileColor(MapTile.Ground, point), false);
                    floor.localScale = new Vector3(dx != 0 ? 1f : 0.94f, groundHeight, dx != 0 ? CellDepth - 0.06f : CellDepth);
                    floor.localPosition = CellToLocal(point) + Vector3.down * (groundHeight * 0.5f);
                    var material = TileMaterial(MapTile.Ground);
                    if (material != null) floor.GetComponent<Renderer>().sharedMaterial = material;
                    for (var side = -1; side <= 1; side += 2)
                    {
                        var edge = CreateCube("Road Edge", _roadsRoot, UnitySlotTower.Ui.UiStyle.Danger * 0.7f, false);
                        edge.localScale = dx != 0 ? new Vector3(1f, 0.02f, 0.04f) : new Vector3(0.04f, 0.02f, CellDepth);
                        edge.localPosition = CellToLocal(point) + new Vector3(dx != 0 ? 0f : side * 0.46f, 0.01f,
                            dx != 0 ? side * (0.5f * CellDepth - 0.04f) : 0f);
                    }
                }
            }
        }

        private StageCollapseEffect _collapse;

        /// <summary>見せ場の後に建物が崩れる演出（spec 031 FR-002）。</summary>
        public StageCollapseEffect Collapse => _collapse != null ? _collapse : _collapse = StageCollapseEffect.Create(this);

        /// <summary>戦闘カメラ（演出の揺れ）。</summary>
        public Camera BattleCamera => battleCamera;

        private StageLook FindLook(string theme)
        {
            if (string.IsNullOrEmpty(theme) || looks == null) return null;
            foreach (var look in looks)
            {
                if (look != null && look.themeId == theme) return look;
            }
            return null;
        }

        private GameObject GroundModel => _look != null ? _look.groundModel : groundModel;
        private GameObject HighGroundModel => _look != null ? _look.highGroundModel : highGroundModel;
        private GameObject SpawnModel => _look != null ? _look.spawnModel : spawnModel;
        private GameObject GoalModel => _look != null ? _look.goalModel : goalModel;
        private GameObject[] BlockedModels => _look != null ? _look.blockedModels : blockedModels;
        private GameObject[] BaseTowerModels => _look != null ? _look.baseTowerModels : baseTowerModels;
        private float ModelBaseHeight => _look != null ? _look.modelBaseHeight : modelBaseHeight;
        private Color GridColor => _look != null ? _look.gridColor : gridColor;
        // spec 022 D-07 の後: マスごとに色を少し揺らし、同じ板が並ぶ単調さを崩す。
        private Color VariedTileColor(MapTile tile, GridPoint point)
        {
            var color = TileColor(tile);
            if (_look == null || _look.tileTintVariation <= 0f || (tile != MapTile.Ground && tile != MapTile.HighGround)) return color;
            var t = (PiecePacker.Hash(point.X, point.Y) % 1000) / 999f * 2f - 1f;
            var factor = 1f + t * _look.tileTintVariation;
            return new Color(color.r * factor, color.g * factor, color.b * factor, color.a);
        }

        private bool HasBlockedPieces => _look != null && _look.blockedPieces != null && _look.blockedPieces.Length > 0;

        // spec 022: 舞台のマスの立方体のマテリアル（色は TileColor を掛ける）。なければ既定のマテリアル。
        private Material TileMaterial(MapTile tile)
        {
            if (_look == null) return null;
            switch (tile)
            {
                case MapTile.HighGround:
                    return _look.highGroundMaterial;
                case MapTile.Blocked:
                    return _look.blockedMaterial;
                case MapTile.Ground:
                    return _look.groundMaterial;
                default:
                    return null;
            }
        }

        /// <summary>
        /// D-06・D-07: カメラに映るマップの外を埋める。マップより暗い地面を1枚敷き、奥（画面の上）の2マス目より先は
        /// 大きな物（崩れたビルの並びなど）で詰め、縁のすぐ外・横・手前には低い物をまばらに置く。位置で選ぶので同じマップは毎回同じ見た目。
        /// </summary>
        private void BuildOuter()
        {
            _outerRoot = new GameObject("Outer").transform;
            _outerRoot.SetParent(transform, false);
            if (battleCamera != null)
            {
                if (_defaultBackground == null) _defaultBackground = battleCamera.backgroundColor;
                battleCamera.backgroundColor = _look != null ? _look.backgroundColor : _defaultBackground.Value;
            }

            if (_look == null || battleCamera == null) return;
            if (!VisibleCells(out var minX, out var minY, out var maxX, out var maxY)) return;
            minY -= Mathf.Max(0, _look.cityExtraRows);

            if (_look.outerGroundMaterial != null)
            {
                // マスの立方体の下端（-groundHeight）より少し下。マスの隙間からもこの暗い地面が見える。
                var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
                ground.name = "Outer Ground";
                Destroy(ground.GetComponent<Collider>());
                ground.transform.SetParent(_outerRoot, false);
                var a = CellToLocal(new GridPoint(minX, minY));
                var b = CellToLocal(new GridPoint(maxX, maxY));
                ground.transform.localScale = new Vector3(Mathf.Abs(b.x - a.x) + 1f, 0.1f, Mathf.Abs(b.z - a.z) + CellDepth);
                ground.transform.localPosition = new Vector3((a.x + b.x) * 0.5f, OuterGroundTop - 0.05f, (a.z + b.z) * 0.5f);
                var groundRenderer = ground.GetComponent<Renderer>();
                groundRenderer.sharedMaterial = _look.outerGroundMaterial;
                groundRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            // spec 031 FR-007: マップの外が下にある舞台（屋上）は、マップの下をビルの壁で埋める。
            if (_look.outerDrop > 0f && _look.buildingMaterial != null)
            {
                var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
                body.name = "Building Body";
                Destroy(body.GetComponent<Collider>());
                body.transform.SetParent(_outerRoot, false);
                body.transform.localScale = new Vector3(Map.Width + 0.3f, _look.outerDrop, Map.Height * CellDepth + 0.3f);
                body.transform.localPosition = new Vector3(0f, -groundHeight - 0.01f - _look.outerDrop * 0.5f, 0f);
                body.GetComponent<Renderer>().sharedMaterial = _look.buildingMaterial;
            }

            // D-07 の後: マップのすぐ周り（outerNearDepth マス）は低い物の塊をまばらに、横と手前はその外の1マスがマップを囲む道路、
            // さらに外は通りで区切った街区に建物を並べる。奥は映る地面の先まで並べ、高い建物が奥からのぞいて街が広がって見えるようにする。
            var city = new List<GridPoint>();
            var near = new List<GridPoint>();
            var depth = Mathf.Max(1, _look.outerNearDepth);
            var blockX = Mathf.Max(2, _look.cityBlockX);
            var blockZ = Mathf.Max(2, _look.cityBlockZ);
            var props = _look.streetProps;
            var irregular = _look.cityIrregular;
            for (var y = minY; y <= maxY; y++)
            {
                for (var x = minX; x <= maxX; x++)
                {
                    if (x >= 0 && x < Map.Width && y >= 0 && y < Map.Height) continue;
                    // 出口の先の道には何も置かない（spec 040 FR-004）。
                    if (_roadCells.Contains(new GridPoint(x, y))) continue;
                    var dx = x < 0 ? -x : x >= Map.Width ? x - (Map.Width - 1) : 0;
                    var dy = y < 0 ? -y : y >= Map.Height ? y - (Map.Height - 1) : 0;
                    var d = Mathf.Max(dx, dy);
                    if (d <= depth)
                    {
                        near.Add(new GridPoint(x, y));
                        continue;
                    }

                    // 横と手前はマップを囲む道路。奥は道路を挟まずに建物から始め（映る範囲が狭いので）、blockZ 行ごとに横の通り。
                    // cityIrregular: 奥の縦の通りを横の通りで区切った帯ごとにずらし、奥の通りをところどころ建物で途切れさせる。
                    var shift = 0;
                    var band = y < 0 ? FloorDiv(-y - (depth + 1), blockZ) : 0;
                    if (irregular > 0f && y < 0) shift = PiecePacker.Hash(band + MapSeed, 17) % blockX;
                    var street = (d == depth + 1 && y >= 0)
                                 || (y < 0 && Mod(-y - (depth + 1), blockZ) == blockZ - 1)
                                 || Mod(x + depth + 1 + shift, blockX) == 0;
                    if (street && irregular > 0f && y < 0 && d > depth + 1
                        && (PiecePacker.Hash(x + 3 + MapSeed, y * 5 + 1) % 1000) / 1000f < irregular * 0.4f)
                    {
                        street = false;
                    }
                    if (!street)
                    {
                        city.Add(new GridPoint(x, y));
                        continue;
                    }

                    if (props == null || props.Length == 0) continue;
                    var hash = PiecePacker.Hash(x - 11 + MapSeed, y + 5);
                    if ((hash % 1000) / 1000f >= _look.streetPropChance) continue;
                    var prefab = props[(hash / 1000) % props.Length];
                    if (prefab != null) PlacePiece(prefab, new GridPoint(x, y), 1, 1, _outerRoot, $"Street {x},{y}", OuterGroundTop);
                }
            }

            PlacePieces(city, _look.outerFarPieces, _outerRoot, "City", OuterGroundTop, _look.cityKeep, irregular);
            // 縁の近くは塊ごとに残すか決める。残らなかった所は空き地になり、ステージの周りにあふれない。
            PlacePieces(near, _look.outerNearPieces, _outerRoot, "Outer Near", OuterGroundTop, _look.outerNearChance);
        }

        // マップごとに飾りの並びを変える値（マップ id から決まるので毎回同じ）。
        private int MapSeed
        {
            get
            {
                var seed = 0;
                foreach (var c in Map.Id) seed = unchecked(seed * 31 + c);
                return seed & 0xffff;
            }
        }

        private static int Mod(int value, int divisor) => ((value % divisor) + divisor) % divisor;

        private static int FloorDiv(int value, int divisor) => (value - Mod(value, divisor)) / divisor;

        /// <summary>D-07: 通れないマスのつながった所を、大きさの決まった飾りで埋める。ルックに飾りがなければ何もしない。</summary>
        private bool BuildBlockedPieces()
        {
            if (_look == null || _look.blockedPieces == null || _look.blockedPieces.Length == 0) return false;
            var cells = new List<GridPoint>();
            for (var y = 0; y < Map.Height; y++)
            {
                for (var x = 0; x < Map.Width; x++)
                {
                    if (Map.TileAt(new GridPoint(x, y)) == MapTile.Blocked) cells.Add(new GridPoint(x, y));
                }
            }

            var ruins = _look.collapsedBlockedPieces;
            PlacePieces(cells, _collapsed && ruins != null && ruins.Length > 0 ? ruins : _look.blockedPieces, _modelsRoot, "Blocked", 0f, 1f);
            return true;
        }

        private void PlacePieces(List<GridPoint> cells, StagePiece[] pieces, Transform parent, string label, float top, float keep,
            float jitter = 0f)
        {
            if (pieces == null || pieces.Length == 0 || cells.Count == 0) return;
            var sizes = new List<(int X, int Y)>(pieces.Length);
            foreach (var piece in pieces) sizes.Add(piece != null && piece.model != null ? (piece.size.x, piece.size.y) : (0, 0));
            foreach (var placement in PiecePacker.Pack(cells, sizes, MapSeed))
            {
                if (keep < 1f && (PiecePacker.Hash(placement.Origin.X + 7 + MapSeed, placement.Origin.Y - 3) % 1000) / 1000f >= keep) continue;
                var piece = pieces[placement.Piece];
                var model = PlacePiece(piece.model, placement.Origin, piece.size.x, piece.size.y, parent,
                    $"{label} {placement.Origin.X},{placement.Origin.Y}", top);
                if (jitter <= 0f) continue;
                // 向き・高さ・位置を少しずつ揺らして、碁盤の目に見えないようにする（マップの外の建物だけ）。
                var hash = PiecePacker.Hash(placement.Origin.X * 3 + MapSeed, placement.Origin.Y * 7 + 11);
                float Signed(int salt) => ((hash / salt) % 1000) / 999f * 2f - 1f;
                model.localRotation *= Quaternion.Euler(0f, Signed(1) * 14f * jitter, 0f);
                var scale = model.localScale;
                model.localScale = new Vector3(scale.x, scale.y * (1f + Signed(7) * 0.35f * jitter), scale.z);
                model.localPosition += new Vector3(Signed(13) * 0.2f * jitter, 0f, Signed(17) * 0.2f * jitter);
            }
        }

        // w×h マスの長方形（origin が左上）の中心に置く。モデルは上面 0 が地面、奥行きはマスに合わせて伸ばす。
        internal Transform PlacePiece(GameObject prefab, GridPoint origin, int w, int h, Transform parent, string name, float top)
        {
            var model = Instantiate(prefab, parent, false).transform;
            model.name = $"{name} {prefab.name}";
            // 飾りはクリックの邪魔をしない。
            foreach (var collider in model.GetComponentsInChildren<Collider>()) Destroy(collider);
            model.localScale = Vector3.Scale(prefab.transform.localScale, new Vector3(1f, 1f, CellDepth));
            var first = CellToLocal(origin);
            var last = CellToLocal(new GridPoint(origin.X + w - 1, origin.Y + h - 1));
            model.localPosition = (first + last) * 0.5f + Vector3.up * top;
            return model;
        }

        // マップの外の地面の上面。マスの上面のすぐ下にして、床が画面の外まで続いて見えるようにする（spec 040 FR-006）。
        // 屋上のように外が下にある舞台は、マスの立方体の下端より outerDrop だけ下。
        private float OuterGroundTop => _look != null && _look.outerDrop > 0f ? -groundHeight - 0.01f - _look.outerDrop : -0.03f;

        /// <summary>高台の上面の高さ（地面の上面が 0、ローカル）。</summary>
        internal float HighTop => highGroundHeight - groundHeight;

        /// <summary>マップの外に置いた物の数（テスト用）。</summary>
        internal int OuterCount => _outerRoot != null ? _outerRoot.childCount : 0;

        // ビューポートの縁を地面に投げて、映るマスの範囲を求める（マップの縁から outerReach マスまで）。
        private bool VisibleCells(out int minX, out int minY, out int maxX, out int maxY)
        {
            minX = 0; minY = 0; maxX = Map.Width - 1; maxY = Map.Height - 1;
            var plane = new Plane(transform.up, transform.position - transform.up * (_look != null ? _look.outerDrop : 0f));
            var found = false;
            float loX = float.MaxValue, hiX = float.MinValue, loZ = float.MaxValue, hiZ = float.MinValue;
            for (var i = 0; i <= 4; i++)
            {
                for (var j = 0; j <= 4; j++)
                {
                    var ray = battleCamera.ViewportPointToRay(new Vector3(i / 4f, j / 4f, 0f));
                    var local = plane.Raycast(ray, out var distance)
                        ? transform.InverseTransformPoint(ray.GetPoint(distance))
                        // 地平線より上を向く線は奥へ遠くまで届くものとして扱う。
                        : transform.InverseTransformPoint(ray.GetPoint(1000f));
                    loX = Mathf.Min(loX, local.x); hiX = Mathf.Max(hiX, local.x);
                    loZ = Mathf.Min(loZ, local.z); hiZ = Mathf.Max(hiZ, local.z);
                    found = true;
                }
            }
            if (!found) return false;
            // CellToLocal の逆: x = X - (W-1)/2、z = ((H-1)/2 - Y) * CellDepth。
            minX = Mathf.Max(-outerReach, Mathf.FloorToInt(loX + (Map.Width - 1) * 0.5f - 0.5f));
            maxX = Mathf.Min(Map.Width - 1 + outerReach, Mathf.CeilToInt(hiX + (Map.Width - 1) * 0.5f + 0.5f));
            minY = Mathf.Max(-outerReach, Mathf.FloorToInt((Map.Height - 1) * 0.5f - hiZ / CellDepth - 0.5f));
            maxY = Mathf.Min(Map.Height - 1 + outerReach, Mathf.CeilToInt((Map.Height - 1) * 0.5f - loZ / CellDepth + 0.5f));
            return true;
        }


        // 戦闘の領域の縦横比は縦長レイアウトで 1440:960 に固定なので、BattleCameraFit の既定値で計算する（plan 16.6・17.9）。
        private void FitCamera()
        {
            if (battleCamera == null)
            {
                return;
            }

            var pose = BattleCameraFit.Fit(Map.Width, Map.Height, height: airPathHeight, sideHeight: highGroundHeight);
            battleCamera.fieldOfView = (float)pose.VerticalFovDegrees;
            battleCamera.transform.SetPositionAndRotation(
                transform.TransformPoint(new Vector3(0f, (float)pose.PositionY, (float)pose.PositionZ)),
                transform.rotation * Quaternion.Euler((float)pose.PitchDegrees, 0f, 0f));
        }

        internal Vector3 CellToLocal(GridPoint point) =>
            new Vector3(point.X - (Map.Width - 1) * 0.5f, 0f, ((Map.Height - 1) * 0.5f - point.Y) * CellDepth);

        private void BuildTiles()
        {
            var root = _tilesRoot = new GameObject("Tiles").transform;
            root.SetParent(transform, false);
            _modelsRoot = new GameObject("Tile Models").transform;
            _modelsRoot.SetParent(transform, false);
            _markersRoot = new GameObject("Exit Markers").transform;
            _markersRoot.SetParent(transform, false);
            for (var y = 0; y < Map.Height; y++)
            {
                for (var x = 0; x < Map.Width; x++)
                {
                    var point = new GridPoint(x, y);
                    var tile = Map.TileAt(point);
                    var height = TileHeight(tile);
                    // 隣のマスと見分けられるよう少し隙間をあける。
                    var cube = CreateCube($"Tile {x},{y} {tile}", root, VariedTileColor(tile, point), true);
                    cube.localScale = new Vector3(0.94f, height, CellDepth - 0.06f);
                    cube.localPosition = CellToLocal(point) + new Vector3(0f, height * 0.5f - groundHeight, 0f);
                    var cubeRenderer = cube.GetComponent<Renderer>();
                    var tileMaterial = TileMaterial(tile);
                    if (tileMaterial != null) cubeRenderer.sharedMaterial = tileMaterial;
                    var parts = tile == MapTile.Blocked && HasBlockedPieces ? null : BuildTileModel(point, tile);
                    if (parts != null || (tile == MapTile.Blocked && HasBlockedPieces)) cubeRenderer.enabled = false;
                    if (tile == MapTile.Goal)
                        _bases.Add(point, parts != null
                            ? new Marker { Parts = parts, Normal = Color.white, KeepMaterials = true }
                            : new Marker { Parts = new[] { cubeRenderer }, Normal = goalColor });
                    if (tile == MapTile.Spawn) BuildExitMarker(point, _markersRoot);
                }
            }
            BuildBlockedPieces();
            BuildHighEdges();
            if (_modelsRoot.childCount > 0) BuildGrid();
        }

        /// <summary>地上・高台のマスの縁に細い帯を並べた1枚のメッシュ。隣り合うマスの帯が合わさって線になる。</summary>
        private void BuildGrid()
        {
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            var half = 0.5f;
            var inner = half - gridLineWidth * 0.5f;
            // 奥行き方向は伸ばし、線の太さはそのまま（spec 021 変更3）。
            var halfZ = half * CellDepth;
            var innerZ = halfZ - gridLineWidth * 0.5f;
            for (var y = 0; y < Map.Height; y++)
            {
                for (var x = 0; x < Map.Width; x++)
                {
                    var point = new GridPoint(x, y);
                    var tile = Map.TileAt(point);
                    if (tile != MapTile.Ground && tile != MapTile.HighGround) continue;
                    var center = CellToLocal(point) + Vector3.up * (TileHeight(tile) - groundHeight + 0.005f);
                    AddQuad(vertices, triangles, center, -half, innerZ, half, halfZ);
                    AddQuad(vertices, triangles, center, -half, -halfZ, half, -innerZ);
                    AddQuad(vertices, triangles, center, -half, -innerZ, -inner, innerZ);
                    AddQuad(vertices, triangles, center, inner, -innerZ, half, innerZ);
                }
            }

            if (_gridMesh != null) Destroy(_gridMesh);
            var mesh = _gridMesh = new Mesh { name = "Grid" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var grid = new GameObject("Grid");
            grid.transform.SetParent(_modelsRoot, false);
            grid.AddComponent<MeshFilter>().sharedMesh = mesh;
            var gridRenderer = grid.AddComponent<MeshRenderer>();
            gridRenderer.sharedMaterial = primitiveMaterial;
            gridRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _block.SetColor(BaseColor, GridColor);
            gridRenderer.SetPropertyBlock(_block);
        }

        /// <summary>
        /// 高台の段差の縁（隣が高台でない辺）の上面に細い光の線を引く（ルックに線のマテリアルがあるときだけ）。
        /// 明るさに頼らず高台の形が読めるようにする。置くときの光（緑・黄・橙）とは色相の離れた色にする。
        /// </summary>
        private void BuildHighEdges()
        {
            if (_look == null || _look.highEdgeMaterial == null) return;
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            var width = Mathf.Max(0.005f, _look.highEdgeWidth);
            var halfX = 0.47f;
            var halfZ = (CellDepth - 0.06f) * 0.5f;
            for (var y = 0; y < Map.Height; y++)
            {
                for (var x = 0; x < Map.Width; x++)
                {
                    var point = new GridPoint(x, y);
                    if (Map.TileAt(point) != MapTile.HighGround) continue;
                    var center = CellToLocal(point) + Vector3.up * (highGroundHeight - groundHeight + 0.006f);
                    // y が小さいほど奥（+z）。
                    if (!IsHigh(x, y - 1)) AddQuad(vertices, triangles, center, -halfX, halfZ - width, halfX, halfZ);
                    if (!IsHigh(x, y + 1)) AddQuad(vertices, triangles, center, -halfX, -halfZ, halfX, -halfZ + width);
                    if (!IsHigh(x - 1, y)) AddQuad(vertices, triangles, center, -halfX, -halfZ, -halfX + width, halfZ);
                    if (!IsHigh(x + 1, y)) AddQuad(vertices, triangles, center, halfX - width, -halfZ, halfX, halfZ);
                }
            }

            if (vertices.Count == 0) return;
            if (_edgeMesh != null) Destroy(_edgeMesh);
            var mesh = _edgeMesh = new Mesh { name = "High Edges" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var edges = new GameObject("High Edges");
            edges.transform.SetParent(_modelsRoot, false);
            edges.AddComponent<MeshFilter>().sharedMesh = mesh;
            var edgeRenderer = edges.AddComponent<MeshRenderer>();
            edgeRenderer.sharedMaterial = _look.highEdgeMaterial;
            edgeRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private bool IsHigh(int x, int y) =>
            x >= 0 && y >= 0 && x < Map.Width && y < Map.Height && Map.TileAt(new GridPoint(x, y)) == MapTile.HighGround;

        // 上向きの四角（x・z の範囲は center からの相対）。
        private static void AddQuad(List<Vector3> vertices, List<int> triangles, Vector3 center,
            float minX, float minZ, float maxX, float maxZ)
        {
            var start = vertices.Count;
            vertices.Add(center + new Vector3(minX, 0f, minZ));
            vertices.Add(center + new Vector3(minX, 0f, maxZ));
            vertices.Add(center + new Vector3(maxX, 0f, maxZ));
            vertices.Add(center + new Vector3(maxX, 0f, minZ));
            triangles.Add(start);
            triangles.Add(start + 1);
            triangles.Add(start + 2);
            triangles.Add(start);
            triangles.Add(start + 2);
            triangles.Add(start + 3);
        }

        /// <summary>マスのモデルを置き、その描画部品を返す。モデルがなければ null（立方体で描く）。</summary>
        private Renderer[] BuildTileModel(GridPoint point, MapTile tile)
        {
            var prefab = TileModel(point, tile);
            if (prefab == null) return null;

            var top = TileHeight(tile) - groundHeight;
            var model = Instantiate(prefab, _modelsRoot, false).transform;
            model.name = $"Tile {point.X},{point.Y} {prefab.name}";
            // 土台の上面をマスの上面に合わせる。高台は土台を縦に伸ばして地面の下端までつなぐ。
            var surface = Mathf.Min(LocalTop(model), ModelBaseHeight);
            var stretch = tile == MapTile.HighGround && surface > 0f ? TileHeight(tile) / surface : 1f;
            // 奥行きはマスに合わせて伸ばす（spec 021 変更3）。
            // 出口は敵が通り抜ける向きに回す（spec 040 FR-004）。横向きの出口は、回した後の奥行きになる側を伸ばす。
            var exit = tile == MapTile.Spawn ? PathFrom(point) : null;
            var sideways = exit != null && exit.Cells[0].X != exit.Cells[1].X;
            if (exit != null)
                model.localRotation = Quaternion.LookRotation(OutwardOf(exit, out _)) * prefab.transform.localRotation;
            model.localScale = Vector3.Scale(prefab.transform.localScale,
                sideways ? new Vector3(CellDepth, stretch, 1f) : new Vector3(1f, stretch, CellDepth));
            model.localPosition = CellToLocal(point) + Vector3.up * (top - surface * stretch);
            if (tile != MapTile.Goal || BaseTowerModels == null) return model.GetComponentsInChildren<Renderer>();

            var stackTop = top;
            foreach (var part in BaseTowerModels)
            {
                if (part == null) continue;
                var piece = Instantiate(part, model, true).transform;
                piece.name = part.name;
                // 塔は土台の奥行きの伸びを打ち消して元の形のまま積む。
                piece.localScale = Vector3.Scale(part.transform.localScale * baseTowerScale, new Vector3(1f, 1f, 1f / CellDepth));
                piece.position = transform.TransformPoint(CellToLocal(point) + Vector3.up * stackTop);
                stackTop += LocalTop(piece) * baseTowerScale;
            }
            return model.GetComponentsInChildren<Renderer>();
        }

        private GameObject TileModel(GridPoint point, MapTile tile)
        {
            switch (tile)
            {
                case MapTile.HighGround:
                    return HighGroundModel;
                case MapTile.Spawn:
                    return SpawnModel;
                case MapTile.Goal:
                    return GoalModel;
                case MapTile.Blocked:
                    // 同じマップでは毎回同じ見た目になるよう、マスの位置で選ぶ。
                    return BlockedModels == null || BlockedModels.Length == 0
                        ? null
                        : BlockedModels[(point.X * 31 + point.Y * 17) % BlockedModels.Length];
                default:
                    return GroundModel;
            }
        }

        /// <summary>モデルの根元から見た、拡大前のメッシュの一番上の高さ。</summary>
        private static float LocalTop(Transform model)
        {
            var top = 0f;
            var toModel = model.worldToLocalMatrix;
            foreach (var filter in model.GetComponentsInChildren<MeshFilter>())
            {
                if (filter.sharedMesh == null) continue;
                var bounds = filter.sharedMesh.bounds;
                var matrix = toModel * filter.transform.localToWorldMatrix;
                for (var i = 0; i < 8; i++)
                {
                    var corner = new Vector3((i & 1) == 0 ? bounds.min.x : bounds.max.x,
                        (i & 2) == 0 ? bounds.min.y : bounds.max.y, (i & 4) == 0 ? bounds.min.z : bounds.max.z);
                    top = Mathf.Max(top, matrix.MultiplyPoint3x4(corner).y);
                }
            }
            return top;
        }

        private void BuildPaths()
        {
            var root = _pathsRoot = new GameObject("Paths").transform;
            root.SetParent(transform, false);
            foreach (var path in Map.Paths)
            {
                var segments = path.Cells.Count - 1;
                var line = new PathLine
                {
                    Root = new GameObject(path.Id).transform,
                    Points = new Vector3[path.Cells.Count],
                    Headings = new Quaternion[segments],
                    Arrows = new Transform[segments * 2],
                    Shadows = path.IsAir ? new Transform[segments * 2] : Array.Empty<Transform>()
                };
                line.Root.SetParent(root, false);
                line.Root.gameObject.SetActive(false);
                _lines.Add(path.Id, line);
                // Preserve the serialized brightness of the ground cue while drawing it in white.
                var color = path.IsAir ? airPathColor : Color.white * groundPathColor.maxColorComponent;
                line.Arms = new Renderer[line.Arrows.Length * 2];
                line.Color = color;
                for (var i = 0; i < path.Cells.Count; i++)
                    line.Points[i] = CellToLocal(path.Cells[i]) + Vector3.up * (path.IsAir ? airPathHeight : 0.03f);
                for (var i = 0; i < segments; i++)
                    line.Headings[i] = Quaternion.LookRotation(line.Points[i + 1] - line.Points[i]);

                for (var i = 0; i < line.Arrows.Length; i++)
                {
                    var arrow = line.Arrows[i] = new GameObject("Chevron").transform;
                    arrow.SetParent(line.Root, false);
                    for (var side = -1; side <= 1; side += 2)
                    {
                        var arm = CreateCube("Arm", arrow, color, false);
                        arm.localPosition = new Vector3(side * 0.065f, 0f, 0f);
                        arm.localRotation = Quaternion.Euler(0f, -side * 45f, 0f);
                        arm.localScale = new Vector3(0.045f, 0.015f, 0.2f);
                        line.Arms[i * 2 + (side + 1) / 2] = arm.GetComponent<Renderer>();
                    }
                    if (path.IsAir)
                    {
                        var dash = line.Shadows[i] = CreateCube("Shadow", line.Root, Color.gray * 0.55f, false);
                        var segment = i / 2;
                        var fraction = i % 2 == 0 ? 0.25f : 0.75f;
                        var point = Vector3.Lerp(line.Points[segment], line.Points[segment + 1], fraction);
                        var cell = path.Cells[fraction < 0.5f ? segment : segment + 1];
                        point.y = TileHeight(Map.TileAt(cell)) - groundHeight + 0.02f;
                        dash.localPosition = point;
                        dash.localRotation = line.Headings[segment];
                    }
                }
            }
        }

        private static void PositionArrows(PathLine line)
        {
            for (var i = 0; i < line.Arrows.Length; i++)
            {
                var along = Mathf.Repeat(i * 0.5f + line.Offset, line.Headings.Length);
                var segment = Mathf.Min((int)along, line.Headings.Length - 1);
                var arrow = line.Arrows[i];
                arrow.localPosition = Vector3.Lerp(line.Points[segment], line.Points[segment + 1], along - segment);
                arrow.localRotation = line.Headings[segment];
            }
        }

        private static readonly Vector3 ShadowSize = new Vector3(0.065f, 0.012f, 0.22f);

        private static void ScaleLine(PathLine line, float scale)
        {
            foreach (var arrow in line.Arrows) arrow.localScale = Vector3.one * scale;
            foreach (var dash in line.Shadows) dash.localScale = ShadowSize * scale;
        }

        public bool IsPathVisible(string id) => _lines.TryGetValue(id, out var line) && line.Root.gameObject.activeSelf;
        public bool PathHasGroundShadow(string id) => _lines.TryGetValue(id, out var line) && line.Shadows.Length > 0;

        public void ShowPath(string id, float seconds)
        {
            if (!_lines.TryGetValue(id, out var line)) return;
            line.Remaining = ShowingAllPaths ? float.PositiveInfinity : Mathf.Max(0f, seconds);
            if (line.Red)
            {
                line.Red = false;
                for (var i = 0; i < line.Arrows.Length; i++) PaintArrow(line, i, line.Color);
            }
            PositionArrows(line);
            ScaleLine(line, 1f);
            line.Root.gameObject.SetActive(true);
        }

        /// <summary>進路を見せる矢印の列の長さ（マス）。道全体を残すと、道の多いステージで混み合う（2026-12-24 ユーザー指摘）。</summary>
        public const float SweepTail = 4f;
        // 列の後ろのこの長さ（マス）で小さくなって消える。
        private const float SweepFade = 1.5f;
        private const float SweepGrow = 0.25f;
        private const float SweepScale = 1.1f;
        private static readonly Color SweepColor = new Color(1f, 0.16f, 0.1f);

        /// <summary>開始の演出の進路の光が、出口（0）から本拠地（1）までのどこにいるか。</summary>
        public float PathSweep { get; private set; }

        /// <summary>
        /// 開始の演出: 矢印を出口から順に出す。先頭は大きく赤く、後ろほど小さくなって消え、通ったあとには残らない。
        /// どの道も同じ時間で本拠地に着く。全部の進路を出している間（<see cref="ShowAllPaths"/>）だけ効く。
        /// </summary>
        public void SweepPaths(float progress)
        {
            if (!ShowingAllPaths) return;
            PathSweep = progress;
            foreach (var line in _lines.Values)
            {
                var length = line.Headings.Length;
                var head = progress * (length + SweepTail);
                for (var i = 0; i < line.Arrows.Length; i++)
                {
                    var behind = head - Mathf.Repeat(i * 0.5f + line.Offset, length);
                    var glow = behind < 0f ? 0f : 1f - Mathf.Clamp01(behind / SweepTail);
                    line.Arrows[i].localScale = Vector3.one * (SweepShow(behind) * (1f + SweepScale * glow));
                    PaintArrow(line, i, Color.Lerp(line.Color, SweepColor, glow));
                    if (i < line.Shadows.Length)
                        line.Shadows[i].localScale = ShadowSize * SweepShow(head - i * 0.5f - 0.25f);
                }
            }
        }

        // ボスの道の矢印の大きさ（灯り切ったあと）。先頭はこれより大きい。
        private const float BossArrowScale = 1.5f;

        /// <summary>
        /// ボスの登場（spec 034 FR-003）: ボスが通る道だけ、矢印を出口（0）から本拠地（1）まで順に赤く灯して残す。
        /// 終わったら <see cref="EndBossPath"/>。
        /// </summary>
        public void LightBossPath(string id, float progress)
        {
            if (!_lines.TryGetValue(id, out var line)) return;
            line.Remaining = float.PositiveInfinity;
            line.Root.gameObject.SetActive(true);
            PositionArrows(line);
            var length = line.Headings.Length;
            var head = progress * (length + 1f);
            for (var i = 0; i < line.Arrows.Length; i++)
            {
                var behind = head - Mathf.Repeat(i * 0.5f + line.Offset, length);
                var front = 1f - Mathf.Clamp01(behind / SweepTail);
                line.Arrows[i].localScale = Vector3.one * (Mathf.Clamp01(behind / SweepGrow) * (BossArrowScale + 0.6f * front));
                PaintArrow(line, i, SweepColor);
            }
        }

        /// <summary>ボスの道の光を小さくして消す。矢印の色は次に出すとき（<see cref="ShowPath"/>）に戻す。</summary>
        public void EndBossPath(string id)
        {
            if (!_lines.TryGetValue(id, out var line)) return;
            line.Remaining = 0f;
            line.Red = true;
        }

        /// <summary>矢印・枠と同じ、色を <c>_BaseColor</c> で変える材質。</summary>
        internal Material PrimitiveMaterial => primitiveMaterial;

        // 先頭からの距離（マス）で、列の中だけ見せる。
        private static float SweepShow(float behind) =>
            Mathf.Clamp01(behind / SweepGrow) * Mathf.Clamp01((SweepTail - behind) / SweepFade);

        private void PaintArrow(PathLine line, int arrow, Color color)
        {
            _block.SetColor(BaseColor, color);
            line.Arms[arrow * 2].SetPropertyBlock(_block);
            line.Arms[arrow * 2 + 1].SetPropertyBlock(_block);
        }

        public void ShowAllPaths()
        {
            ShowingAllPaths = true;
            foreach (var id in _lines.Keys) ShowPath(id, float.PositiveInfinity);
        }

        /// <summary>開始の演出の進路を終える。光の列は本拠地で消えているので、そのまま隠して矢印の色を戻す。</summary>
        public void EndAllPaths()
        {
            HideAllPaths();
            foreach (var line in _lines.Values)
            {
                for (var i = 0; i < line.Arrows.Length; i++) PaintArrow(line, i, line.Color);
            }
        }

        public void HideAllPaths()
        {
            ShowingAllPaths = false;
            foreach (var line in _lines.Values) line.Root.gameObject.SetActive(false);
        }

        private void ResetPathCues()
        {
            HideAllPaths();
            _battleTime = 0d;
            foreach (var line in _lines.Values)
            {
                line.LastSpawn = double.NegativeInfinity;
                line.Offset = 0f;
                line.Remaining = 0f;
            }
        }

        private void BuildExitMarker(GridPoint point, Transform parent)
        {
            var parts = new Renderer[4];
            for (var i = 0; i < 4; i++)
            {
                var edge = CreateCube($"Exit Frame {point.X},{point.Y} {i}", parent, UnitySlotTower.Ui.UiStyle.Danger, false);
                var horizontal = i < 2;
                edge.localScale = horizontal ? new Vector3(0.98f, 0.05f, 0.07f) : new Vector3(0.07f, 0.05f, CellDepth - 0.02f);
                var offset = i % 2 == 0 ? -0.46f : 0.46f;
                edge.localPosition = CellToLocal(point) + new Vector3(horizontal ? 0f : offset, 0.06f,
                    horizontal ? Mathf.Sign(offset) * (0.5f * CellDepth - 0.04f) : 0f);
                parts[i] = edge.GetComponent<Renderer>();
            }
            _exits.Add(point, new Marker { Parts = parts, Normal = UnitySlotTower.Ui.UiStyle.Danger });
        }

        private float TileHeight(MapTile tile) => tile == MapTile.HighGround ? highGroundHeight : groundHeight;

        private Color TileColor(MapTile tile)
        {
            switch (tile)
            {
                case MapTile.HighGround:
                    return _look != null ? _look.highGroundColor : highGroundColor;
                case MapTile.Blocked:
                    return _look != null ? _look.blockedColor : blockedColor;
                case MapTile.Spawn:
                    return spawnColor;
                case MapTile.Goal:
                    return goalColor;
                default:
                    return _look != null ? _look.groundColor : groundColor;
            }
        }

        private Transform CreateCube(string name, Transform parent, Color color, bool keepCollider)
        {
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = name;
            if (!keepCollider)
            {
                Destroy(cube.GetComponent<Collider>());
            }

            cube.transform.SetParent(parent, false);
            var cubeRenderer = cube.GetComponent<Renderer>();
            if (primitiveMaterial != null)
            {
                cubeRenderer.sharedMaterial = primitiveMaterial;
            }

            _block.SetColor(BaseColor, color);
            cubeRenderer.SetPropertyBlock(_block);
            return cube.transform;
        }
    }
}
