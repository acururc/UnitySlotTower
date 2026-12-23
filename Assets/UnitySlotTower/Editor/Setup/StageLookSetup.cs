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
            var facility = BuildFacility();
            var core = BuildCore();
            var rooftop = BuildRooftop();

            var serialized = new SerializedObject(view);
            var array = serialized.FindProperty("looks");
            array.arraySize = 4;
            array.GetArrayElementAtIndex(0).objectReferenceValue = city;
            array.GetArrayElementAtIndex(1).objectReferenceValue = facility;
            array.GetArrayElementAtIndex(2).objectReferenceValue = core;
            array.GetArrayElementAtIndex(3).objectReferenceValue = rooftop;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            AssetDatabase.SaveAssets();
            var scene = view.gameObject.scene;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[SlotTower Setup] 舞台の見た目（city・facility・core・rooftop）を作って BattleFieldView につないだ（spec 022）。");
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
            // spec 031 FR-002: 見せ場の後に道へ倒れるビル。手前の列が道を隠しすぎない高さにする。
            look.collapseBuildings = new[]
            {
                Piece(dir, "Collapse 2x1 A", 2, 1, root => Ruin(root, wall, glowDim, 2f, 1f, 1.1f, 8)),
                Piece(dir, "Collapse 2x1 B", 2, 1, root => Ruin(root, wall, glowDim, 2f, 1f, 1.35f, 9)),
                Piece(dir, "Collapse 2x1 C", 2, 1, root => Ruin(root, wall, glowDim, 2f, 1f, 0.95f, 10)),
            };
            // 崩れた後: 外側の列は折れた建物の根元と倒れた壁、埋まった道の高台は低いがれき（駒と光を隠さない高さ）。
            look.collapsedBlockedPieces = new[]
            {
                Piece(dir, "Ruins 2x1 A", 2, 1, root =>
                {
                    Lot(root, lot, 2, 1);
                    Block(root, wall, new Vector3(-0.55f, 0.24f, 0.1f), new Vector3(0.7f, 0.48f, 0.6f), 0f);
                    Block(root, wall, new Vector3(0.35f, 0.2f, 0.05f), new Vector3(0.95f, 0.14f, 0.7f), 8f, 16f);
                    Block(root, rubble, new Vector3(0.75f, 0.12f, -0.25f), new Vector3(0.32f, 0.24f, 0.28f), 30f);
                    Block(root, rubble, new Vector3(-0.1f, 0.1f, -0.3f), new Vector3(0.3f, 0.2f, 0.22f), -20f);
                    Block(root, steel, new Vector3(0.1f, 0.35f, 0.2f), new Vector3(0.05f, 0.7f, 0.05f), 0f, 25f);
                }),
                Piece(dir, "Ruins 2x1 B", 2, 1, root =>
                {
                    Lot(root, lot, 2, 1);
                    Block(root, wall, new Vector3(0.5f, 0.18f, 0.12f), new Vector3(0.8f, 0.36f, 0.55f), 0f);
                    Block(root, wall, new Vector3(-0.4f, 0.18f, 0f), new Vector3(0.9f, 0.14f, 0.75f), -10f, -14f);
                    Block(root, glowDim, new Vector3(0.5f, 0.24f, -0.16f), new Vector3(0.4f, 0.05f, 0.01f), 0f);
                    Block(root, rubble, new Vector3(0f, 0.12f, -0.25f), new Vector3(0.34f, 0.24f, 0.3f), 15f);
                    Block(root, rubble, new Vector3(-0.85f, 0.09f, 0.25f), new Vector3(0.24f, 0.18f, 0.24f), 40f);
                }),
            };
            look.rubbleModels = new[]
            {
                Prefab(dir + "/Rubble Tile A.prefab", root =>
                {
                    Block(root, wall, new Vector3(-0.12f, 0.002f, 0.1f), new Vector3(0.62f,  0.016f, 0.5f), 14f);
                    Block(root, rubble, new Vector3(0.34f, 0.06f, 0.34f), new Vector3(0.24f, 0.14f, 0.2f), 28f, 12f);
                    Block(root, rubble, new Vector3(0.36f, 0.04f, -0.34f), new Vector3(0.18f, 0.09f, 0.16f), -20f);
                }),
                Prefab(dir + "/Rubble Tile B.prefab", root =>
                {
                    Block(root, wall, new Vector3(0.1f, 0.002f, -0.08f), new Vector3(0.55f,  0.016f, 0.6f), -22f);
                    Block(root, rubble, new Vector3(-0.35f, 0.07f, 0.33f), new Vector3(0.22f, 0.16f, 0.24f), 40f, -10f);
                    Block(root, steel, new Vector3(0f, 0.06f, 0.38f), new Vector3(0.6f, 0.035f, 0.035f), 12f);
                }),
                Prefab(dir + "/Rubble Tile C.prefab", root =>
                {
                    Block(root, wall, new Vector3(0.18f, 0.002f, 0.14f), new Vector3(0.5f,  0.016f, 0.45f), 33f);
                    Block(root, rubble, new Vector3(-0.34f, 0.05f, -0.32f), new Vector3(0.24f, 0.12f, 0.2f), 10f, 8f);
                    Block(root, rubble, new Vector3(-0.3f, 0.05f, 0.36f), new Vector3(0.16f, 0.1f, 0.18f), 55f);
                }),
            };
            look.dustMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/UnitySlotTower/Art/VFX/Red7 Smoke.mat");
            EditorUtility.SetDirty(look);
            DeleteStalePrefabs(dir);
            return look;
        }

        // 機械の施設（D-04 ステージ4〜7）。AI の工場の床: 通路は暗い縞鋼板、高台は明るい鋼の台。通れないエリアは機械・コンテナ・配管、
        // マップの外は通路で区切った機械の区画（塔・タンク・壁）。都市と同じ配置の仕組み（D-06・D-07）を使う。
        private static StageLook BuildFacility()
        {
            var dir = Folder + "/Facility";
            EnsureFolder(dir);
            Built.Clear();
            var floor = TexturedMaterial(dir + "/Facility Floor.mat", "DiamondPlate008C", 0.35f, 0.5f);
            var deck = TexturedMaterial(dir + "/Facility Deck.mat", "MetalPlates013", 0.35f, 0.5f);
            var outerGround = TexturedMaterial(dir + "/Facility Outer Ground.mat", "MetalPlates013", 0.2f, 0.4f);
            outerGround.SetColor("_BaseColor", new Color(0.13f, 0.14f, 0.17f));
            var lot = TexturedMaterial(dir + "/Facility Lot.mat", "DiamondPlate008C", 0.2f, 0.4f);
            lot.SetColor("_BaseColor", new Color(0.22f, 0.24f, 0.28f));
            var hull = TexturedMaterial(dir + "/Facility Hull.mat", "MetalPlates013", 0.3f, 0.6f);
            hull.SetColor("_BaseColor", new Color(0.36f, 0.4f, 0.47f));
            var hullDark = TexturedMaterial(dir + "/Facility Hull Dark.mat", "MetalPlates013", 0.3f, 0.6f);
            hullDark.SetColor("_BaseColor", new Color(0.2f, 0.22f, 0.27f));
            var glow = UnlitMaterial(dir + "/Facility Cyan Light.mat", Cyan);
            var glowDim = UnlitMaterial(dir + "/Facility Cyan Light Dim.mat", Cyan * 0.55f);
            var enemyGlow = UnlitMaterial(dir + "/Facility Gate Light.mat", new Color(1f, 0.25f, 0.2f));
            var enemyDim = UnlitMaterial(dir + "/Facility Gate Light Dim.mat", new Color(0.45f, 0.08f, 0.07f));
            var converted = new Dictionary<Material, Material>();
            System.Action<Transform, string, Vector3, float, float> kit = (root, name, offset, size, yaw) =>
                Fit(root, SciFiFolder, name, offset, size, yaw, source => SciFiMaterial(dir, converted, source, glowDim));

            // マップの中の通れないエリア（高さはマスの幅の1倍まで、FR-005）。土台は暗い縞鋼板。
            var blocked = new List<StagePiece>
            {
                Piece(dir, "Blocked 1x1 Crates", 1, 1, root =>
                {
                    Lot(root, lot, 1, 1);
                    kit(root, "Prop_Crate3", new Vector3(-0.12f, 0f, 0.1f), 0.5f, 10f);
                    kit(root, "Prop_Crate4", new Vector3(0.22f, 0f, -0.2f), 0.32f, -20f);
                }),
                Piece(dir, "Blocked 1x1 Barrels", 1, 1, root =>
                {
                    Lot(root, lot, 1, 1);
                    kit(root, "Prop_Barrel_Large", new Vector3(-0.18f, 0f, 0.15f), 0.34f, 0f);
                    kit(root, "Prop_Barrel_Large", new Vector3(0.2f, 0f, 0.1f), 0.34f, 70f);
                    kit(root, "Prop_Clamp", new Vector3(0f, 0f, -0.25f), 0.35f, 30f);
                }),
                Piece(dir, "Blocked 1x1 Terminal", 1, 1, root =>
                {
                    Lot(root, lot, 1, 1);
                    kit(root, "Prop_Computer", new Vector3(0f, 0f, 0.1f), 0.42f, 180f);
                    kit(root, "Prop_Cable_1", new Vector3(0.1f, 0f, -0.2f), 0.45f, 0f);
                }),
                Piece(dir, "Blocked 2x1 Chest", 2, 1, root =>
                {
                    Lot(root, lot, 2, 1);
                    kit(root, "Prop_Chest", new Vector3(-0.3f, 0f, 0f), 1.1f, 0f);
                    kit(root, "Prop_Crate3", new Vector3(0.65f, 0f, 0.05f), 0.45f, 15f);
                }),
                Piece(dir, "Blocked 2x1 Pipes", 2, 1, root =>
                {
                    Lot(root, lot, 2, 1);
                    kit(root, "Prop_PipeHolder", Vector3.zero, 1.9f, 0f);
                }),
                Piece(dir, "Blocked 1x2 Pipes", 1, 2, root =>
                {
                    Lot(root, lot, 1, 2);
                    kit(root, "Prop_PipeHolder", Vector3.zero, 1.9f, 90f);
                }),
                Piece(dir, "Blocked 3x1 Wall", 3, 1, root =>
                {
                    Lot(root, lot, 3, 1);
                    Bulkhead(root, hull, hullDark, glowDim, 2.8f, false);
                    kit(root, "Prop_Barrel_Large", new Vector3(1.15f, 0f, -0.3f), 0.28f, 0f);
                }),
                Piece(dir, "Blocked 1x3 Wall", 1, 3, root =>
                {
                    Lot(root, lot, 1, 3);
                    Bulkhead(root, hull, hullDark, glowDim, 2.8f, true);
                    kit(root, "Prop_Crate4", new Vector3(-0.3f, 0f, -1.1f), 0.28f, 20f);
                }),
                Piece(dir, "Blocked 2x2 Fan", 2, 2, root =>
                {
                    Lot(root, lot, 2, 2);
                    // 冷却ファンの台: 低い箱の上にファン、手前の面にシアンの帯。
                    Block(root, hull, new Vector3(0f, 0.2f, 0f), new Vector3(1.7f, 0.4f, 1.7f), 0f);
                    kit(root, "Prop_Fan_Small", new Vector3(0f, 0.4f, 0f), 1.4f, 0f);
                    Block(root, glowDim, new Vector3(0f, 0.25f, -0.856f), new Vector3(1.2f, 0.04f, 0.01f), 0f);
                }),
                Piece(dir, "Blocked 2x2 Machine", 2, 2, root =>
                {
                    Lot(root, lot, 2, 2);
                    // 止まった機械: 段の付いた箱と、上の通気口、横の配管。
                    Block(root, hullDark, new Vector3(0f, 0.3f, 0.1f), new Vector3(1.6f, 0.6f, 1.4f), 0f);
                    Block(root, hull, new Vector3(-0.3f, 0.75f, 0.25f), new Vector3(0.8f, 0.3f, 0.8f), 0f);
                    kit(root, "Prop_Vent_Big", new Vector3(0.45f, 0.6f, 0f), 0.6f, 90f);
                    kit(root, "Prop_Barrel_Large", new Vector3(0.65f, 0f, -0.65f), 0.3f, 0f);
                    Block(root, glowDim, new Vector3(-0.3f, 0.6f, -0.156f), new Vector3(0.6f, 0.04f, 0.01f), 0f);
                }),
            };

            // 通路の外の区画: 大きな機械の箱・タンク・柱・壁。奥のほど映る地面の先にあり、高いものが奥からのぞく。
            var far = new List<StagePiece>
            {
                Piece(dir, "Plant 1x1 Low", 1, 1, root => Machine(root, hull, glowDim, 1f, 1f, 1.1f, 1)),
                Piece(dir, "Plant 2x1 Low", 2, 1, root => Machine(root, hull, glowDim, 2f, 1f, 1.4f, 2)),
                Piece(dir, "Plant 1x2 Mid", 1, 2, root => Machine(root, hullDark, glowDim, 1f, 2f, 2.2f, 3)),
                Piece(dir, "Plant 2x2 Mid", 2, 2, root => Machine(root, hull, glowDim, 2f, 2f, 2.6f, 4)),
                Piece(dir, "Plant 2x2 Tower", 2, 2, root => Machine(root, hullDark, glowDim, 2f, 2f, 4.6f, 5)),
                Piece(dir, "Plant 1x1 Column", 1, 1, root => kit(root, "Column_Hollow", Vector3.zero, 0.85f, 0f)),
                Piece(dir, "Plant 2x2 Big Column", 2, 2, root => kit(root, "Column_Large_Straight", Vector3.zero, 1.4f, 0f)),
                Piece(dir, "Plant 1x1 Pipes", 1, 1, root => kit(root, "Column_Pipes", Vector3.zero, 0.8f, 0f)),
                Piece(dir, "Plant 2x2 Tanks", 2, 2, root =>
                {
                    kit(root, "Prop_Barrel_Large", new Vector3(-0.45f, 0f, 0.4f), 0.95f, 0f);
                    kit(root, "Prop_Barrel_Large", new Vector3(0.45f, 0f, -0.3f), 0.85f, 90f);
                }),
                Piece(dir, "Plant 2x1 Wall", 2, 1, root => kit(root, "WallWindow_Straight", Vector3.zero, 1.9f, 90f)),
                Piece(dir, "Plant 2x1 Broken Wall", 2, 1, root => kit(root, "WallBand_Straight_Broken", Vector3.zero, 1.9f, 90f)),
                Piece(dir, "Plant 2x1 Gate", 2, 1, root => kit(root, "Door_Frame_Square", Vector3.zero, 1.9f, 0f)),
            };

            // 通路にまばらに置く物（床の照明・木箱・配線）。
            var street = new List<GameObject>
            {
                Prefab(dir + "/Aisle Light.prefab", root =>
                {
                    kit(root, "Prop_Light_Floor", Vector3.zero, 0.5f, 0f);
                    PointLight(root, new Vector3(0f, 0.5f, 0f), new Color(0.55f, 0.85f, 1f), 2.2f, 2.2f);
                }),
                Prefab(dir + "/Aisle Crates.prefab", root =>
                {
                    kit(root, "Prop_Crate3", new Vector3(-0.1f, 0f, 0.1f), 0.4f, 20f);
                    kit(root, "Prop_Crate4", new Vector3(0.2f, 0f, -0.15f), 0.3f, -10f);
                }),
                Prefab(dir + "/Aisle Cable.prefab", root => kit(root, "Prop_Cable_3", Vector3.zero, 0.9f, 0f)),
                Prefab(dir + "/Aisle Vent.prefab", root => kit(root, "Prop_Vent_Big", Vector3.zero, 0.8f, 0f)),
            };

            // マップのすぐ周り（1マス）: 低い物の塊。
            var near = new List<StagePiece>
            {
                Piece(dir, "Near 1x1 Crates", 1, 1, root =>
                {
                    kit(root, "Prop_Crate3", new Vector3(-0.1f, 0f, 0.1f), 0.45f, 12f);
                    kit(root, "Prop_Crate4", new Vector3(0.25f, 0f, -0.2f), 0.3f, -15f);
                }),
                Piece(dir, "Near 1x1 Barrels", 1, 1, root =>
                {
                    kit(root, "Prop_Barrel_Large", new Vector3(-0.15f, 0f, 0.1f), 0.3f, 0f);
                    kit(root, "Prop_Barrel_Large", new Vector3(0.2f, 0f, -0.1f), 0.3f, 50f);
                }),
                Piece(dir, "Near 1x1 Terminal", 1, 1, root => kit(root, "Prop_AccessPoint", new Vector3(0f, 0f, 0f), 0.6f, 90f)),
                Piece(dir, "Near 2x1 Chest", 2, 1, root => kit(root, "Prop_Chest", Vector3.zero, 1f, 5f)),
                Piece(dir, "Near 2x1 Cables", 2, 1, root =>
                {
                    kit(root, "Prop_Cable_1", new Vector3(-0.4f, 0f, 0f), 0.7f, 90f);
                    kit(root, "Prop_ItemHolder", new Vector3(0.45f, 0f, 0f), 0.6f, 0f);
                }),
                Piece(dir, "Near 2x2 Machine", 2, 2, root =>
                {
                    Block(root, hullDark, new Vector3(0f, 0.2f, 0f), new Vector3(1.4f, 0.4f, 1.2f), 0f);
                    kit(root, "Prop_Fan_Small", new Vector3(0f, 0.4f, 0f), 1f, 0f);
                }),
            };

            // P-01: 出現地点は機械側の扉（赤い光の枠）、本拠地は革命軍が持ち込んだ木箱と鋼板の砦とシアンの見張り台。
            var spawn = Prefab(dir + "/Facility Spawn Gate.prefab", root =>
            {
                Lot(root, hullDark, 1, 1);
                kit(root, "Door_Frame_SquareTall", new Vector3(0f, 0f, 0.05f), 0.95f, 0f);
                Block(root, enemyDim, new Vector3(0f, 0.4f, 0.06f), new Vector3(0.6f, 0.78f, 0.02f), 0f);
                Block(root, enemyGlow, new Vector3(0f, 0.86f, -0.02f), new Vector3(0.6f, 0.04f, 0.01f), 0f);
            });
            var goal = Prefab(dir + "/Facility Base.prefab", root =>
            {
                Lot(root, deck, 1, 1);
                kit(root, "Prop_Crate3", new Vector3(-0.32f, 0f, -0.3f), 0.3f, 10f);
                kit(root, "Prop_Crate3", new Vector3(0.32f, 0f, -0.3f), 0.3f, -12f);
                Block(root, hull, new Vector3(-0.38f, 0.14f, 0.1f), new Vector3(0.12f, 0.28f, 0.6f), 0f);
                Block(root, hull, new Vector3(0.38f, 0.14f, 0.1f), new Vector3(0.12f, 0.28f, 0.6f), 0f);
                Block(root, hullDark, new Vector3(0f, 0.4f, 0.15f), new Vector3(0.34f, 0.8f, 0.34f), 0f);
                Block(root, glow, new Vector3(0f, 0.84f, 0.15f), new Vector3(0.38f, 0.06f, 0.38f), 0f);
            });

            var look = LoadOrCreate(Folder + "/Facility.asset");
            look.themeId = "facility";
            look.groundColor = new Color(0.62f, 0.66f, 0.72f);
            // 鋼板のテクスチャの錆の茶色を青みに寄せる（D-05 暗い鋼）。
            look.highGroundColor = new Color(0.74f, 0.88f, 1f);
            look.blockedColor = new Color(0.16f, 0.17f, 0.2f);
            look.gridColor = new Color(0.05f, 0.06f, 0.08f);
            look.groundMaterial = floor;
            look.highGroundMaterial = deck;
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
            look.streetPropChance = 0.2f;
            look.cityBlockX = 4;
            look.cityBlockZ = 3;
            look.cityExtraRows = 6;
            look.cityKeep = 0.9f;
            look.tileTintVariation = 0.05f;
            look.highEdgeMaterial = glowDim;
            look.highEdgeWidth = 0.035f;
            look.backgroundColor = new Color(0.015f, 0.022f, 0.032f);
            EditorUtility.SetDirty(look);
            DeleteStalePrefabs(dir);
            return look;
        }

        // AI の中枢（D-04 ステージ8）。施設より暗く磨かれた床、整然と並ぶサーバーの列、奥にそびえる演算塔。差し色はシアンを多めに。
        private static StageLook BuildCore()
        {
            var dir = Folder + "/Core";
            EnsureFolder(dir);
            Built.Clear();
            // 2026-12-09 ユーザー「近未来感が強い、もう少し荒廃した世界に」: 青く磨いた床と白い光をやめ、錆の見える鈍い鋼と
            // まばらな光に。サーバーは倒れたり欠けたりして、がれきが散る。
            // マスの色は StageLook の groundColor・highGroundColor が掛かる（マテリアルは白のまま）。
            var floor = TexturedMaterial(dir + "/Core Floor.mat", "MetalPlates013", 0.3f, 0.5f);
            var deck = TexturedMaterial(dir + "/Core Deck.mat", "Concrete031", 0.2f, 0f);
            var outerGround = TexturedMaterial(dir + "/Core Outer Ground.mat", "Concrete031", 0.1f, 0f);
            outerGround.SetColor("_BaseColor", new Color(0.09f, 0.09f, 0.1f));
            var lot = TexturedMaterial(dir + "/Core Lot.mat", "MetalPlates013", 0.2f, 0.4f);
            lot.SetColor("_BaseColor", new Color(0.1f, 0.1f, 0.11f));
            var rack = TexturedMaterial(dir + "/Core Rack.mat", "MetalPlates013", 0.25f, 0.5f);
            rack.SetColor("_BaseColor", new Color(0.3f, 0.3f, 0.32f));
            var trim = TexturedMaterial(dir + "/Core Trim.mat", "MetalPlates013", 0.25f, 0.5f);
            trim.SetColor("_BaseColor", new Color(0.46f, 0.46f, 0.48f));
            var debris = TexturedMaterial(dir + "/Core Debris.mat", "Concrete031", 0.1f, 0f);
            debris.SetColor("_BaseColor", new Color(0.32f, 0.32f, 0.33f));
            var glow = UnlitMaterial(dir + "/Core Cyan Light.mat", Cyan * 0.85f);
            var glowDim = UnlitMaterial(dir + "/Core Cyan Light Dim.mat", Cyan * 0.4f);
            var enemyGlow = UnlitMaterial(dir + "/Core Gate Light.mat", new Color(1f, 0.25f, 0.2f));
            var enemyDim = UnlitMaterial(dir + "/Core Gate Light Dim.mat", new Color(0.45f, 0.08f, 0.07f));
            var converted = new Dictionary<Material, Material>();
            var darkened = new Dictionary<Material, Material>();
            System.Action<Transform, string, Vector3, float, float> kit = (root, name, offset, size, yaw) =>
                Fit(root, SciFiFolder, name, offset, size, yaw, source => SciFiMaterial(dir, converted, source, glowDim));
            System.Action<Transform, string, Vector3, float, float> junk = (root, name, offset, size, yaw) =>
                Kit(root, dir, darkened, name, offset, size, yaw);
            // 光は暗いものが多く、ところどころだけ明るい（多くは消えている、Rack の lit）。
            var leds = new[] { glowDim, glowDim, glow };

            // マップの中の通れないエリア: 壊れたサーバーの列（高さはマスの幅以下、FR-005）。
            var blocked = new List<StagePiece>
            {
                Piece(dir, "Blocked 1x1 Server", 1, 1, root =>
                {
                    Lot(root, lot, 1, 1);
                    Rack(root, rack, trim, leds, new Vector3(0f, 0f, 0.1f), 0.7f, 0.6f, 0.8f, 11, 0.35f, 3f);
                    Debris(root, debris, new Vector3(0.1f, 0f, -0.3f), 0.25f, 4, 11);
                }),
                Piece(dir, "Blocked 1x1 Console", 1, 1, root =>
                {
                    Lot(root, lot, 1, 1);
                    // 台の上の端末は人影に見えるので、低い操作卓にする。
                    Console(root, rack, trim, glowDim, new Vector3(0f, 0f, 0.05f), 0.8f);
                    kit(root, "Prop_Cable_1", new Vector3(0.25f, 0f, -0.32f), 0.35f, 0f);
                    Debris(root, debris, new Vector3(-0.25f, 0f, -0.3f), 0.15f, 3, 12);
                }),
                Piece(dir, "Blocked 1x1 Wreck", 1, 1, root =>
                {
                    Lot(root, lot, 1, 1);
                    Toppled(root, rack, trim, new Vector3(0f, 0f, 0.05f), 0.8f, 0.5f, 25f);
                    Debris(root, debris, Vector3.zero, 0.4f, 6, 13);
                }),
                Piece(dir, "Blocked 2x1 Servers", 2, 1, root =>
                {
                    Lot(root, lot, 2, 1);
                    Rack(root, rack, trim, leds, new Vector3(-0.45f, 0f, 0f), 0.8f, 0.6f, 0.85f, 21, 0.4f, -2f);
                    Toppled(root, rack, trim, new Vector3(0.5f, 0f, -0.05f), 0.85f, 0.55f, -15f);
                    Debris(root, debris, new Vector3(0.3f, 0f, 0f), 0.4f, 5, 21);
                }),
                Piece(dir, "Blocked 1x2 Servers", 1, 2, root =>
                {
                    Lot(root, lot, 1, 2);
                    Rack(root, rack, trim, leds, new Vector3(0f, 0f, 0.45f), 0.7f, 0.8f, 0.8f, 31, 0.35f, 4f);
                    Rack(root, rack, trim, leds, new Vector3(0f, 0f, -0.45f), 0.7f, 0.8f, 0.55f, 32, 0f, -6f);
                    Debris(root, debris, new Vector3(0f, 0f, -0.1f), 0.35f, 5, 31);
                }),
                Piece(dir, "Blocked 3x1 Servers", 3, 1, root =>
                {
                    Lot(root, lot, 3, 1);
                    Rack(root, rack, trim, leds, new Vector3(-0.95f, 0f, 0f), 0.85f, 0.6f, 0.85f, 41, 0.35f, 0f);
                    Debris(root, debris, new Vector3(0f, 0f, 0f), 0.45f, 8, 42);
                    junk(root, "CinderBlock", new Vector3(0.1f, 0f, 0.15f), 0.3f, 20f);
                    Rack(root, rack, trim, leds, new Vector3(0.95f, 0f, 0f), 0.85f, 0.6f, 0.7f, 43, 0.3f, -4f);
                }),
                Piece(dir, "Blocked 1x3 Servers", 1, 3, root =>
                {
                    Lot(root, lot, 1, 3);
                    Rack(root, rack, trim, leds, new Vector3(0f, 0f, 0.95f), 0.7f, 0.85f, 0.85f, 51, 0.35f, 2f);
                    Toppled(root, rack, trim, new Vector3(0f, 0f, 0f), 0.8f, 0.6f, 80f);
                    Rack(root, rack, trim, leds, new Vector3(0f, 0f, -0.95f), 0.7f, 0.85f, 0.6f, 53, 0f, -3f);
                    Debris(root, debris, new Vector3(0f, 0f, -0.4f), 0.35f, 5, 53);
                }),
                Piece(dir, "Blocked 2x2 Data Core", 2, 2, root =>
                {
                    Lot(root, lot, 2, 2);
                    // 折れた演算の核: 段の付いた台に、根元だけ残った柱と、倒れた上半分。光は根元の輪だけ。
                    Block(root, trim, new Vector3(0f, 0.1f, 0f), new Vector3(1.6f, 0.2f, 1.6f), 0f);
                    Block(root, rack, new Vector3(0f, 0.25f, 0f), new Vector3(1.2f, 0.1f, 1.2f), 45f);
                    Block(root, rack, new Vector3(0f, 0.5f, 0.1f), new Vector3(0.32f, 0.45f, 0.32f), 45f, 6f);
                    Block(root, glowDim, new Vector3(0f, 0.42f, 0.1f), new Vector3(0.36f, 0.04f, 0.36f), 45f);
                    Block(root, rack, new Vector3(0.45f, 0.42f, -0.35f), new Vector3(0.3f, 0.28f, 0.75f), 30f, 12f);
                    Debris(root, debris, new Vector3(-0.3f, 0.2f, -0.3f), 0.45f, 7, 61);
                    kit(root, "Prop_Cable_1", new Vector3(-0.6f, 0.2f, 0.55f), 0.5f, 135f);
                }),
                Piece(dir, "Blocked 2x2 Cooling", 2, 2, root =>
                {
                    Lot(root, lot, 2, 2);
                    Block(root, rack, new Vector3(0f, 0.2f, 0f), new Vector3(1.7f, 0.4f, 1.7f), 0f);
                    kit(root, "Prop_Fan_Small", new Vector3(0.1f, 0.4f, 0.05f), 1.3f, 17f);
                    junk(root, "Pipes", new Vector3(-0.55f, 0.4f, -0.4f), 0.7f, 40f);
                    Debris(root, debris, new Vector3(0.4f, 0f, -0.75f), 0.3f, 4, 71);
                }),
            };

            // 外の区画: 上が崩れたサーバー塔と、途中で折れた演算塔。窓のような光はまばら。
            var far = new List<StagePiece>
            {
                Piece(dir, "Tower 1x1 Low", 1, 1, root => Ruin(root, rack, glowDim, 1f, 1f, 1.1f, 81)),
                Piece(dir, "Tower 2x1 Low", 2, 1, root => Ruin(root, rack, glowDim, 2f, 1f, 1.5f, 82)),
                Piece(dir, "Tower 1x2 Mid", 1, 2, root => Ruin(root, rack, glowDim, 1f, 2f, 2.3f, 83)),
                Piece(dir, "Tower 2x2 Mid", 2, 2, root => Ruin(root, rack, glow, 2f, 2f, 2.9f, 84)),
                Piece(dir, "Tower 2x2 High", 2, 2, root => Ruin(root, rack, glowDim, 2f, 2f, 4.6f, 85)),
                Piece(dir, "Tower 2x2 Broken Spire", 2, 2, root => BrokenSpire(root, rack, trim, glowDim, 4.2f)),
                Piece(dir, "Tower 2x1 Broken Wall", 2, 1, root => kit(root, "WallBand_Straight_Broken", Vector3.zero, 1.9f, 90f)),
                Piece(dir, "Tower 2x2 Rubble", 2, 2, root =>
                {
                    Toppled(root, rack, trim, new Vector3(-0.3f, 0f, 0.2f), 1.4f, 0.8f, 30f);
                    Debris(root, debris, Vector3.zero, 0.8f, 10, 86);
                }),
            };

            // 通路にまばらに置く物（消えかけの床の照明・配線・がれき）。
            var street = new List<GameObject>
            {
                Prefab(dir + "/Aisle Light.prefab", root =>
                {
                    kit(root, "Prop_Light_Floor", Vector3.zero, 0.5f, 0f);
                    PointLight(root, new Vector3(0f, 0.5f, 0f), new Color(0.55f, 0.85f, 1f), 2f, 1.4f);
                }),
                Prefab(dir + "/Aisle Cable.prefab", root => kit(root, "Prop_Cable_3", Vector3.zero, 0.9f, 0f)),
                Prefab(dir + "/Aisle Debris.prefab", root => Debris(root, debris, Vector3.zero, 0.35f, 5, 91)),
            };

            // マップのすぐ周り（1マス）: 低い壊れたサーバー・がれき・配線。
            var near = new List<StagePiece>
            {
                Piece(dir, "Near 1x1 Server", 1, 1, root => Rack(root, rack, trim, leds, Vector3.zero, 0.7f, 0.6f, 0.55f, 71, 0.2f, 5f)),
                Piece(dir, "Near 1x1 Console", 1, 1, root => Console(root, rack, trim, glowDim, Vector3.zero, 0.75f)),
                Piece(dir, "Near 1x1 Debris", 1, 1, root =>
                {
                    Debris(root, debris, Vector3.zero, 0.4f, 6, 72);
                    junk(root, "CinderBlock", new Vector3(0.2f, 0f, 0.15f), 0.3f, 35f);
                }),
                Piece(dir, "Near 2x1 Wreck", 2, 1, root =>
                {
                    Toppled(root, rack, trim, new Vector3(-0.2f, 0f, 0f), 0.9f, 0.5f, 10f);
                    Debris(root, debris, new Vector3(0.5f, 0f, 0f), 0.35f, 5, 73);
                }),
                Piece(dir, "Near 2x1 Cables", 2, 1, root =>
                {
                    kit(root, "Prop_Cable_1", new Vector3(-0.4f, 0f, 0f), 0.7f, 90f);
                    junk(root, "Pipes", new Vector3(0.45f, 0f, 0f), 0.7f, 15f);
                }),
            };

            // P-01: 出現地点は中枢の扉（赤い光の枠）、本拠地は革命軍が持ち込んだ木箱と鋼板の砦とシアンの見張り台（施設と同じ形）。
            var spawn = Prefab(dir + "/Core Spawn Gate.prefab", root =>
            {
                Lot(root, rack, 1, 1);
                kit(root, "Door_Frame_SquareTall", new Vector3(0f, 0f, 0.05f), 0.95f, 0f);
                Block(root, enemyDim, new Vector3(0f, 0.4f, 0.06f), new Vector3(0.6f, 0.78f, 0.02f), 0f);
                Block(root, enemyGlow, new Vector3(0f, 0.86f, -0.02f), new Vector3(0.6f, 0.04f, 0.01f), 0f);
                Block(root, enemyGlow, new Vector3(0f, 0.005f, -0.35f), new Vector3(0.7f, 0.01f, 0.04f), 0f);
            });
            var goal = Prefab(dir + "/Core Base.prefab", root =>
            {
                Lot(root, deck, 1, 1);
                kit(root, "Prop_Crate3", new Vector3(-0.32f, 0f, -0.3f), 0.3f, 10f);
                kit(root, "Prop_Crate3", new Vector3(0.32f, 0f, -0.3f), 0.3f, -12f);
                Block(root, trim, new Vector3(-0.38f, 0.14f, 0.1f), new Vector3(0.12f, 0.28f, 0.6f), 0f);
                Block(root, trim, new Vector3(0.38f, 0.14f, 0.1f), new Vector3(0.12f, 0.28f, 0.6f), 0f);
                Block(root, rack, new Vector3(0f, 0.4f, 0.15f), new Vector3(0.34f, 0.8f, 0.34f), 0f);
                Block(root, glow, new Vector3(0f, 0.84f, 0.15f), new Vector3(0.38f, 0.06f, 0.38f), 0f);
            });

            var look = LoadOrCreate(Folder + "/Core.asset");
            look.themeId = "core";
            look.groundColor = new Color(0.7f, 0.72f, 0.76f);
            look.highGroundColor = new Color(0.66f, 0.7f, 0.76f);
            look.blockedColor = new Color(0.1f, 0.1f, 0.11f);
            look.gridColor = new Color(0.04f, 0.04f, 0.05f);
            look.groundMaterial = floor;
            look.highGroundMaterial = deck;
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
            look.streetPropChance = 0.25f;
            // ユーザー「奥の背景が規則的に並びすぎ」: 通りを帯ごとにずらして途切れさせ、建物の向き・高さを揺らす。
            look.cityBlockX = 4;
            look.cityBlockZ = 3;
            look.cityExtraRows = 6;
            look.cityKeep = 0.8f;
            look.cityIrregular = 0.8f;
            look.tileTintVariation = 0.07f;
            look.highEdgeMaterial = glowDim;
            look.highEdgeWidth = 0.035f;
            look.backgroundColor = new Color(0.012f, 0.013f, 0.016f);
            EditorUtility.SetDirty(look);
            DeleteStalePrefabs(dir);
            return look;
        }

        // ビルの屋上（spec 031 FR-007、ステージ3）。置けるのは屋上の床（高台）だけ。通れないマスは室外機・天窓・ダクト。
        // マップの外は outerDrop だけ下にあり、崩れた都市の暗い街並みが見下ろせる。都市の素材と建物を使う。
        private static StageLook BuildRooftop()
        {
            var dir = Folder + "/Rooftop";
            EnsureFolder(dir);
            Built.Clear();
            var city = AssetDatabase.LoadAssetAtPath<StageLook>(Folder + "/City.asset");
            var roof = TexturedMaterial(dir + "/Rooftop Floor.mat", "Concrete031", 0.2f, 0f);
            var lot = TexturedMaterial(dir + "/Rooftop Lot.mat", "Concrete031", 0.05f, 0f);
            lot.SetColor("_BaseColor", new Color(0.24f, 0.25f, 0.28f));
            var steel = TexturedMaterial(dir + "/Rooftop Steel.mat", "MetalPlates013", 0.35f, 0.6f);
            steel.SetColor("_BaseColor", new Color(0.4f, 0.43f, 0.48f));
            var dark = TexturedMaterial(dir + "/Rooftop Dark.mat", "MetalPlates013", 0.2f, 0.4f);
            dark.SetColor("_BaseColor", new Color(0.14f, 0.15f, 0.18f));
            var wall = TexturedMaterial(dir + "/Rooftop Building Wall.mat", "Concrete031", 0.05f, 0f);
            wall.SetColor("_BaseColor", new Color(0.2f, 0.21f, 0.24f));
            var glow = UnlitMaterial(dir + "/Rooftop Cyan Light.mat", Cyan);
            var glowDim = UnlitMaterial(dir + "/Rooftop Cyan Light Dim.mat", Cyan * 0.4f);
            var enemyGlow = UnlitMaterial(dir + "/Rooftop Gate Light.mat", new Color(1f, 0.25f, 0.2f));

            // 室外機: 鋼の箱の上に暗い丸いファン。
            System.Action<Transform, Vector3, float> unit = (root, center, width) =>
            {
                Block(root, steel, center + new Vector3(0f, 0.22f, 0f), new Vector3(width, 0.44f, 0.6f), 0f);
                Block(root, dark, center + new Vector3(0f, 0.45f, 0f), new Vector3(width * 0.6f, 0.02f, width * 0.6f), 0f);
                Block(root, dark, center + new Vector3(0f, 0.45f, 0f), new Vector3(width * 0.6f, 0.021f, width * 0.6f), 45f);
                Block(root, steel, center + new Vector3(0f, 0.47f, 0f), new Vector3(width * 0.55f, 0.02f, 0.06f), 30f);
                Block(root, steel, center + new Vector3(0f, 0.47f, 0f), new Vector3(width * 0.55f, 0.02f, 0.06f), 120f);
            };
            var blocked = new List<StagePiece>
            {
                Piece(dir, "Blocked 1x1 Air Unit", 1, 1, root =>
                {
                    Lot(root, lot, 1, 1);
                    unit(root, Vector3.zero, 0.66f);
                }),
                Piece(dir, "Blocked 1x1 Skylight", 1, 1, root =>
                {
                    Lot(root, lot, 1, 1);
                    Block(root, steel, new Vector3(0f, 0.08f, 0f), new Vector3(0.84f, 0.16f, 0.84f), 0f);
                    Block(root, glowDim, new Vector3(0f, 0.17f, 0f), new Vector3(0.7f, 0.02f, 0.7f), 0f);
                    Block(root, steel, new Vector3(0f, 0.18f, 0f), new Vector3(0.05f, 0.03f, 0.72f), 0f);
                    Block(root, steel, new Vector3(0f, 0.18f, 0f), new Vector3(0.72f, 0.03f, 0.05f), 0f);
                }),
                Piece(dir, "Blocked 1x2 Air Units", 1, 2, root =>
                {
                    Lot(root, lot, 1, 2);
                    unit(root, new Vector3(0f, 0f, 0.45f), 0.62f);
                    unit(root, new Vector3(0f, 0f, -0.45f), 0.62f);
                }),
                Piece(dir, "Blocked 1x3 Duct", 1, 3, root =>
                {
                    Lot(root, lot, 1, 3);
                    Block(root, steel, new Vector3(0f, 0.2f, 0f), new Vector3(0.34f, 0.3f, 2.6f), 0f);
                    Block(root, dark, new Vector3(0f, 0.2f, 0.5f), new Vector3(0.38f, 0.34f, 0.08f), 0f);
                    Block(root, dark, new Vector3(0f, 0.2f, -0.5f), new Vector3(0.38f, 0.34f, 0.08f), 0f);
                    Block(root, steel, new Vector3(0f, 0.45f, -1.1f), new Vector3(0.34f, 0.5f, 0.34f), 0f);
                }),
            };

            var spawn = Prefab(dir + "/Rooftop Spawn Gate.prefab", root =>
            {
                Lot(root, dark, 1, 1);
                Block(root, dark, new Vector3(-0.4f, 0.45f, 0f), new Vector3(0.12f, 0.9f, 0.2f), 0f);
                Block(root, dark, new Vector3(0.4f, 0.45f, 0f), new Vector3(0.12f, 0.9f, 0.2f), 0f);
                Block(root, dark, new Vector3(0f, 0.86f, 0f), new Vector3(0.92f, 0.1f, 0.2f), 0f);
                Block(root, enemyGlow, new Vector3(0f, 0.78f, -0.105f), new Vector3(0.6f, 0.04f, 0.01f), 0f);
            });
            var goal = Prefab(dir + "/Rooftop Base.prefab", root =>
            {
                Lot(root, roof, 1, 1);
                Block(root, steel, new Vector3(0f, 0.12f, -0.38f), new Vector3(0.9f, 0.24f, 0.12f), 0f);
                Block(root, steel, new Vector3(-0.38f, 0.12f, 0f), new Vector3(0.12f, 0.24f, 0.7f), 0f);
                Block(root, steel, new Vector3(0.38f, 0.12f, 0f), new Vector3(0.12f, 0.24f, 0.7f), 0f);
                Block(root, steel, new Vector3(0f, 0.4f, 0.1f), new Vector3(0.36f, 0.8f, 0.36f), 0f);
                Block(root, glow, new Vector3(0f, 0.84f, 0.1f), new Vector3(0.4f, 0.06f, 0.4f), 0f);
            });

            var look = LoadOrCreate(Folder + "/Rooftop.asset");
            look.themeId = "rooftop";
            look.groundColor = new Color(0.6f, 0.62f, 0.66f);
            look.highGroundColor = new Color(0.86f, 0.89f, 0.95f);
            look.blockedColor = new Color(0.14f, 0.15f, 0.18f);
            look.gridColor = new Color(0.06f, 0.07f, 0.08f);
            look.groundMaterial = roof;
            look.highGroundMaterial = roof;
            look.blockedMaterial = null;
            look.groundModel = null;
            look.highGroundModel = null;
            look.spawnModel = spawn;
            look.goalModel = goal;
            look.blockedModels = new GameObject[0];
            look.blockedPieces = blocked.ToArray();
            look.baseTowerModels = new GameObject[0];
            look.modelBaseHeight = 0f;
            look.outerDrop = 5f;
            look.buildingMaterial = wall;
            look.outerGroundMaterial = city.outerGroundMaterial;
            look.outerFarPieces = city.outerFarPieces;
            look.outerNearPieces = new StagePiece[0];
            look.outerNearChance = 0f;
            look.outerNearDepth = 1;
            look.streetProps = city.streetProps;
            look.streetPropChance = 0.25f;
            look.cityBlockX = 4;
            look.cityBlockZ = 4;
            look.cityExtraRows = 4;
            look.cityKeep = 0.9f;
            look.cityIrregular = 0.3f;
            look.tileTintVariation = 0.07f;
            look.highEdgeMaterial = glowDim;
            look.highEdgeWidth = 0.035f;
            look.backgroundColor = new Color(0.015f, 0.02f, 0.028f);
            EditorUtility.SetDirty(look);
            DeleteStalePrefabs(dir);
            return look;
        }

        /// <summary>
        /// サーバーの箱（底の中心が center、幅 w・奥行き d・高さ height）。手前の面（カメラ側 -z）に段ごとの光の帯を lit の割合だけ
        /// （残りは消えている）。lean 度だけ横に傾ける。seed によっては上の縁がなく、前の板が外れかけている。
        /// </summary>
        private static void Rack(Transform root, Material body, Material trim, Material[] leds, Vector3 center, float w, float d,
            float height, int seed, float lit, float lean)
        {
            var holder = new GameObject("Rack").transform;
            holder.SetParent(root, false);
            holder.localPosition = center;
            holder.localRotation = Quaternion.Euler(0f, 0f, lean);
            Block(holder, body, new Vector3(0f, height * 0.5f, 0f), new Vector3(w, height, d), 0f);
            Block(holder, trim, new Vector3(0f, 0.03f, 0f), new Vector3(w + 0.02f, 0.06f, d + 0.02f), 0f);
            if (seed % 3 == 0)
            {
                Block(holder, trim, new Vector3(w * 0.2f, height * 0.55f, -d * 0.5f - 0.05f), new Vector3(w * 0.5f, height * 0.35f, 0.02f), 0f, -25f);
            }
            else
            {
                Block(holder, trim, new Vector3(0f, height + 0.02f, 0f), new Vector3(w + 0.02f, 0.04f, d + 0.02f), 0f);
            }

            var front = -d * 0.5f - 0.006f;
            var step = height > 1.5f ? 0.22f : 0.12f;
            var row = 0;
            for (var y = 0.14f; y < height - 0.06f; y += step, row++)
            {
                var h = PiecePacker.Hash(seed * 13 + row, row * 7 + 3);
                if (h % 100 >= lit * 100f) continue;
                var length = w * (0.2f + (h / 100 % 35) / 100f);
                var x = (w * 0.8f - length) * 0.5f * ((h / 7 % 2) == 0 ? -1f : 1f);
                Block(holder, leds[h / 11 % leds.Length], new Vector3(x, y, front),
                    new Vector3(length, step > 0.15f ? 0.05f : 0.03f, 0.01f), 0f);
            }
        }

        // 低い操作卓（底の中心が center、幅 width）。奥が高い傾いた天板に、消えた画面と、細い光が1本だけ。
        private static void Console(Transform root, Material body, Material trim, Material glow, Vector3 center, float width)
        {
            Block(root, body, center + new Vector3(0f, 0.2f, 0f), new Vector3(width, 0.4f, 0.5f), 0f);
            Block(root, trim, center + new Vector3(0f, 0.43f, 0f), new Vector3(width + 0.02f, 0.06f, 0.54f), 0f, -20f);
            Block(root, body, center + new Vector3(0.05f, 0.6f, 0.2f), new Vector3(width * 0.8f, 0.3f, 0.06f), 0f, 8f);
            Block(root, glow, center + new Vector3(-width * 0.15f, 0.52f, 0.16f), new Vector3(width * 0.35f, 0.02f, 0.01f), 0f);
        }

        // 倒れたサーバー（底の中心が center、長さ length・厚み thickness、向き yaw）。光は消えている。
        private static void Toppled(Transform root, Material body, Material trim, Vector3 center, float length, float thickness, float yaw)
        {
            var holder = new GameObject("Toppled").transform;
            holder.SetParent(root, false);
            holder.localPosition = center;
            holder.localRotation = Quaternion.Euler(0f, yaw, 0f);
            Block(holder, body, new Vector3(0f, thickness * 0.5f, 0f), new Vector3(length, thickness, thickness * 1.2f), 0f, 6f);
            Block(holder, trim, new Vector3(length * 0.5f, thickness * 0.5f, 0f), new Vector3(0.04f, thickness + 0.02f, thickness * 1.2f + 0.02f), 0f, 6f);
        }

        // がれき（中心 center・半径 radius に count 個の小さな塊を、seed で毎回同じ並びに散らす）。
        private static void Debris(Transform root, Material material, Vector3 center, float radius, int count, int seed)
        {
            for (var i = 0; i < count; i++)
            {
                var h = PiecePacker.Hash(seed * 7 + i, i * 13 + 5);
                var angle = (h % 360) * Mathf.Deg2Rad;
                var distance = radius * ((h / 360 % 100) / 100f);
                var size = 0.06f + (h / 7 % 13) / 100f;
                var height = size * (0.5f + (h / 11 % 5) / 10f);
                Block(root, material, center + new Vector3(Mathf.Cos(angle) * distance, height * 0.4f, Mathf.Sin(angle) * distance),
                    new Vector3(size, height, size * 0.8f), h % 180, h / 3 % 40 - 20f);
            }
        }

        // 途中で折れた演算塔（2×2、遠景の目印）。細くなる段の上が崩れ、折れた先が斜めに引っかかる。光は根元の段に1本だけ。
        private static void BrokenSpire(Transform root, Material body, Material trim, Material glow, float height)
        {
            var low = height * 0.45f;
            Block(root, body, new Vector3(0f, low * 0.5f, 0f), new Vector3(1.8f, low, 1.8f), 0f);
            Block(root, trim, new Vector3(0f, low, 0f), new Vector3(1.86f, 0.06f, 1.86f), 0f);
            Block(root, glow, new Vector3(-0.3f, low - 0.2f, -0.906f), new Vector3(0.8f, 0.05f, 0.01f), 0f);
            Block(root, body, new Vector3(0.1f, low + (height - low) * 0.5f, 0.1f), new Vector3(1.2f, height - low, 1.2f), 0f);
            Block(root, body, new Vector3(-0.35f, height + 0.25f, 0.3f), new Vector3(0.5f, 0.5f, 0.5f), 0f);
            Block(root, body, new Vector3(0.3f, height + 0.1f, -0.2f), new Vector3(0.4f, 0.2f, 0.6f), 0f);
            Block(root, body, new Vector3(0.6f, height + 0.4f, 0.1f), new Vector3(0.6f, 1.6f, 0.6f), 0f, 35f);
        }

        // 長さ length の隔壁（高さはマスの幅以下）。厚みのある本体に、柱ごとの段差と、手前の面にシアンの細い帯。
        private static void Bulkhead(Transform root, Material hull, Material dark, Material glow, float length, bool alongZ)
        {
            Vector3 At(float along, float y, float side) => alongZ ? new Vector3(side, y, along) : new Vector3(along, y, side);
            Vector3 Size(float along, float y, float side) => alongZ ? new Vector3(side, y, along) : new Vector3(along, y, side);
            Block(root, dark, At(0f, 0.08f, 0f), Size(length, 0.16f, 0.5f), 0f);
            Block(root, hull, At(0f, 0.36f, 0f), Size(length - 0.1f, 0.56f, 0.3f), 0f);
            for (var i = 0; i < 4; i++)
            {
                var along = -length * 0.5f + 0.15f + (length - 0.3f) * i / 3f;
                Block(root, dark, At(along, 0.4f, 0f), Size(0.16f, 0.8f, 0.4f), 0f);
            }

            Block(root, glow, At(-length * 0.25f, 0.5f, -0.156f), Size(length * 0.35f, 0.035f, 0.01f), 0f);
        }

        // w×d の機械の区画（施設の遠景）。本体の箱の上に小さな箱と排気筒、手前の面にシアンの細い帯を段ごとに（seed で毎回同じ並び）。
        private static void Machine(Transform root, Material hull, Material glow, float w, float d, float height, int seed)
        {
            var bodyW = w - 0.12f;
            var bodyD = d - 0.12f;
            Block(root, hull, new Vector3(0f, height * 0.5f, 0f), new Vector3(bodyW, height, bodyD), 0f);
            Block(root, hull, new Vector3(bodyW * 0.2f, height + 0.15f, bodyD * 0.1f),
                new Vector3(bodyW * 0.45f, 0.3f, bodyD * 0.5f), 0f);
            Block(root, hull, new Vector3(-bodyW * 0.3f, height + 0.35f, bodyD * 0.2f),
                new Vector3(0.12f, 0.7f, 0.12f), 0f);
            for (var level = 0.5f; level < height - 0.2f; level += 0.6f)
            {
                var h = PiecePacker.Hash(seed * 17, Mathf.RoundToInt(level * 10f));
                if (h % 100 >= 55) continue;
                var length = bodyW * (0.3f + (h / 100 % 50) / 100f);
                var x = (bodyW - length) * 0.5f * ((h / 7 % 2) == 0 ? -1f : 1f);
                Block(root, glow, new Vector3(x, level, -bodyD * 0.5f - 0.006f), new Vector3(length, 0.04f, 0.01f), 0f);
            }
        }

        private const string SciFiFolder = "Assets/UnitySlotTower/Art/Stage/Quaternius/SciFiKit/";

        /// <summary>
        /// Quaternius の Modular SciFi MegaKit（CC0）のマテリアルを暗い鋼の色のコピーに替える。取り込みで付いた赤・青の版のテクスチャは
        /// 灰色の版に戻し、光る部分（照明・ケーブルの光）はシアンの発光に、ガラスは暗い色にする。
        /// </summary>
        private static Material SciFiMaterial(string dir, Dictionary<Material, Material> cache, Material source, Material glow)
        {
            if (source == null) return null;
            if (cache.TryGetValue(source, out var cached)) return cached;
            if (source.name.Contains("Light") || source.name.Contains("Blue"))
            {
                cache[source] = glow;
                return glow;
            }

            EnsureFolder(dir + "/Kit");
            var material = LoadOrCreateMaterial($"{dir}/Kit/Steel {source.name}.mat", LitShader);
            var texture = source.HasProperty("_BaseMap") ? source.GetTexture("_BaseMap") : null;
            Texture2D normal = null;
            var color = new Color(0.66f, 0.72f, 0.82f);
            if (texture != null && texture.name.StartsWith("T_Trim"))
            {
                var baseName = texture.name.Replace("_Red", "").Replace("_Blue", "");
                texture = AssetDatabase.LoadAssetAtPath<Texture2D>(SciFiFolder + baseName + ".png");
                normal = NormalMap(SciFiFolder + baseName.Substring(0, "T_Trim_0x".Length) + "_Normal.png");
            }
            else if (texture != null && texture.name.StartsWith("T_PaddedWall"))
            {
                normal = NormalMap(SciFiFolder + "T_PaddedWall_Normal.png");
                color *= 0.8f;
            }
            else if (texture == null)
            {
                // M_Black・M_Glass など色だけのマテリアル。
                color = source.name.Contains("Glass") ? new Color(0.06f, 0.1f, 0.14f) : new Color(0.05f, 0.055f, 0.065f);
            }

            color.a = 1f;
            material.SetTexture("_BaseMap", texture);
            material.SetTexture("_BumpMap", normal);
            if (normal != null) material.EnableKeyword("_NORMALMAP");
            else material.DisableKeyword("_NORMALMAP");
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", source.name.Contains("Glass") ? 0.8f : 0.35f);
            material.SetFloat("_Metallic", 0.4f);
            EditorUtility.SetDirty(material);
            cache[source] = material;
            return material;
        }

        private static Texture2D NormalMap(string path)
        {
            if (AssetImporter.GetAtPath(path) is TextureImporter importer && importer.textureType != TextureImporterType.NormalMap)
            {
                importer.textureType = TextureImporterType.NormalMap;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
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
            float size, float yaw) =>
            Fit(root, KitFolder, name, offset, size, yaw, source => Darken(dir, dark, source));

        // 底を 0・中心を offset に置き、横幅（x・z の大きいほう）が size になるよう縮める。マテリアルは convert で替える。
        private static void Fit(Transform root, string folder, string name, Vector3 offset, float size, float yaw,
            System.Func<Material, Material> convert)
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(folder + name + ".fbx");
            if (source == null)
            {
                Debug.LogError($"[SlotTower Setup] 素材が見つからない: {folder}{name}.fbx");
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
                for (var i = 0; i < materials.Length; i++) materials[i] = convert(materials[i]);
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
