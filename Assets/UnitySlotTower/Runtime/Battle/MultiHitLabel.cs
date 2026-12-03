using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnitySlotTower.Core.Slot;
using UnitySlotTower.Slot;

namespace UnitySlotTower.Battle
{
    /// <summary>
    /// spec 018 FR-006: 二重・三重の倍率の数字（案 A2「台が溜めて、一発で決める」、見本は Artifacts/design/multihit.html）。
    /// 1. 溜め: リールの段で揃うたびにリール窓の縁が熱くなる（数字はまだ出さない）。
    /// 2. 止め: 最後の1本が走り切る瞬間に画面を一瞬暗くして止める。
    /// 3. ドン: 倍率をリール窓の真ん中に最初から最大の大きさで出す（拡大縮小なし）。明暗のフラッシュ、強→弱の揺れ、台の LED の波。
    /// 4. 静止して見せ、横につぶれて一瞬で消える。玉と盤面の段はその後（slot_rules.csv の multi_hit_pause_seconds だけ遅れる）。
    /// 一重では何もしない。数字だけなので文字なし版でも出す。座標は層の中心から（<see cref="ReelSweepEffect"/> と同じ大きさの層に置く）。
    /// </summary>
    public sealed class MultiHitLabel : MonoBehaviour
    {
        private enum Phase { Idle, Building, Frozen, Shown, Leaving }

        [SerializeField] private SlotCabinet cabinet;
        [SerializeField] private TMP_Text label;
        [SerializeField] private SlotCabinetLights lights;
        [Tooltip("揺らす画面（Portrait Root）。")]
        [SerializeField] private RectTransform shakeTarget;

        [Header("数字")]
        [SerializeField] private float doubleFontSize = 230f;
        [SerializeField] private float tripleFontSize = 280f;
        [SerializeField] private float tilt = -4f;

        [Header("時間（秒）")]
        [Tooltip("最後のラインが走り始めてから止めるまで（リール1本ぶんの秒数に対する割合）。")]
        [SerializeField] private float freezeAtLineRatio = 0.8f;
        [SerializeField] private float doubleFreezeSeconds = 0.12f;
        [SerializeField] private float tripleFreezeSeconds = 0.18f;
        [SerializeField] private float holdSeconds = 0.6f;
        [SerializeField] private float squashSeconds = 0.12f;
        [SerializeField] private float flashSeconds = 0.42f;
        [SerializeField] private float frameFadeSeconds = 0.5f;

        [Header("揺れ・暗さ")]
        [SerializeField] private float doubleShakePixels = 14f;
        [SerializeField] private float tripleShakePixels = 24f;
        [SerializeField] private float shakeSeconds = 0.3f;
        [SerializeField, Range(0f, 1f)] private float freezeDim = 0.55f;

        [Header("リール窓の縁（揃うたびに熱くなる）")]
        [SerializeField] private float[] frameThickness = { 10f, 16f, 24f };
        [SerializeField] private float[] framePulseSpeed = { 0f, 18f, 32f };
        [SerializeField] private Color[] frameColors =
        {
            new Color(1f, 0.82f, 0.35f, 0.55f), new Color(1f, 0.78f, 0.3f, 0.85f), new Color(1f, 0.4f, 0.12f, 1f),
        };

        [Header("数字の色（上・下）")]
        [SerializeField] private Color doubleTop = new Color(1f, 0.97f, 0.75f);
        [SerializeField] private Color doubleBottom = new Color(0.9f, 0.55f, 0f);
        [SerializeField] private Color tripleTop = new Color(1f, 0.95f, 0.5f);
        [SerializeField] private Color tripleBottom = new Color(0.85f, 0.08f, 0.04f);

        // 明暗のフラッシュ（明るい・暗いを交互に、見本と同じ並び）。
        private static readonly Color[] FlashSteps =
        {
            new Color(1f, 0.94f, 0.78f, 0.75f), new Color(0f, 0f, 0f, 0.45f), new Color(1f, 0.78f, 0.47f, 0.45f), new Color(0f, 0f, 0f, 0.25f),
        };

        private RectTransform _layer;
        private RectTransform _rect;
        private readonly Image[] _edges = new Image[4];
        private Image _dim;
        private Image _flash;
        private readonly Vector3[] _corners = new Vector3[4];

        private Phase _phase;
        private int _hits;
        private int _level;
        private float _phaseAge;
        private float _freezeWait = -1f;
        private float _frameAge;
        private float _frameFade = -1f;
        private float _flashAge = 99f;
        private float _shakeAge = 99f;
        private float _shakePixels;
        private Vector2 _shakeBase;
        private bool _shaking;

        /// <summary>今出している倍率の文字（出していなければ空）。テスト用。</summary>
        public string ShownText => label != null && label.enabled ? label.text : string.Empty;

        /// <summary>倍率を出した（ドン）回数（テスト用）。</summary>
        public int BangCount { get; private set; }

