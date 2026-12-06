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

        // 崩れた都市（D-04 ステージ1〜3）: アスファルトの道、継ぎ目のあるコンクリート板の高台、がれき、崩れたビル。
        private static StageLook BuildCity()
        {
            var dir = Folder + "/City";
            EnsureFolder(dir);
            var asphalt = TexturedMaterial(dir + "/City Asphalt.mat", "Asphalt031", 0.15f, 0f);
            var concrete = TexturedMaterial(dir + "/City Concrete.mat", "Concrete031", 0.2f, 0f);
            var outerAsphalt = TexturedMaterial(dir + "/City Asphalt Outer.mat", "Asphalt031", 0.1f, 0f);
            outerAsphalt.SetColor("_BaseColor", new Color(0.36f, 0.38f, 0.42f));
            var rubble = TexturedMaterial(dir + "/City Rubble.mat", "Concrete031", 0.1f, 0f);
            rubble.SetColor("_BaseColor", new Color(0.38f, 0.4f, 0.44f));
            var wall = TexturedMaterial(dir + "/City Ruin Wall.mat", "Concrete031", 0.1f, 0f);
            wall.SetColor("_BaseColor", new Color(0.34f, 0.36f, 0.4f));
            var steel = TexturedMaterial(dir + "/City Steel.mat", "MetalPlates013", 0.35f, 0.6f);
            steel.SetColor("_BaseColor", new Color(0.32f, 0.34f, 0.38f));
            var glow = UnlitMaterial(dir + "/City Cyan Light.mat", Cyan);
            var enemyGlow = UnlitMaterial(dir + "/City Gate Light.mat", new Color(1f, 0.25f, 0.2f));

            var glowDim = UnlitMaterial(dir + "/City Cyan Light Dim.mat", Cyan * 0.6f);
            var dark = new Dictionary<Material, Material>();
            System.Func<string, Vector3, float, float, System.Action<Transform>> kit = (name, offset, size, yaw) =>
                root => Kit(root, dir, dark, name, offset, size, yaw);

            // 外周の低い物: 空き地を多めにして、飾りが散らかって見えないようにする。
            var low = new List<GameObject>
            {
                Prefab(dir + "/City Outer Empty.prefab", root => Slab(root, outerAsphalt)),
                Prefab(dir + "/City Outer Empty B.prefab", root => Slab(root, outerAsphalt)),
                Prefab(dir + "/City Outer Rubble A.prefab", root =>
                {
                    Slab(root, outerAsphalt);
                    Block(root, rubble, new Vector3(-0.2f, 0.12f, 0.1f), new Vector3(0.35f, 0.24f, 0.3f), 12f);
                    Block(root, rubble, new Vector3(0.22f, 0.08f, -0.18f), new Vector3(0.25f, 0.16f, 0.22f), -25f);
                }),
                Prefab(dir + "/City Outer Car.prefab", root =>
                {
                    Slab(root, outerAsphalt);
                    kit("Vehicle_Sports_Armored", Vector3.zero, 0.95f, 35f)(root);
                }),
                Prefab(dir + "/City Outer Barrels.prefab", root =>
                {
                    Slab(root, outerAsphalt);
                    kit("Barrel", new Vector3(-0.2f, 0f, 0.1f), 0.3f, 0f)(root);
                    kit("TrashBag_1", new Vector3(0.2f, 0f, -0.15f), 0.35f, 40f)(root);
                }),
                Prefab(dir + "/City Outer Pallets.prefab", root =>
                {
                    Slab(root, outerAsphalt);
                    kit("Pallet_Broken", new Vector3(0f, 0f, 0f), 0.7f, 15f)(root);
                    kit("CinderBlock", new Vector3(0.25f, 0.02f, 0.2f), 0.25f, 0f)(root);
                }),
            };

            // 奥（画面の上）の背の高い物: 崩れたビル・給水塔・街灯・積んだコンテナ。
            var tall = new List<GameObject>
            {
                Prefab(dir + "/City Ruin Tall A.prefab", root =>
                {
                    Slab(root, outerAsphalt);
                    Block(root, wall, new Vector3(0f, 1.1f, 0f), new Vector3(0.86f, 2.2f, 0.86f), 0f);
                    Block(root, wall, new Vector3(-0.2f, 2.45f, 0.1f), new Vector3(0.4f, 0.5f, 0.5f), 0f);
                    Block(root, glowDim, new Vector3(0.1f, 1.7f, -0.435f), new Vector3(0.3f, 0.05f, 0.01f), 0f);
                }),
                Prefab(dir + "/City Ruin Tall B.prefab", root =>
                {
                    Slab(root, outerAsphalt);
                    Block(root, wall, new Vector3(0f, 0.7f, 0f), new Vector3(0.9f, 1.4f, 0.9f), 0f);
                    Block(root, steel, new Vector3(0.25f, 1.6f, -0.2f), new Vector3(0.06f, 0.6f, 0.06f), 0f);
                    Block(root, steel, new Vector3(-0.25f, 1.5f, -0.2f), new Vector3(0.06f, 0.4f, 0.06f), 0f);
                }),
                Prefab(dir + "/City Ruin Low.prefab", root =>
                {
                    Slab(root, outerAsphalt);
                    Block(root, wall, new Vector3(0f, 0.45f, 0.1f), new Vector3(0.9f, 0.9f, 0.7f), 0f);
                }),
                Prefab(dir + "/City Water Tower.prefab", root =>
                {
                    Slab(root, outerAsphalt);
                    kit("WaterTower", Vector3.zero, 0.9f, 0f)(root);
                }),
                Prefab(dir + "/City Containers.prefab", root =>
                {
                    Slab(root, outerAsphalt);
                    kit("Container_Green", new Vector3(0f, 0f, 0f), 0.95f, 90f)(root);
                }),
                Prefab(dir + "/City Street Light.prefab", root =>
                {
                    Slab(root, outerAsphalt);
                    kit("StreetLights", Vector3.zero, 0.9f, 0f)(root);
                }),
                Prefab(dir + "/City Outer Empty Far.prefab", root => Slab(root, outerAsphalt)),
            };

            // マップの中の通れないマス（高さはマスの幅の1倍まで、FR-005）。
            var blocked = new List<GameObject>
            {
                Prefab(dir + "/City Blocked Rubble.prefab", root =>
                {
                    Slab(root, outerAsphalt);
                    Block(root, rubble, new Vector3(-0.12f, 0.2f, 0.05f), new Vector3(0.5f, 0.4f, 0.45f), 18f);
                    Block(root, rubble, new Vector3(0.2f, 0.12f, -0.15f), new Vector3(0.3f, 0.24f, 0.3f), -30f);
                }),
                Prefab(dir + "/City Blocked Pickup.prefab", root =>
                {
                    Slab(root, outerAsphalt);
                    kit("Vehicle_Pickup_Armored", Vector3.zero, 0.95f, 25f)(root);
                }),
                Prefab(dir + "/City Blocked Truck.prefab", root =>
                {
                    Slab(root, outerAsphalt);
                    kit("Vehicle_Truck_Armored", Vector3.zero, 0.95f, -20f)(root);
                }),
                Prefab(dir + "/City Blocked Wheels.prefab", root =>
                {
                    Slab(root, outerAsphalt);
                    kit("Wheels_Stack", new Vector3(-0.15f, 0f, 0.1f), 0.45f, 0f)(root);
                    kit("Pipes", new Vector3(0.15f, 0f, -0.2f), 0.6f, 70f)(root);
                }),
                Prefab(dir + "/City Blocked Barrier.prefab", root =>
                {
                    Slab(root, outerAsphalt);
                    kit("TrafficBarrier_2", new Vector3(0f, 0f, 0f), 0.85f, 0f)(root);
                    kit("CinderBlock", new Vector3(0.25f, 0f, 0.25f), 0.25f, 20f)(root);
                }),
            };

            // P-01: 出現地点は機械側のゲート、本拠地は革命軍のバリケードと見張り台。
            var spawn = Prefab(dir + "/City Spawn Gate.prefab", root =>
            {
                Slab(root, steel);
                Block(root, steel, new Vector3(-0.4f, 0.45f, 0f), new Vector3(0.12f, 0.9f, 0.2f), 0f);
                Block(root, steel, new Vector3(0.4f, 0.45f, 0f), new Vector3(0.12f, 0.9f, 0.2f), 0f);
                Block(root, steel, new Vector3(0f, 0.86f, 0f), new Vector3(0.92f, 0.1f, 0.2f), 0f);
                Block(root, enemyGlow, new Vector3(0f, 0.78f, -0.105f), new Vector3(0.6f, 0.04f, 0.01f), 0f);
            });
            var goal = Prefab(dir + "/City Base.prefab", root =>
            {
                Slab(root, concrete);
                Block(root, rubble, new Vector3(0f, 0.12f, -0.38f), new Vector3(0.9f, 0.24f, 0.16f), 0f);
                Block(root, rubble, new Vector3(-0.38f, 0.12f, 0f), new Vector3(0.16f, 0.24f, 0.7f), 0f);
                Block(root, rubble, new Vector3(0.38f, 0.12f, 0f), new Vector3(0.16f, 0.24f, 0.7f), 0f);
                Block(root, steel, new Vector3(0f, 0.4f, 0.1f), new Vector3(0.36f, 0.8f, 0.36f), 0f);
                Block(root, glow, new Vector3(0f, 0.84f, 0.1f), new Vector3(0.4f, 0.06f, 0.4f), 0f);
            });

            var look = LoadOrCreate(Folder + "/City.asset");
            look.themeId = "city";
            look.groundColor = new Color(0.55f, 0.57f, 0.62f);
            look.highGroundColor = new Color(1f, 1f, 1f);
            look.blockedColor = new Color(0.16f, 0.17f, 0.2f);
            look.gridColor = new Color(0.06f, 0.07f, 0.08f);
            look.groundMaterial = asphalt;
            look.highGroundMaterial = concrete;
            look.blockedMaterial = null;
            look.groundModel = null;
            look.highGroundModel = null;
            look.spawnModel = spawn;
            look.goalModel = goal;
            look.blockedModels = blocked.ToArray();
            look.baseTowerModels = new GameObject[0];
            look.modelBaseHeight = 0.1f;
            look.outerLowModels = low.ToArray();
            look.outerTallModels = tall.ToArray();
            look.backgroundColor = new Color(0.03f, 0.035f, 0.045f);
            EditorUtility.SetDirty(look);
            return look;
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
