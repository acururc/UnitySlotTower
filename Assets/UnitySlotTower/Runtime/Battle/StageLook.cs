using System;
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
        [Tooltip("stages.csv の theme 列の値（city・facility・core・rooftop）。")]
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

        [Header("Blocked areas (D-07)")]
        [Tooltip("つながった通れないマスをまとめて埋める飾り（2×1・3×1・2×2 など）。空なら blockedModels を1マスずつ置く。")]
        public StagePiece[] blockedPieces;

        [Header("Outside the map (D-06・D-07)")]
        [Tooltip("映る範囲のマップの外に敷く地面（マップの中より暗く）。")]
        public Material outerGroundMaterial;
        [Tooltip("街区（道路の外側）を埋める建物（大きさと高さを変えたビル・給水塔など）。")]
        public StagePiece[] outerFarPieces;
        [Tooltip("道路のマスにまばらに置く物（街灯・車など、1マス）。")]
        public GameObject[] streetProps;
        [Range(0f, 1f)] public float streetPropChance = 0.15f;
        [Tooltip("街区の横の間隔（この数ごとに縦の通り）。")]
        [Min(2)] public int cityBlockX = 5;
        [Tooltip("街区の奥行きの間隔（この数ごとに横の通り）。")]
        [Min(2)] public int cityBlockZ = 4;
        [Tooltip("映る地面の先へ、奥に何行まで建物を並べるか（高い建物が奥からのぞく）。")]
        [Min(0)] public int cityExtraRows = 6;
        [Tooltip("街区の中で建物を残す割合。残らなかった所は空き地。")]
        [Range(0f, 1f)] public float cityKeep = 0.85f;
        [Tooltip("街区の並びの崩し（0 で碁盤の目のまま）。奥の縦の通りを帯ごとにずらし、通りをところどころ途切れさせ、建物の向き・高さ・位置を揺らす。")]
        [Range(0f, 1f)] public float cityIrregular;
        [Tooltip("マップの縁から outerNearDepth マス以内を、塊ごとに埋める低い物。その外の1マスはマップを囲む道路。")]
        public StagePiece[] outerNearPieces;
        [Tooltip("塊を残す割合。残らなかった所は空き地。")]
        [Range(0f, 1f)] public float outerNearChance = 0.5f;
        [Min(1)] public int outerNearDepth = 2;

        [Tooltip("マップの外の地面をマップより下げる高さ（spec 031 FR-007 の屋上。0 なら同じ高さ）。")]
        [Min(0f)] public float outerDrop;
        [Tooltip("外が下にあるとき、マップの下のビルの壁に当てるマテリアル。")]
        public Material buildingMaterial;

        [Header("Collapse (spec 031 FR-002)")]
        [Tooltip("見せ場の後に道へ倒れるビル（横2マス×奥行き1マス）。")]
        public StagePiece[] collapseBuildings;
        [Tooltip("崩れた後、置けなくなった列に残る建物の残骸（blockedPieces の代わり）。空なら blockedPieces のまま。")]
        public StagePiece[] collapsedBlockedPieces;
        [Tooltip("崩れた後、道を埋めた高台のマスに載せる低いがれき（1マス）。駒と置き場所の光を隠さない高さにする。")]
        public GameObject[] rubbleModels;
        [Tooltip("建物が落ちたときの土ぼこり。")]
        public Material dustMaterial;

        [Header("Mood")]
        [Tooltip("マスごとの色の揺らぎ（0.06 なら ±6%）。同じ板が並ぶ単調さを崩す。")]
        [Range(0f, 0.3f)] public float tileTintVariation = 0.06f;
        [Tooltip("高台の段差の縁（隣が高台でない辺）に引く細い線のマテリアル。空なら引かない。")]
        public Material highEdgeMaterial;
        public float highEdgeWidth = 0.035f;

        [Tooltip("映る範囲の先を溶かすカメラの背景色。")]
        public Color backgroundColor = new Color(0.03f, 0.04f, 0.05f);
    }

    /// <summary>何マス分かの大きさを持つ飾り（spec 022 D-07）。モデルは原点が長方形の中心、上面 0 が地面。</summary>
    [Serializable]
    public sealed class StagePiece
    {
        [Tooltip("x がマスの横、y が縦（奥行き）のマス数。")]
        public Vector2Int size = Vector2Int.one;
        public GameObject model;
    }
}
