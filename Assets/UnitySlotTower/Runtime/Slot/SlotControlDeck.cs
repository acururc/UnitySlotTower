using UnityEngine;
using UnityEngine.UI;
using UnitySlotTower.Ui;

namespace UnitySlotTower.Slot
{
    /// <summary>
    /// 札とリールの間の操作部の動き（spec 032 FR-002・FR-007・FR-009）。レバーは叩くと下がって戻る。回っているリールの上の
    /// ストップボタンは青く光り、止まると消える（光るだけで押せない）。回っている間は賭けボタンの地を暗くする。
    /// </summary>
    public sealed class SlotControlDeck : MonoBehaviour
    {
        [SerializeField] private SlotCabinet cabinet;
        [Tooltip("レバーの玉と棒（棒は下端が支点）。")]
        [SerializeField] private RectTransform knob;
        [SerializeField] private RectTransform stick;
        [Tooltip("左・中・右のストップボタンの、光っている絵。")]
        [SerializeField] private Graphic[] stopLights = new Graphic[3];
        [SerializeField] private NeonFrame betFace;
        [SerializeField] private Color betReady = Color.white;
        [SerializeField] private Color betLocked = Color.gray;
        [SerializeField] private float leverDrop = 28f;
        [Tooltip("筐体の光。ボスや結果の色が付いている間は、レバーの輪と段の下の線を同じ色にする（spec 032 FR-004）。")]
        [SerializeField] private SlotCabinetLights lights;
        [SerializeField] private Graphic ring;
        [SerializeField] private NeonFrame glowLine;
        [SerializeField] private Color accent = Color.cyan;

        private const float DownSeconds = 0.06f;
        private const float HoldSeconds = 0.07f;
        private const float BackSeconds = 0.22f;
        private const float RefusedDrop = 0.35f;
        private const float AccentPerSecond = 4f;

        private Vector2 _knobHome;
        private float _stickLength;
        private float _leverAt = float.NegativeInfinity;
        private float _leverAmount = 1f;
        private bool _moving;
        private bool? _shownSpinning;

        /// <summary>index 番目（0 から）のストップボタンが光っているか。</summary>
        public bool IsLit(int index) => stopLights[index].enabled;

        /// <summary>レバーが下がっている量（0〜1）。</summary>
        public float LeverPress { get; private set; }

        private void Awake()
        {
            _knobHome = knob.anchoredPosition;
            _stickLength = stick.sizeDelta.y;
            foreach (var light in stopLights) light.enabled = false;
        }

        private void OnEnable()
        {
            cabinet.LeverPulled += OnPulled;
            cabinet.LeverRefused += OnRefused;
            cabinet.ReelStopped += OnStopped;
            cabinet.SpinCancelled += OnCancelled;
        }

        private void OnDisable()
        {
            cabinet.LeverPulled -= OnPulled;
            cabinet.LeverRefused -= OnRefused;
            cabinet.ReelStopped -= OnStopped;
            cabinet.SpinCancelled -= OnCancelled;
        }

        private void OnPulled()
        {
            Press(1f);
            foreach (var light in stopLights) light.enabled = true;
        }

        private void OnRefused() => Press(RefusedDrop);

        private void OnStopped(int reel) => stopLights[reel].enabled = false;

        private void OnCancelled()
        {
            foreach (var light in stopLights) light.enabled = false;
        }

        private void Press(float amount)
        {
            _leverAt = Time.unscaledTime;
            _leverAmount = amount;
            _moving = true;
        }

        private void ShowAccent()
        {
            if (lights == null) return;
            var target = lights.HasMood ? lights.MoodColor : accent;
            target.a = 1f;
            if (ring.color == target) return;
            var step = AccentPerSecond * Time.unscaledDeltaTime;
            var now = ring.color;
            var next = new Color(Mathf.MoveTowards(now.r, target.r, step), Mathf.MoveTowards(now.g, target.g, step), Mathf.MoveTowards(now.b, target.b, step), 1f);
            ring.color = next;
            glowLine.color = next;
            glowLine.LineColor = next;
        }

        private void LateUpdate()
        {
            ShowAccent();
            var spinning = cabinet.IsSpinning;
            if (spinning != _shownSpinning)
            {
                _shownSpinning = spinning;
                betFace.color = spinning ? betLocked : betReady;
            }

            if (!_moving) return;
            var t = Time.unscaledTime - _leverAt;
            if (t < DownSeconds) LeverPress = t / DownSeconds;
            else if (t < DownSeconds + HoldSeconds) LeverPress = 1f;
            else
            {
                // 戻りは少し行き過ぎてから止まる。
                var back = Mathf.Clamp01((t - DownSeconds - HoldSeconds) / BackSeconds);
                LeverPress = (1f - back) * Mathf.Cos(back * Mathf.PI * 1.1f);
                _moving = back < 1f;
            }

            if (!_moving) LeverPress = 0f;
            var drop = LeverPress * _leverAmount * leverDrop;
            knob.anchoredPosition = _knobHome + Vector2.down * drop;
            stick.sizeDelta = new Vector2(stick.sizeDelta.x, _stickLength - drop);
        }
    }
}
