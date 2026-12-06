using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnitySlotTower.Battle;

namespace UnitySlotTower.Editor.Setup
{
    /// <summary>
    /// spec 022: 舞台の見た目（<see cref="StageLook"/>）を作り、開いている Game シーンの <see cref="BattleFieldView"/> につなぐ。
    /// マスの表面は ambientCG（CC0）の写真のテクスチャ、飾り・出現地点・本拠地・マップの外は立方体を組んだ自作のプレハブ。
    /// 何度実行しても同じ結果になる（アセットは上書き）。
    /// </summary>
    internal static class StageLookSetup
    {
        private const string Textures = "Assets/UnitySlotTower/Art/Stage/AmbientCG/";
        private const string Folder = "Assets/UnitySlotTower/Art/Stage/Looks";
        private const string LitShader = "Universal Render Pipeline/Lit";
        private const string UnlitShader = "Universal Render Pipeline/Unlit";

        // D-05: 差し色のシアン。置くときの光（緑・黄・橙）と出現地点の赤から色相を離す。
        private static readonly Color Cyan = new Color(0.25f, 0.85f, 1f);

        [MenuItem("Tools/UnitySlotTower/Setup/Stage Looks (S022)")]
        private static void Build()
        {
            var view = Object.FindAnyObjectByType<BattleFieldView>(FindObjectsInactive.Include);
            if (view == null)
            {
                Debug.LogError("[SlotTower Setup] Game シーンの BattleFieldView が見つからない。");
                return;
            }

            EnsureFolder(Folder);
            var city = BuildCity();

            var serialized = new SerializedObject(view);
            var array = serialized.FindProperty("looks");
            array.arraySize = 1;
            array.GetArrayElementAtIndex(0).objectReferenceValue = city;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            AssetDatabase.SaveAssets();
            var scene = view.gameObject.scene;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[SlotTower Setup] 舞台の見た目（city）を作って BattleFieldView につないだ（spec 022）。");
        }

