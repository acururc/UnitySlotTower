using UnityEngine;
using UnityEngine.UI;

namespace UnitySlotTower.Ui
{
    /// <summary>斜めの目盛りの列（spec 032 FR-003・FR-004）。左から数だけ灯す。スライダーを付けると、その値の割合だけ灯す（音量）。</summary>
    public sealed class SegmentBar : MonoBehaviour
    {
        [SerializeField] private Graphic[] segments = System.Array.Empty<Graphic>();
        [SerializeField] private Color onColor = Color.white;
        [SerializeField] private Color offColor = new Color(0.08f, 0.12f, 0.18f, 1f);
        [SerializeField] private Slider slider;

        private Color? _tint;

        /// <summary>灯っている数。</summary>
        public int Lit { get; private set; } = -1;

        public int Count => segments.Length;
        public Color ColorOf(int index) => segments[index].color;

        private void OnEnable()
        {
            if (slider == null) return;
            slider.onValueChanged.AddListener(OnSlider);
            OnSlider(slider.value);
        }

        private void OnDisable()
        {
            if (slider != null) slider.onValueChanged.RemoveListener(OnSlider);
        }

        // 値だけを通知なしで変えられても付いていく。
        private void LateUpdate()
        {
            if (slider != null) OnSlider(slider.value);
        }

        private void OnSlider(float value) =>
            Show(Mathf.CeilToInt(Mathf.InverseLerp(slider.minValue, slider.maxValue, value) * segments.Length - 0.001f));

        /// <summary>左から count 個を灯す。tint があれば灯す色を替える。</summary>
        public void Show(int count, Color? tint = null)
        {
            count = Mathf.Clamp(count, 0, segments.Length);
            if (count == Lit && tint == _tint) return;
            Lit = count;
            _tint = tint;
            for (var i = 0; i < segments.Length; i++) segments[i].color = i < count ? tint ?? onColor : offColor;
        }
    }
}
