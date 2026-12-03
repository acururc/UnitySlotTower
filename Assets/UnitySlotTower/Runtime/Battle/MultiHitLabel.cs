using System.Globalization;
using TMPro;
using UnityEngine;
using UnitySlotTower.Slot;

namespace UnitySlotTower.Battle
{
    /// <summary>
    /// spec 018 FR-006: 同じ回に2本・3本揃ったとき、効果の倍率（×1.2・×1.5）を大きく出す。一重では出さない。
    /// 出目が決まった時（<see cref="SlotCabinet.Settled"/>）に出し、揃いのターンが終わったら消す。出だしに少し大きく出て戻る（仮の見た目）。
    /// 数字だけなので文字なし版でも出す。
    /// </summary>
    public sealed class MultiHitLabel : MonoBehaviour
    {
        [SerializeField] private SlotCabinet cabinet;
        [SerializeField] private BattleController battle;
        [SerializeField] private TMP_Text label;
        [SerializeField] private float popScale = 1.6f;
        [SerializeField] private float popSeconds = 0.25f;

        private float _shownAt = -1f;

        /// <summary>今出している倍率の文字（出していなければ空）。テスト用。</summary>
        public string ShownText => label != null && label.enabled ? label.text : string.Empty;

        private void Awake()
        {
            if (label != null)
            {
                label.enabled = false;
            }
        }

        private void OnEnable()
        {
            if (cabinet != null)
            {
                cabinet.Settled += OnSettled;
            }
        }

        private void OnDisable()
        {
            if (cabinet != null)
            {
                cabinet.Settled -= OnSettled;
            }
        }

        private void OnSettled(int hits)
        {
            if (label == null || cabinet.Rules == null || hits < 2)
            {
                return;
            }

            var rate = cabinet.Rules.MultiHitRate(hits);
            label.SetText("×" + rate.ToString("0.##", CultureInfo.InvariantCulture));
            label.enabled = true;
            label.rectTransform.localScale = Vector3.one * popScale;
            _shownAt = Time.unscaledTime;
        }

        private void Update()
        {
            if (_shownAt < 0f)
            {
                return;
            }

            var t = popSeconds > 0f ? Mathf.Clamp01((Time.unscaledTime - _shownAt) / popSeconds) : 1f;
            var eased = 1f - (1f - t) * (1f - t);
            label.rectTransform.localScale = Vector3.one * Mathf.Lerp(popScale, 1f, eased);

            // 出目が決まってから揃いのターンが始まるまでの間は残す。ターンが終わり、揃いの通知も終わったら消す。
            var turnOver = battle == null || !battle.IsAlignTurn;
            if (t >= 1f && turnOver && !cabinet.IsSpinning)
            {
                label.enabled = false;
                _shownAt = -1f;
            }
        }
    }
}