        // 崩れた都市（D-04 ステージ1〜3）。D-07: 障害物はエリアごとに大きめの物でまとめ、外周は暗く静かにする。
        private static StageLook BuildCity()
        {
            var dir = Folder + "/City";
            EnsureFolder(dir);
            Built.Clear();
            var asphalt = TexturedMaterial(dir + "/City Asphalt.mat", "Asphalt031", 0.15f, 0f);
            var concrete = TexturedMaterial(dir + "/City Concrete.mat", "Concrete031", 0.2f, 0f);
            var outerGround = TexturedMaterial(dir + "/City Outer Ground.mat", "Asphalt031", 0.05f, 0f);
            outerGround.SetColor("_BaseColor", new Color(0.17f, 0.18f, 0.2f));
            var lot = TexturedMaterial(dir + "/City Lot.mat", "Concrete031", 0.05f, 0f);
            lot.SetColor("_BaseColor", new Color(0.3f, 0.31f, 0.34f));
            var rubble = TexturedMaterial(dir + "/City Rubble.mat", "Concrete031", 0.1f, 0f);
            rubble.SetColor("_BaseColor", new Color(0.5f, 0.52f, 0.56f));
            var wall = TexturedMaterial(dir + "/City Ruin Wall.mat", "Concrete031", 0.1f, 0f);
            wall.SetColor("_BaseColor", new Color(0.42f, 0.45f, 0.5f));
            var steel = TexturedMaterial(dir + "/City Steel.mat", "MetalPlates013", 0.35f, 0.6f);
            steel.SetColor("_BaseColor", new Color(0.42f, 0.44f, 0.48f));
            var glow = UnlitMaterial(dir + "/City Cyan Light.mat", Cyan);
            var glowDim = UnlitMaterial(dir + "/City Cyan Light Dim.mat", Cyan * 0.55f);
            var enemyGlow = UnlitMaterial(dir + "/City Gate Light.mat", new Color(1f, 0.25f, 0.2f));
            var dark = new Dictionary<Material, Material>();
            System.Action<Transform, string, Vector3, float, float> kit = (root, name, offset, size, yaw) =>
                Kit(root, dir, dark, name, offset, size, yaw);

            // マップの中の通れないエリア（高さはマスの幅の1倍まで、FR-005）。土台は暗いコンクリートの空き地。
            var blocked = new List<StagePiece>
            {
                Piece(dir, "Blocked 1x1 Rubble", 1, 1, root =>
                {
                    Lot(root, lot, 1, 1);
                    Block(root, rubble, new Vector3(-0.1f, 0.18f, 0.05f), new Vector3(0.5f, 0.36f, 0.42f), 18f);
                    Block(root, rubble, new Vector3(0.22f, 0.1f, -0.2f), new Vector3(0.28f, 0.2f, 0.26f), -30f);
                }),
                Piece(dir, "Blocked 1x1 Barrels", 1, 1, root =>
                {
                    Lot(root, lot, 1, 1);
                    kit(root, "Barrel", new Vector3(-0.18f, 0f, 0.12f), 0.3f, 0f);
                    kit(root, "Barrel", new Vector3(0.12f, 0f, 0.18f), 0.3f, 0f);
                    kit(root, "Wheels_Stack", new Vector3(0.05f, 0f, -0.2f), 0.4f, 0f);
                }),
                Piece(dir, "Blocked 2x1 Pickup", 2, 1, root =>
                {
                    Lot(root, lot, 2, 1);
                    kit(root, "Vehicle_Pickup_Armored", new Vector3(0.1f, 0f, 0f), 1.55f, 80f);
                    Block(root, rubble, new Vector3(-0.75f, 0.08f, -0.25f), new Vector3(0.3f, 0.16f, 0.28f), 20f);
                }),
                Piece(dir, "Blocked 1x2 Pickup", 1, 2, root =>
                {
                    Lot(root, lot, 1, 2);
                    kit(root, "Vehicle_Pickup_Armored", new Vector3(0f, 0f, -0.1f), 1.55f, -10f);
                }),
                Piece(dir, "Blocked 2x1 Barricade", 2, 1, root =>
                {
                    Lot(root, lot, 2, 1);
                    kit(root, "TrafficBarrier_2", new Vector3(-0.45f, 0f, 0.05f), 0.8f, 0f);
                    kit(root, "TrafficBarrier_2", new Vector3(0.45f, 0f, -0.05f), 0.8f, 8f);
                    kit(root, "CinderBlock", new Vector3(0.1f, 0f, 0.3f), 0.25f, 15f);
                }),
                Piece(dir, "Blocked 3x1 Container", 3, 1, root =>
                {
                    Lot(root, lot, 3, 1);
                    kit(root, "Container_Red", new Vector3(-0.1f, 0f, 0f), 2.5f, 90f);
                    kit(root, "Pallet_Broken", new Vector3(1.2f, 0f, 0.1f), 0.5f, 30f);
                }),
                Piece(dir, "Blocked 1x3 Wall", 1, 3, root =>
                {
                    Lot(root, lot, 1, 3);
                    BrokenWall(root, wall, rubble, glowDim, 2.7f, true);
                }),
                Piece(dir, "Blocked 3x1 Wall", 3, 1, root =>
                {
                    Lot(root, lot, 3, 1);
                    BrokenWall(root, wall, rubble, glowDim, 2.7f, false);
                }),
                Piece(dir, "Blocked 2x2 Collapsed", 2, 2, root =>
                {
                    Lot(root, lot, 2, 2);
                    // 崩れた建物の角: L 字の低い壁と、中に落ちた床板とがれき。
                    Block(root, wall, new Vector3(0f, 0.4f, 0.85f), new Vector3(1.9f, 0.8f, 0.2f), 0f);
                    Block(root, wall, new Vector3(-0.85f, 0.3f, 0.1f), new Vector3(0.2f, 0.6f, 1.5f), 0f);
                    Block(root, rubble, new Vector3(0.2f, 0.18f, 0.1f), new Vector3(1.1f, 0.1f, 0.9f), 0f, 14f);
                    Block(root, rubble, new Vector3(0.55f, 0.15f, -0.5f), new Vector3(0.4f, 0.3f, 0.35f), 25f);
                    Block(root, steel, new Vector3(-0.3f, 0.45f, 0.55f), new Vector3(0.05f, 0.9f, 0.05f), 0f, 12f);
                    Block(root, glowDim, new Vector3(0.4f, 0.62f, 0.74f), new Vector3(0.6f, 0.04f, 0.01f), 0f);
                }),
                Piece(dir, "Blocked 2x2 Truck", 2, 2, root =>
                {
                    Lot(root, lot, 2, 2);
                    kit(root, "Vehicle_Truck_Armored", new Vector3(0f, 0f, 0f), 1.7f, 35f);
                }),
            };

            // 道路の外の街区: 大きさと高さを変えた崩れたビル。奥のほど映る地面の先にあり、高いものが奥からのぞく。
            var far = new List<StagePiece>
            {
                Piece(dir, "City 1x1 Low", 1, 1, root => Ruin(root, wall, glowDim, 1f, 1f, 1.1f, 1)),
                Piece(dir, "City 1x1 Tall", 1, 1, root => Ruin(root, wall, glowDim, 1f, 1f, 2.6f, 2)),
                Piece(dir, "City 2x1 Low", 2, 1, root => Ruin(root, wall, glowDim, 2f, 1f, 1.5f, 3)),
                Piece(dir, "City 2x1 Tall", 2, 1, root => Ruin(root, wall, glowDim, 2f, 1f, 3.2f, 4)),
                Piece(dir, "City 1x2 Mid", 1, 2, root => Ruin(root, wall, glowDim, 1f, 2f, 2.1f, 5)),
                Piece(dir, "City 2x2 Mid", 2, 2, root => Ruin(root, wall, glowDim, 2f, 2f, 2.6f, 6)),
                Piece(dir, "City 2x2 Tower", 2, 2, root => Ruin(root, wall, glowDim, 2f, 2f, 4.4f, 7)),
                Piece(dir, "City 2x2 Collapsed", 2, 2, root =>
                {
                    Block(root, rubble, new Vector3(0f, 0.25f, 0f), new Vector3(1.6f, 0.5f, 1.4f), 12f);
                    Block(root, wall, new Vector3(-0.5f, 0.6f, 0.4f), new Vector3(0.9f, 1.2f, 0.2f), 0f, 10f);
                    Block(root, steel, new Vector3(0.4f, 0.7f, -0.2f), new Vector3(0.06f, 1.4f, 0.06f), 0f, -15f);
                }),
                Piece(dir, "City 1x1 Water Tower", 1, 1, root => kit(root, "WaterTower", Vector3.zero, 0.85f, 0f)),
                Piece(dir, "City 2x1 Containers", 2, 1, root =>
                {
                    kit(root, "Container_Green", new Vector3(0f, 0f, 0f), 1.8f, 90f);
                    kit(root, "Container_Red", new Vector3(0.1f, 0.75f, 0.05f), 1.7f, 88f);
                }),
            };

            // 道路にまばらに置く物（街灯の光のたまり・乗り捨てられた車・ドラム缶）。
            var street = new List<GameObject>
            {
                Prefab(dir + "/Street Light.prefab", root =>
                {
                    kit(root, "StreetLights", new Vector3(0.3f, 0f, 0.3f), 0.75f, 200f);
                    PointLight(root, new Vector3(0f, 0.9f, 0f), new Color(0.55f, 0.85f, 1f), 2.4f, 2.5f);
                }),
                Prefab(dir + "/Street Light B.prefab", root =>
                {
                    kit(root, "StreetLights", new Vector3(-0.3f, 0f, 0.3f), 0.75f, 160f);
                    PointLight(root, new Vector3(0f, 0.9f, 0f), new Color(0.55f, 0.85f, 1f), 2.4f, 2.5f);
                }),
                Prefab(dir + "/Street Car.prefab", root => kit(root, "Vehicle_Sports_Armored", Vector3.zero, 0.95f, 15f)),
                Prefab(dir + "/Street Barrels.prefab", root =>
                {
                    kit(root, "Barrel", new Vector3(-0.15f, 0f, 0.1f), 0.28f, 0f);
                    kit(root, "TrashBag_2", new Vector3(0.15f, 0f, -0.1f), 0.32f, 40f);
                }),
            };

            // マップのすぐ周り（1マス）: 低い物の塊。outerNearChance の割合だけ残し、ステージの周りにあふれさせない。
            var near = new List<StagePiece>
            {
                Piece(dir, "Near 1x1 Barrels", 1, 1, root =>
                {
                    kit(root, "Barrel", new Vector3(-0.15f, 0f, 0.1f), 0.28f, 0f);
                    kit(root, "TrashBag_1", new Vector3(0.15f, 0f, -0.1f), 0.32f, 40f);
                }),
                Piece(dir, "Near 1x1 Rubble", 1, 1, root =>
                {
                    Block(root, rubble, new Vector3(0f, 0.12f, 0f), new Vector3(0.5f, 0.24f, 0.45f), 25f);
                    Block(root, rubble, new Vector3(0.25f, 0.07f, 0.25f), new Vector3(0.25f, 0.14f, 0.2f), -10f);
                }),
                Piece(dir, "Near 2x1 Car", 2, 1, root =>
                {
                    kit(root, "Vehicle_Sports_Armored", new Vector3(0f, 0f, 0f), 1.5f, 75f);
                    Block(root, rubble, new Vector3(0.8f, 0.07f, 0.3f), new Vector3(0.25f, 0.14f, 0.2f), 30f);
                }),
                Piece(dir, "Near 1x2 Car", 1, 2, root =>
                    kit(root, "Vehicle_Pickup_Armored", new Vector3(0f, 0f, 0f), 1.5f, 170f)),
                Piece(dir, "Near 2x1 Barricade", 2, 1, root =>
                {
                    kit(root, "TrafficBarrier_2", new Vector3(-0.45f, 0f, 0f), 0.8f, 0f);
                    kit(root, "TrafficBarrier_2", new Vector3(0.45f, 0f, 0.05f), 0.8f, -6f);
                }),
                Piece(dir, "Near 2x2 Rubble Heap", 2, 2, root =>
                {
                    Block(root, rubble, new Vector3(0f, 0.2f, 0f), new Vector3(1.2f, 0.4f, 1f), 20f);
                    Block(root, rubble, new Vector3(-0.5f, 0.12f, 0.5f), new Vector3(0.5f, 0.24f, 0.45f), -15f);
                    Block(root, wall, new Vector3(0.45f, 0.35f, -0.4f), new Vector3(0.7f, 0.7f, 0.18f), 10f, 18f);
                    Block(root, steel, new Vector3(-0.2f, 0.45f, -0.2f), new Vector3(0.05f, 0.05f, 1.2f), 35f, -20f);
                }),
            };

            // P-01: 出現地点は機械側のゲート、本拠地は革命軍のバリケードと見張り台。
            var spawn = Prefab(dir + "/City Spawn Gate.prefab", root =>
            {
                Lot(root, steel, 1, 1);
                Block(root, steel, new Vector3(-0.4f, 0.45f, 0f), new Vector3(0.12f, 0.9f, 0.2f), 0f);
                Block(root, steel, new Vector3(0.4f, 0.45f, 0f), new Vector3(0.12f, 0.9f, 0.2f), 0f);
                Block(root, steel, new Vector3(0f, 0.86f, 0f), new Vector3(0.92f, 0.1f, 0.2f), 0f);
                Block(root, enemyGlow, new Vector3(0f, 0.78f, -0.105f), new Vector3(0.6f, 0.04f, 0.01f), 0f);
            });
            var goal = Prefab(dir + "/City Base.prefab", root =>
            {
                Lot(root, concrete, 1, 1);
                Block(root, rubble, new Vector3(0f, 0.12f, -0.38f), new Vector3(0.9f, 0.24f, 0.16f), 0f);
                Block(root, rubble, new Vector3(-0.38f, 0.12f, 0f), new Vector3(0.16f, 0.24f, 0.7f), 0f);
                Block(root, rubble, new Vector3(0.38f, 0.12f, 0f), new Vector3(0.16f, 0.24f, 0.7f), 0f);
                Block(root, steel, new Vector3(0f, 0.4f, 0.1f), new Vector3(0.36f, 0.8f, 0.36f), 0f);
                Block(root, glow, new Vector3(0f, 0.84f, 0.1f), new Vector3(0.4f, 0.06f, 0.4f), 0f);
            });

            var look = LoadOrCreate(Folder + "/City.asset");
            look.themeId = "city";
            // D-07: マップの中を外周より明るく。ただし明るくしすぎると単調で不自然になるので中くらいにし、高台は縁の光の線で読ませる。
            look.groundColor = new Color(0.68f, 0.71f, 0.76f);
            look.highGroundColor = new Color(0.95f, 0.97f, 1f);
            look.blockedColor = new Color(0.16f, 0.17f, 0.2f);
            look.gridColor = new Color(0.06f, 0.07f, 0.08f);
            look.groundMaterial = asphalt;
            look.highGroundMaterial = concrete;
            look.blockedMaterial = null;
            look.groundModel = null;
            look.highGroundModel = null;
            look.spawnModel = spawn;
            look.goalModel = goal;
            look.blockedModels = new GameObject[0];
            look.blockedPieces = blocked.ToArray();
            look.baseTowerModels = new GameObject[0];
            look.modelBaseHeight = 0f;
            look.outerGroundMaterial = outerGround;
            look.outerFarPieces = far.ToArray();
            look.outerNearPieces = near.ToArray();
            look.outerNearChance = 0.35f;
            look.outerNearDepth = 1;
            look.streetProps = street.ToArray();
            look.streetPropChance = 0.18f;
            look.cityBlockX = 5;
            look.cityBlockZ = 4;
            look.cityExtraRows = 6;
            look.cityKeep = 0.85f;
            look.tileTintVariation = 0.07f;
            look.highEdgeMaterial = glowDim;
            look.highEdgeWidth = 0.035f;
            look.backgroundColor = new Color(0.02f, 0.025f, 0.03f);
            EditorUtility.SetDirty(look);
            DeleteStalePrefabs(dir);
            return look;
        }

