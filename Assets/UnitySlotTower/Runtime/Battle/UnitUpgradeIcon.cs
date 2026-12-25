using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnitySlotTower.Core.Battle;

namespace UnitySlotTower.Battle
{
    /// <summary>
    /// 札の右の列の強化ボタン（T308、2026-12-03 見本 `Artifacts/design/card-upgrade.html` の案 A）。クリックで1段階強化する。
    /// 強化できるときは金色で矢印が上下に揺れ、光が時々横切る。お金が足りないときは灰色で値段が赤い。
    /// 最大段階では星を出して値段を消す。強化段階は下の目盛り（左から段階 1, 2, ...）。
    /// カーソルを乗せている間は、次の段で伸びるものの板（<see cref="UnitUpgradePreview"/>）を出す（spec 037 FR-006）。
    /// </summary>
    public sealed class UnitUpgradeIcon : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
    {
        /// <summary>ボタンの見た目の状態。</summary>
        public enum Look { Unknown, Ready, Short, Max }

        [SerializeField] private UnitPlacementInput placementInput;
        [SerializeField] private BattleController battle;
        [Tooltip("units.csv の並びで 0 始まり。")]
        [SerializeField] private int slot;
        [SerializeField] private UnitUpgradePreview preview;

        [SerializeField] private Graphic background;
        [SerializeField] private Graphic arrow;
        [Tooltip("矢印の後ろの2つ目の矢印（薄い）。")]
        [SerializeField] private Graphic arrowBack;
        [Tooltip("矢印を揺らす入れ物（ボタンいっぱい）。")]
        [SerializeField] private RectTransform chevrons;
        [SerializeField] private Graphic shine;
        [SerializeField] private Graphic maxStar;
        [SerializeField] private TMP_Text costText;
        [Tooltip("強化段階の目盛り（左から段階 1, 2, ...）。")]
        [SerializeField] private Graphic[] levelPips;

        [Header("強化できる")]
        [SerializeField] private Color readyFill = new Color(1f, 0.8f, 0.28f);
        [SerializeField] private Color readyInk = new Color(0.23f, 0.13f, 0f);
        [Header("お金が足りない")]
        [SerializeField] private Color shortFill = new Color(0.29f, 0.31f, 0.36f);
        [SerializeField] private Color shortInk = new Color(0.56f, 0.58f, 0.63f);
        [SerializeField] private Color shortCost = new Color(1f, 0.55f, 0.48f);
        [Header("最大")]
        [SerializeField] private Color maxFill = new Color(0.32f, 0.26f, 0.08f);
        [SerializeField] private Color gold = new Color(1f, 0.85f, 0.3f);

        [Header("動き")]
        [SerializeField] private float bobPixels = 7f;
        [SerializeField] private float bobSeconds = 1f;
        [SerializeField] private float shineSeconds = 0.7f;
        [SerializeField] private float shineInterval = 2.2f;

        private int _shownLevel = -1;
        private int _shownCost = -1;
        private float _age;

        /// <summary>いまの見た目（テスト用）。</summary>
        public Look Shown { get; private set; }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left)
            {
                placementInput.UpgradeSlot(slot);
            }
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (preview != null) preview.Show(slot);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (preview != null) preview.Hide(slot);
        }

        private void OnDisable()
        {
            if (preview != null) preview.Hide(slot);
        }

        private void LateUpdate()
        {
            var upgrades = battle.Upgrades;
            if (upgrades == null || slot >= battle.Units.All.Count)
            {
                return;
            }

            var unitId = battle.Units.All[slot].Id;
            var level = upgrades.Level(unitId);
            var cost = upgrades.NextCost(unitId) ?? 0;
            var look = cost <= 0 ? Look.Max : upgrades.Check(unitId) == UpgradeResult.Upgraded ? Look.Ready : Look.Short;
            if (look != Shown || level != _shownLevel)
            {
                Shown = look;
                _shownLevel = level;
                Paint(look, level);
            }

            if (cost != _shownCost)
            {
                _shownCost = cost;
                costText.gameObject.SetActive(cost > 0);
                costText.SetText("{0}", cost);
            }

            Animate(look == Look.Ready);
        }

        private void Paint(Look look, int level)
        {
            var ink = look == Look.Ready ? readyInk : shortInk;
            if (background != null)
            {
                background.color = look == Look.Ready ? readyFill : look == Look.Short ? shortFill : maxFill;
            }

            arrow.color = ink;
            arrow.gameObject.SetActive(look != Look.Max);
            if (arrowBack != null)
            {
                arrowBack.color = new Color(ink.r, ink.g, ink.b, 0.5f);
                arrowBack.gameObject.SetActive(look != Look.Max);
            }

            if (maxStar != null)
            {
                maxStar.gameObject.SetActive(look == Look.Max);
                maxStar.color = gold;
            }

            costText.color = look == Look.Ready ? readyInk : shortCost;
            var pipOn = look == Look.Ready ? readyInk : gold;
            var pipOff = look == Look.Ready ? new Color(readyInk.r, readyInk.g, readyInk.b, 0.3f) : new Color(1f, 1f, 1f, 0.12f);
            for (var i = 0; i < levelPips.Length; i++)
            {
                levelPips[i].color = i < level ? pipOn : pipOff;
            }
        }

        // 強化できる間だけ矢印を上下に揺らし、光を時々横切らせる。それ以外は止めて光を隠す。
        private void Animate(bool ready)
        {
            _age = ready ? _age + Time.unscaledDeltaTime : 0f;
            if (chevrons != null)
            {
                var bob = ready && bobSeconds > 0f ? Mathf.Sin(_age / bobSeconds * Mathf.PI * 2f) * bobPixels : 0f;
                chevrons.anchoredPosition = new Vector2(0f, bob);
            }

            if (shine == null)
            {
                return;
            }

            var cycle = shineSeconds + Mathf.Max(0f, shineInterval);
            var t = cycle > 0f ? (_age % cycle) / Mathf.Max(0.01f, shineSeconds) : 1f;
            var visible = ready && t < 1f;
            shine.enabled = visible;
            if (visible)
            {
                var width = ((RectTransform)transform).rect.width;
                var travel = width * 0.5f + shine.rectTransform.rect.width;
                shine.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(-travel, travel, t), 0f);
            }
        }
    }
}
