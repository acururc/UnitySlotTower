using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnitySlotTower.Battle;

namespace UnitySlotTower.Editor.Setup
{
    /// <summary>
    /// 001 T502: 開いている Game シーンの <see cref="BattleFieldView"/> にマスのモデル、<see cref="BattleActorsView"/> に矢・弾のモデル（Kenney Tower Defense Kit）をつなぐ。
    /// 当て方は docs/DESIGN_ASSETS.md の「企画側の素材の選定」。何度実行しても同じ結果になる。
    /// </summary>
    internal static class StageModelSetup
    {
        private const string Folder = "Assets/UnitySlotTower/Art/Stage/Kenney/";

        [MenuItem("Tools/UnitySlotTower/Setup/Stage Models (T502)")]
        private static void Build()
        {
            var view = Object.FindAnyObjectByType<BattleFieldView>(FindObjectsInactive.Include);
            if (view == null)
            {
                Debug.LogError("[SlotTower Setup] Game シーンの BattleFieldView が見つからない。");
                return;
            }

            var serialized = new SerializedObject(view);
            Set(serialized, "groundModel", "tile-dirt");
            Set(serialized, "highGroundModel", "tile");
            Set(serialized, "spawnModel", "tile-spawn");
            Set(serialized, "goalModel", "tile-end");
            SetArray(serialized, "blockedModels", "tile-rock", "tile-tree-quad", "tile-tree-double", "tile-crystal");
            SetArray(serialized, "baseTowerModels", "tower-square-bottom-a", "tower-square-top-a", "tower-square-roof-a");
            serialized.ApplyModifiedPropertiesWithoutUndo();

            var actors = Object.FindAnyObjectByType<BattleActorsView>(FindObjectsInactive.Include);
            if (actors == null)
            {
                Debug.LogError("[SlotTower Setup] Game シーンの BattleActorsView が見つからない。");
                return;
            }

            var actorsSerialized = new SerializedObject(actors);
            Set(actorsSerialized, "arrowModel", "weapon-ammo-arrow");
            Set(actorsSerialized, "enemyShotModel", "weapon-ammo-bullet");
            actorsSerialized.ApplyModifiedPropertiesWithoutUndo();

            var scene = view.gameObject.scene;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[SlotTower Setup] 戦闘マップのマスと矢・弾に Kenney のモデルをつないだ（T502）。");
        }

        private static GameObject Load(string name)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + name + ".fbx");
            if (model == null)
            {
                Debug.LogError($"[SlotTower Setup] 素材が見つからない: {Folder}{name}.fbx");
            }

            return model;
        }

        private static void Set(SerializedObject serialized, string property, string name) =>
            serialized.FindProperty(property).objectReferenceValue = Load(name);

        private static void SetArray(SerializedObject serialized, string property, params string[] names)
        {
            var array = serialized.FindProperty(property);
            array.arraySize = names.Length;
            for (var i = 0; i < names.Length; i++)
            {
                array.GetArrayElementAtIndex(i).objectReferenceValue = Load(names[i]);
            }
        }
    }
}