        /// <summary>リール窓の縁の熱さ（0〜3、テスト用）。</summary>
        public int FrameLevel => _level;

        private void Awake()
        {
            _layer = (RectTransform)transform;
            if (label == null)
            {
                return;
            }

            _rect = label.rectTransform;
            _rect.anchorMin = _rect.anchorMax = _rect.pivot = new Vector2(0.5f, 0.5f);
            label.enabled = false;
            for (var i = 0; i < _edges.Length; i++)
            {
                _edges[i] = CreateImage("Frame Edge", false);
            }

            _dim = CreateImage("Freeze Dim", true);
            _flash = CreateImage("Bang Flash", true);
            _dim.color = Color.black;
            _rect.SetAsLastSibling();
        }

        private void OnEnable()
        {
            if (cabinet != null)
            {
                cabinet.Settled += OnSettled;
                cabinet.LineSwept += OnLineSwept;
            }
        }

        private void OnDisable()
        {
            if (cabinet != null)
            {
                cabinet.Settled -= OnSettled;
                cabinet.LineSwept -= OnLineSwept;
            }

            StopShake();
        }

        private void OnSettled(int hits)
        {
            _hits = hits;
            if (hits < 2)
            {
                ResetAll();
            }
        }

        // 溜め: 揃うたびに縁が熱くなる。最後の1本で止める時刻を決める。
        private void OnLineSwept(SlotLineHit hit, int index)
        {
            if (label == null || _hits < 2)
            {
                return;
            }

            _level = Mathf.Clamp(index, 1, 3);
            _frameFade = -1f;
            _phase = Phase.Building;
            if (index >= _hits)
            {
                _freezeWait = cabinet.ReelLineSeconds * freezeAtLineRatio;
            }
        }

        private void Update()
        {
            var dt = Time.deltaTime;
            _frameAge += dt;
            _flashAge += dt;
            StepShake(dt);
            if (label == null)
            {
                return;
            }

            if (_freezeWait >= 0f)
            {
                _freezeWait -= dt;
                if (_freezeWait < 0f)
                {
                    _phase = Phase.Frozen;
                    _phaseAge = 0f;
                }
            }

            _phaseAge += dt;
            switch (_phase)
            {
                case Phase.Frozen:
                    _dim.enabled = true;
                    _dim.color = new Color(0f, 0f, 0f, freezeDim);
                    if (_phaseAge >= (_hits >= 3 ? tripleFreezeSeconds : doubleFreezeSeconds))
                    {
                        Bang();
                    }

                    break;
                case Phase.Shown:
                    if (_phaseAge >= holdSeconds)
                    {
                        _phase = Phase.Leaving;
                        _phaseAge = 0f;
                        _frameFade = 0f;
                    }

                    break;
                case Phase.Leaving:
                    {
                        // 横につぶれて消える。
                        var t = squashSeconds > 0f ? Mathf.Clamp01(_phaseAge / squashSeconds) : 1f;
                        _rect.localScale = new Vector3(Mathf.Lerp(1f, 1.25f, t), Mathf.Lerp(1f, 0.05f, t * t), 1f);
                        if (t >= 1f)
                        {
                            label.enabled = false;
                            _phase = Phase.Idle;
                        }
                    }

                    break;
            }

            DrawFrame(dt);
            DrawFlash();
        }

        private void Bang()
        {
            _dim.enabled = false;
            var rate = cabinet.Rules != null ? cabinet.Rules.MultiHitRate(Mathf.Clamp(_hits, 1, 3)) : 1.0;
            label.SetText("×" + rate.ToString("0.##", CultureInfo.InvariantCulture));
            label.fontSize = _hits >= 3 ? tripleFontSize : doubleFontSize;
            label.enableVertexGradient = true;
            var top = _hits >= 3 ? tripleTop : doubleTop;
            var bottom = _hits >= 3 ? tripleBottom : doubleBottom;
            label.colorGradient = new VertexGradient(top, top, bottom, bottom);
            label.color = Color.white;
            var window = LocalRect(cabinet.ReelWindowRect);
            _rect.anchoredPosition = window.center;
            _rect.localScale = Vector3.one;
            _rect.localRotation = Quaternion.Euler(0f, 0f, tilt);
            label.enabled = true;
            _level = 3;
            _flashAge = 0f;
            Shake(_hits >= 3 ? tripleShakePixels : doubleShakePixels);
            if (lights != null)
            {
                lights.Flash(_hits >= 3 ? SlotSymbol.Red7 : SlotSymbol.Coin, SlotMachine.MaxBet);
            }

            _phase = Phase.Shown;
            _phaseAge = 0f;
            BangCount++;
        }

