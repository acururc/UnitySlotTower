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

        [Header("Blocked areas (D-07)")]
        [Tooltip("つながった通れないマスをまとめて埋める飾り（2×1・3×1・2×2 など）。空なら blockedModels を1マスずつ置く。")]
        public StagePiece[] blockedPieces;

        [Header("Outside the map (D-06・D-07)")]
        [Tooltip("映る範囲のマップの外に敷く地面（マップの中より暗く）。")]
        public Material outerGroundMaterial;
        [Tooltip("奥（画面の上）の2マス目より先を埋める大きな物（崩れたビルの並びなど）。")]
        public StagePiece[] outerFarPieces;
        [Tooltip("縁のすぐ外・横・手前にまばらに置く低い物。")]
        public GameObject[] outerNearProps;
        [Range(0f, 1f)] public float outerNearChance = 0.1f;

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