        // 小さな点光源（街灯の光のたまり）。
        private static void PointLight(Transform root, Vector3 position, Color color, float range, float intensity)
        {
            var light = new GameObject("Light").AddComponent<Light>();
            light.transform.SetParent(root, false);
            light.transform.localPosition = position;
            light.type = LightType.Point;
            light.color = color;
            light.range = range;
            light.intensity = intensity;
            light.shadows = LightShadows.None;
        }

        private static StagePiece Piece(string dir, string name, int w, int h, System.Action<Transform> build) =>
            new StagePiece { size = new Vector2Int(w, h), model = Prefab($"{dir}/{name}.prefab", build) };

        // w×h マスの土台（厚み 0.1、上面が原点、中心が原点）。マスの隙間を残さず埋める。
        private static void Lot(Transform root, Material material, int w, int h) =>
            Block(root, material, new Vector3(0f, -0.05f, 0f), new Vector3(w, 0.1f, h), 0f);

        // 長さ length の崩れた壁（高さはマスの幅以下）。段々に欠けた上端と、足元のがれき。
        private static void BrokenWall(Transform root, Material wall, Material rubble, Material glow, float length, bool alongZ)
        {
            var heights = new[] { 0.75f, 0.9f, 0.55f, 0.35f, 0.6f };
            var step = length / heights.Length;
            for (var i = 0; i < heights.Length; i++)
            {
                var along = -length * 0.5f + step * (i + 0.5f);
                var position = alongZ ? new Vector3(0.05f, heights[i] * 0.5f, along) : new Vector3(along, heights[i] * 0.5f, 0.05f);
                var size = alongZ ? new Vector3(0.22f, heights[i], step + 0.01f) : new Vector3(step + 0.01f, heights[i], 0.22f);
                Block(root, wall, position, size, 0f);
            }

            Block(root, rubble, alongZ ? new Vector3(-0.25f, 0.08f, 0.4f) : new Vector3(0.4f, 0.08f, -0.25f),
                new Vector3(0.35f, 0.16f, 0.3f), 20f);
            Block(root, rubble, alongZ ? new Vector3(-0.2f, 0.06f, -0.7f) : new Vector3(-0.7f, 0.06f, -0.2f),
                new Vector3(0.25f, 0.12f, 0.25f), -15f);
            Block(root, glow, alongZ ? new Vector3(-0.065f, 0.5f, -0.4f) : new Vector3(-0.4f, 0.5f, -0.065f),
                alongZ ? new Vector3(0.01f, 0.04f, 0.5f) : new Vector3(0.5f, 0.04f, 0.01f), 0f);
        }