        private void DrawFrame(float dt)
        {
            if (_frameFade >= 0f)
            {
                _frameFade += dt;
                if (_frameFade >= frameFadeSeconds)
                {
                    _level = 0;
                    _frameFade = -1f;
                }
            }

            var on = _level > 0;
            for (var i = 0; i < _edges.Length; i++)
            {
                _edges[i].enabled = on;
            }

            if (!on)
            {
                return;
            }

            var k = Mathf.Clamp(_level, 1, 3) - 1;
            var thickness = Pick(frameThickness, k, 12f);
            var speed = Pick(framePulseSpeed, k, 0f);
            var color = k < frameColors.Length ? frameColors[k] : Color.white;
            var pulse = speed > 0f ? 0.75f + 0.25f * Mathf.Sin(_frameAge * speed) : 1f;
            var fade = _frameFade >= 0f && frameFadeSeconds > 0f ? 1f - _frameFade / frameFadeSeconds : 1f;
            var c = new Color(color.r * pulse, color.g * pulse, color.b * pulse, color.a * fade);
            var r = LocalRect(cabinet.ReelWindowRect);
            // 上・下・左・右の4本で縁を囲む（外側にはみ出す）。
            Place(_edges[0], new Vector2(r.center.x, r.yMax + thickness * 0.5f), new Vector2(r.width + thickness * 2f, thickness), c);
            Place(_edges[1], new Vector2(r.center.x, r.yMin - thickness * 0.5f), new Vector2(r.width + thickness * 2f, thickness), c);
            Place(_edges[2], new Vector2(r.xMin - thickness * 0.5f, r.center.y), new Vector2(thickness, r.height), c);
            Place(_edges[3], new Vector2(r.xMax + thickness * 0.5f, r.center.y), new Vector2(thickness, r.height), c);
        }

        private void DrawFlash()
        {
            if (flashSeconds <= 0f || _flashAge >= flashSeconds)
            {
                _flash.enabled = false;
                return;
            }

            var step = Mathf.Min(FlashSteps.Length - 1, (int)(_flashAge / flashSeconds * (FlashSteps.Length + 1)));
            _flash.enabled = true;
            _flash.color = FlashSteps[step];
        }

        private void Shake(float pixels)
        {
            if (shakeTarget == null || pixels <= 0f)
            {
                return;
            }

            if (!_shaking)
            {
                _shakeBase = shakeTarget.anchoredPosition;
                _shaking = true;
            }

            _shakePixels = pixels;
            _shakeAge = 0f;
        }

        // 最初に強く、だんだん収まる。少しだけランダム。
        private void StepShake(float dt)
        {
            if (!_shaking)
            {
                return;
            }

            _shakeAge += dt;
            var t = shakeSeconds > 0f ? _shakeAge / shakeSeconds : 1f;
            if (t >= 1f)
            {
                StopShake();
                return;
            }

            var amplitude = _shakePixels * (1f - t) * (1f - t);
            var sign = ((int)(_shakeAge * 40f) & 1) == 0 ? 1f : -1f;
            var offset = new Vector2(sign * amplitude, -sign * amplitude * 0.6f) + Random.insideUnitCircle * amplitude * 0.3f;
            shakeTarget.anchoredPosition = _shakeBase + offset;
        }

        private void StopShake()
        {
            if (_shaking && shakeTarget != null)
            {
                shakeTarget.anchoredPosition = _shakeBase;
            }

            _shaking = false;
        }

        private void ResetAll()
        {
            _phase = Phase.Idle;
            _freezeWait = -1f;
            _level = 0;
            _frameFade = -1f;
            if (label != null)
            {
                label.enabled = false;
            }

            if (_dim != null)
            {
                _dim.enabled = false;
            }
        }

        private static void Place(Image image, Vector2 center, Vector2 size, Color color)
        {
            image.rectTransform.anchoredPosition = center;
            image.rectTransform.sizeDelta = size;
            image.color = color;
        }

        private static float Pick(float[] values, int index, float fallback) =>
            values != null && values.Length > 0 ? values[Mathf.Min(index, values.Length - 1)] : fallback;

        private Image CreateImage(string name, bool fullScreen)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.gameObject.layer = gameObject.layer;
            rect.SetParent(_layer, false);
            if (fullScreen)
            {
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = Vector2.zero;
                rect.offsetMax = Vector2.zero;
            }
            else
            {
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            }

            var image = rect.gameObject.AddComponent<Image>();
            image.raycastTarget = false;
            image.enabled = false;
            return image;
        }

        // 対象の四隅を、この層の中心からの座標に直す（ReelSweepEffect と同じ）。
        private Rect LocalRect(RectTransform target)
        {
            target.GetWorldCorners(_corners);
            Vector2 min = _layer.InverseTransformPoint(_corners[0]);
            Vector2 max = _layer.InverseTransformPoint(_corners[2]);
            var offset = _layer.rect.size * (_layer.pivot - new Vector2(0.5f, 0.5f));
            return Rect.MinMaxRect(min.x + offset.x, min.y + offset.y, max.x + offset.x, max.y + offset.y);
        }
    }
}
