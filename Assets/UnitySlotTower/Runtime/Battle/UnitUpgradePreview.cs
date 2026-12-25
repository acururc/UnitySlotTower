using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnitySlotTower.Core.Battle;

namespace UnitySlotTower.Battle
{
    /// <summary>
    /// 強化を買う前の板（spec 037 FR-006、見本 B）。札の強化の面にカーソルを乗せている間だけ、次の段で伸びるものを
    /// 「絵・いま ▶ 次」で1行ずつ出す。買うとそのまま次の段の中身に替わり、最大の段では出さない。
    /// </summary>
    public sealed class UnitUpgradePreview : MonoBehaviour
    {
        /// <summary>伸びるもの1つの行。並びは下の <see cref="Kinds"/> と同じ。</summary>
        [System.Serializable]
        public sealed class Row
        {
            public RectTransform root;
            public TMP_Text now;
            public TMP_Text next;
            [Tooltip("その段の目玉のときだけ出す、行の後ろの色。")]
            public Graphic highlight;
        }

        // 行の並び（上から）。目玉は KeyOrder で先に当たったもの。
        private static readonly UpgradeGains[] Kinds =
            { UpgradeGains.Attack, UpgradeGains.Speed, UpgradeGains.Block, UpgradeGains.Buff, UpgradeGains.Hp };

        private static readonly UpgradeGains[] KeyOrder =
            { UpgradeGains.Block, UpgradeGains.Speed, UpgradeGains.Buff, UpgradeGains.Attack };

        [SerializeField] private BattleController battle;
        [Tooltip("板の本体。下端の中央が置き場所に合う。")]
        [SerializeField] private RectTransform content;
        [Tooltip("札ごとの板の置き場所（下端に合わせる）。units.csv の並び。")]
        [SerializeField] private RectTransform[] spots;
        [Tooltip("札ごとの、強化の面の白い縁。")]
        [SerializeField] private Graphic[] hoverFrames;
        [Tooltip("攻撃・攻撃の速さ・止める数・支援・HP の順。")]
        [SerializeField] private Row[] rows;
        [SerializeField] private float rowHeight = 60f;
        [SerializeField] private float padding = 12f;

        private int _slot = -1;
        private int _shownSlot = -1;
        private int _shownLevel = -1;

        /// <summary>いま出している「伸びるもの」（出していなければ None）。</summary>
        public UpgradeGains Shown { get; private set; }

        public void Show(int slot) => _slot = slot;

        /// <summary>その札の板を出しているときだけ閉じる（隣の札へ移ったときに、後から来た閉じる合図で消さない）。</summary>
        public void Hide(int slot)
        {
            if (_slot == slot) _slot = -1;
        }

        private void Awake() => Close();

        private void OnDisable()
        {
            _slot = -1;
            Close();
        }

        private void LateUpdate()
        {
            var upgrades = battle.Upgrades;
            if (_slot < 0 || upgrades == null || _slot >= battle.Units.All.Count || _slot >= spots.Length)
            {
                if (_shownSlot >= 0) Close();
                return;
            }

            var unit = battle.Units.All[_slot];
            var level = upgrades.Level(unit.Id);
            if (_slot == _shownSlot && level == _shownLevel) return;
            Close();
            _shownSlot = _slot;
            _shownLevel = level;
            if (upgrades.NextCost(unit.Id).HasValue) Open(unit, battle.UpgradeTable.Get(unit.Id, level), battle.UpgradeTable.Get(unit.Id, level + 1));
        }

        private void Open(UnitDefinition unit, UnitUpgradeLevel now, UnitUpgradeLevel next)
        {
            Shown = next.GainsOver(now, unit);
            var key = UpgradeGains.None;
            foreach (var kind in KeyOrder)
            {
                if ((Shown & kind) == 0) continue;
                key = kind;
                break;
            }

            var y = padding;
            for (var i = 0; i < rows.Length; i++)
            {
                var visible = (Shown & Kinds[i]) != 0;
                rows[i].root.gameObject.SetActive(visible);
                if (!visible) continue;
                rows[i].root.anchoredPosition = new Vector2(0f, -y);
                rows[i].now.text = Value(Kinds[i], unit, now);
                rows[i].next.text = Value(Kinds[i], unit, next);
                rows[i].highlight.enabled = Kinds[i] == key;
                y += rowHeight;
            }

            content.position = spots[_shownSlot].position;
            content.sizeDelta = new Vector2(content.sizeDelta.x, y + padding);
            content.gameObject.SetActive(Shown != UpgradeGains.None);
            hoverFrames[_shownSlot].enabled = true;
        }

        private void Close()
        {
            Shown = UpgradeGains.None;
            _shownSlot = _shownLevel = -1;
            content.gameObject.SetActive(false);
            foreach (var frame in hoverFrames) frame.enabled = false;
        }

        // 速さは1秒に攻撃する回数（増えるほど良い、とほかの行にそろえる）。
        private static string Value(UpgradeGains kind, UnitDefinition unit, UnitUpgradeLevel level)
        {
            switch (kind)
            {
                case UpgradeGains.Attack: return Text(level.AtkOf(unit));
                case UpgradeGains.Speed: return Text(level.AttackSpeedMult / unit.AttackInterval);
                case UpgradeGains.Block: return Text(level.BlockOf(unit));
                case UpgradeGains.Buff: return "×" + Text(level.BuffRateOf(unit));
                default: return Text(level.MaxHpOf(unit));
            }
        }

        private static string Text(double value) => value.ToString("0.#", CultureInfo.InvariantCulture);
    }
}