        // w×d の崩れたビル。高さ height の本体に、欠けた上端と、手前の面にまばらな窓の光。
        private static void Ruin(Transform root, Material wall, Material glow, float w, float d, float height, int seed)
        {
            var bodyW = w - 0.12f;
            var bodyD = d - 0.12f;
            Block(root, wall, new Vector3(0f, height * 0.5f, 0f), new Vector3(bodyW, height, bodyD), 0f);
            Block(root, wall, new Vector3(-bodyW * 0.25f, height + 0.25f, bodyD * 0.15f),
                new Vector3(bodyW * 0.4f, 0.5f, bodyD * 0.6f), 0f);
            Block(root, wall, new Vector3(bodyW * 0.3f, height + 0.1f, -bodyD * 0.2f),
                new Vector3(bodyW * 0.2f, 0.2f, bodyD * 0.4f), 0f);
            // 手前の面（カメラ側）の窓: 階ごとに、ところどころだけ光る（seed で毎回同じ並び）。
            var columns = Mathf.Max(2, Mathf.RoundToInt(bodyW / 0.3f));
            for (var floor = 0.45f; floor < height - 0.2f; floor += 0.4f)
            {
                for (var c = 0; c < columns; c++)
                {
                    var h = PiecePacker.Hash(seed * 31 + c, Mathf.RoundToInt(floor * 10f));
                    if (h % 100 >= 22) continue;
                    var x = -bodyW * 0.5f + bodyW * (c + 0.5f) / columns;
                    Block(root, glow, new Vector3(x, floor, -bodyD * 0.5f - 0.006f), new Vector3(bodyW / columns * 0.55f, 0.1f, 0.01f), 0f);
                }
            }
        }

