using UnityEngine;

namespace UnitySlotTower.Battle
{
    /// <summary>
    /// 舞台ひとつ分の戦闘マップの見た目（spec 022 FR-001〜FR-006）。stages.csv の theme 列の値（<see cref="themeId"/>）で選ぶ。
    /// 空の欄は <see cref="BattleFieldView"/> の既定値（立方体と色）で描く。
    /// </summary>
    [CreateAssetMenu(menuName = "UnitySlotTower/Stage Look", fileName = "StageLook")]
    public sealed class StageLook : ScriptableObject
    {
        [Tooltip("stages.csv の theme 列の値（city・facility・core）。")]
        public string themeId;

        [Header("Tile colors (models empty)")]
        public Color groundColor = new Color(0.3f, 0.32f, 0.36f);
        public Color highGroundColor = new Color(0.42f, 0.46f, 0.52f);
        public Color blockedColor = new Color(0.12f, 0.13f, 0.15f);
        public Color gridColor = new Color(0.08f, 0.09f, 0.1f);

        [Header("Tile materials (models empty)")]
        [Tooltip("マスの立方体に当てるマテリアル。色は上の色を掛ける。空なら BattleFieldView の既定のマテリアル。")]
        public Material groundMaterial;
        public Material highGroundMaterial;
        public Material blockedMaterial;

        [Header("Tile models (1 cell = 1x1)")]
        public GameObject groundModel;
        public GameObject highGroundModel;
        public GameObject spawnModel;
        public GameObject goalModel;
        public GameObject[] blockedModels;
        [Tooltip("本拠地のマスの上に下から順に積む。")]
        public GameObject[] baseTowerModels;
        [Tooltip("モデルの土台の厚み。これより上は飾りとして扱う。")]
        public float modelBaseHeight = 0.2f;

        [Header("Outside the map (D-06)")]
        [Tooltip("マップの縁のすぐ外と手前に置く低い飾り（マスの幅の1倍まで）。")]
        public GameObject[] outerLowModels;
        [Tooltip("マップの奥（画面の上）の2マス目より先に置く背の高い残骸。")]
        public GameObject[] outerTallModels;
        [Tooltip("映る範囲の先を溶かすカメラの背景色。")]
        public Color backgroundColor = new Color(0.03f, 0.04f, 0.05f);
    }
}