        private static readonly HashSet<string> Built = new HashSet<string>();

        // 以前の実行で作り、今回は作らなかったプレハブを消す（名前を変えた飾りが残らないように）。作り直した物は GUID を保つ。
        private static void DeleteStalePrefabs(string dir)
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { dir }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (!Built.Contains(path)) AssetDatabase.DeleteAsset(path);
            }
        }

        private static void Block(Transform root, Material material, Vector3 position, Vector3 size, float yaw, float tilt)
        {
            Block(root, material, position, size, yaw);
            root.GetChild(root.childCount - 1).localRotation = Quaternion.Euler(tilt, yaw, 0f);
        }

        private const string KitFolder = "Assets/UnitySlotTower/Art/Stage/Quaternius/ZombieKit/";

        /// <summary>
        /// Quaternius の Zombie Apocalypse Kit（CC0）のモデルを、底を 0・中心を offset に置き、
        /// 横幅（x・z の大きいほう）が size になるよう縮める。色は暗い鋼の世界に合わせて彩度と明るさを落としたコピーに替える。
        /// </summary>
        private static void Kit(Transform root, string dir, Dictionary<Material, Material> dark, string name, Vector3 offset,
            float size, float yaw)
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(KitFolder + name + ".fbx");
            if (source == null)
            {
                Debug.LogError($"[SlotTower Setup] 素材が見つからない: {KitFolder}{name}.fbx");
                return;
            }

            var model = (GameObject)Object.Instantiate(source);
            model.name = name;
            var holder = new GameObject(name + " Fit").transform;
            holder.SetParent(root, false);
            model.transform.SetParent(holder, false);
            model.transform.localRotation = Quaternion.Euler(0f, yaw, 0f) * model.transform.localRotation;
            var renderers = model.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return;
            var bounds = renderers[0].bounds;
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            var scale = size / Mathf.Max(0.0001f, Mathf.Max(bounds.size.x, bounds.size.z));
            holder.localScale = Vector3.one * scale;
            holder.localPosition = offset - new Vector3(bounds.center.x, bounds.min.y, bounds.center.z) * scale;
            foreach (var r in renderers)
            {
                var materials = r.sharedMaterials;
                for (var i = 0; i < materials.Length; i++) materials[i] = Darken(dir, dark, materials[i]);
                r.sharedMaterials = materials;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }
        }

        private static Material Darken(string dir, Dictionary<Material, Material> dark, Material source)
        {
            if (source == null) return null;
            if (dark.TryGetValue(source, out var cached)) return cached;
            EnsureFolder(dir + "/Kit");
            var material = LoadOrCreateMaterial($"{dir}/Kit/Dark {source.name}.mat", LitShader);
            var color = source.HasProperty("_BaseColor") ? source.GetColor("_BaseColor")
                : source.HasProperty("_Color") ? source.GetColor("_Color") : Color.white;
            var texture = source.HasProperty("_BaseMap") ? source.GetTexture("_BaseMap")
                : source.HasProperty("_MainTex") ? source.GetTexture("_MainTex") : null;
            // アトラスは彩度を落とした版（ffmpeg で作った Zombie_Atlas_Muted.png）に替える。
            if (texture != null && texture.name == "Zombie_Atlas")
                texture = AssetDatabase.LoadAssetAtPath<Texture2D>(KitFolder + "Zombie_Atlas_Muted.png");
            // 色も彩度を6割落とし、少し暗くする。黄色い車なども鈍い鋼の色になる。
            var luminance = color.r * 0.3f + color.g * 0.59f + color.b * 0.11f;
            var muted = Color.Lerp(color, new Color(luminance, luminance, luminance), 0.6f) * 0.8f;
            muted.a = 1f;
            material.SetTexture("_BaseMap", texture);
            material.SetColor("_BaseColor", muted);
            material.SetFloat("_Smoothness", 0.15f);
            material.SetFloat("_Metallic", 0.1f);
            EditorUtility.SetDirty(material);
            dark[source] = material;
            return material;
        }

        // マスの土台（1×1、厚み 0.1、上面が原点）。
        private static void Slab(Transform root, Material material) =>
            Block(root, material, new Vector3(0f, -0.05f, 0f), new Vector3(1f, 0.1f, 1f), 0f);

        private static void Block(Transform root, Material material, Vector3 position, Vector3 size, float yaw)
        {
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(cube.GetComponent<Collider>());
            cube.name = material.name;
            cube.transform.SetParent(root, false);
            cube.transform.localPosition = position;
            cube.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            cube.transform.localScale = size;
            cube.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        private static GameObject Prefab(string path, System.Action<Transform> build)
        {
            var root = new GameObject(System.IO.Path.GetFileNameWithoutExtension(path));
            try
            {
                build(root.transform);
                Built.Add(path);
                return PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static Material TexturedMaterial(string path, string texture, float smoothness, float metallic)
        {
            var material = LoadOrCreateMaterial(path, LitShader);
            var color = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Textures}{texture}/{texture}_Color.jpg");
            var normalPath = $"{Textures}{texture}/{texture}_NormalGL.jpg";
            if (AssetImporter.GetAtPath(normalPath) is TextureImporter importer && importer.textureType != TextureImporterType.NormalMap)
            {
                importer.textureType = TextureImporterType.NormalMap;
                importer.SaveAndReimport();
            }

            var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);
            if (color == null || normal == null)
            {
                Debug.LogError($"[SlotTower Setup] テクスチャが見つからない: {Textures}{texture}/");
            }

            material.SetTexture("_BaseMap", color);
            material.SetTexture("_BumpMap", normal);
            material.EnableKeyword("_NORMALMAP");
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Metallic", metallic);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material UnlitMaterial(string path, Color color)
        {
            var material = LoadOrCreateMaterial(path, UnlitShader);
            material.SetColor("_BaseColor", color);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material LoadOrCreateMaterial(string path, string shaderName)
        {
            var shader = Shader.Find(shaderName);
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            else if (material.shader != shader)
            {
                material.shader = shader;
            }

            return material;
        }

        private static StageLook LoadOrCreate(string path)
        {
            var look = AssetDatabase.LoadAssetAtPath<StageLook>(path);
            if (look == null)
            {
                look = ScriptableObject.CreateInstance<StageLook>();
                AssetDatabase.CreateAsset(look, path);
            }

            return look;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            var parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
        }
    }
}
