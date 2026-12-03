using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnitySlotTower.Core.Slot;
using UnitySlotTower.Slot;

namespace UnitySlotTower.Battle
{
    /// <summary>
    /// spec 018 FR-006: 二重・三重の倍率の数字（案 A「リールで数えて、盤面に叩き込む」、見本は Artifacts/design/multihit.html）。
    /// 1. リールの段の2本目でリール窓の上の縁に ×1.2 がハンコのように押される。3本目で ×1.5 に跳ね上がり、色が燃える色に変わる。
    /// 2. 玉（<see cref="ReelSweepEffect"/>）が飛び立つと一緒に右側を上がり、盤面の上で溜めて震え、玉と一緒に盤面の中央へ叩きつけられる。
    /// 3. 盤面の上端へ縮んで残り、盤面の段で効果が出るたびに脈打つ。揃いのターンが終わると消える。
    /// 一重では出さない。数字だけなので文字なし版でも出す。座標は層の中心から（<see cref="ReelSweepEffect"/> と同じ大きさの層に置く）。
    /// </summary>
    public sealed class MultiHitLabel : MonoBehaviour
    {
        private enum Phase { Hidden, OnReels, Following, Slammed, Docked, Leaving }

        [SerializeField] private SlotCabinet cabinet;
        [SerializeField] private BattleController battle;
        [SerializeField] private ReelSweepEffect sweep;
        [SerializeField] private TMP_Text label;
        [SerializeField] private Texture2D sparkTexture;
        [SerializeField] private Texture2D ringTexture;
        [SerializeField] private Shader additiveShader;

        [Header("大きさ（文字の大きさ）と傾き")]
        [SerializeField] private float reelFontSize = 150f;
        [SerializeField] private float slamFontSize = 240f;
        [SerializeField] private float dockScale = 0.5f;
        [SerializeField] private float tilt = -6f;

        [Header("位置")]
        [Tooltip("リール窓の上の縁からの高さ（層の高さに対する割合）。")]
        [SerializeField] private float reelLift = 0.03f;
        [Tooltip("盤面に着いた所から、残る位置までの高さ（層の高さに対する割合）。")]
        [SerializeField] private float dockRise = 0.12f;
        [Tooltip("玉が来ないときに叩きつける位置（層の中心から、層の高さに対する割合）。")]
        [SerializeField] private float fallbackBoardY = 0.22f;

        [Header("時間（秒）")]
        [SerializeField] private float stampSeconds = 0.35f;
        [SerializeField] private float slamHoldSeconds = 0.45f;
        [SerializeField] private float dockSeconds = 0.3f;
        [SerializeField] private float fadeSeconds = 0.3f;
        [SerializeField] private float orbWaitSeconds = 3f;

        [Header("色（上・下）")]
        [SerializeField] private Color doubleTop = new Color(1f, 0.97f, 0.75f);
        [SerializeField] private Color doubleBottom = new Color(0.9f, 0.55f, 0f);
        [SerializeField] private Color tripleTop = new Color(1f, 0.92f, 0.45f);
        [SerializeField] private Color tripleBottom = new Color(0.85f, 0.08f, 0.04f);

        private const int SparkCount = 28;
        private const int RingCount = 3;

        private RectTransform _layer;
        private RectTransform _rect;
        private readonly RawImage[] _sparks = new RawImage[SparkCount];
        private readonly Vector2[] _sparkVelocity = new Vector2[SparkCount];
        private readonly float[] _sparkLife = new float[SparkCount];
        private readonly float[] _sparkAge = new float[SparkCount];
        private readonly RawImage[] _rings = new RawImage[RingCount];
        private readonly float[] _ringAge = new float[RingCount];
        private readonly float[] _ringSize = new float[RingCount];
        private readonly Vector3[] _corners = new Vector3[4];
        private Material _additive;

        private Phase _phase;
        private int _hits;
        private int _tier;
        private float _phaseAge;
        private float _popAge = 99f;
        private float _popFrom = 1f;
        private float _popTo = 1f;
        private float _pulseAge = 99f;
        private Vector2 _position;
        private Vector2 _from;
        private Vector2 _dock;
        private bool _trembling;

        /// <summary>今出している倍率の文字（出していなければ空）。テスト用。</summary>
        public string ShownText => label != null && label.enabled ? label.text : string.Empty;

        /// <summary>盤面に叩きつけた回数（テスト用）。</summary>
        public int SlamCount { get; private set; }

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
            if (additiveShader != null)
            {
                _additive = new Material(additiveShader);
            }

            for (var i = 0; i < SparkCount; i++)
            {
                _sparks[i] = CreateImage("Spark", sparkTexture);
            }

            for (var i = 0; i < RingCount; i++)
            {
                _rings[i] = CreateImage("Ring", ringTexture);
            }

            _rect.SetAsLastSibling();
        }

        private void OnDestroy()
        {
            if (_additive != null)
            {
                Destroy(_additive);
            }
        }

        private void OnEnable()
        {
            if (cabinet != null)
            {
                cabinet.Settled += OnSettled;
                cabinet.LineSwept += OnLineSwept;
                cabinet.Aligned += OnAligned;
            }

            if (sweep != null)
            {
                sweep.OrbArrived += OnOrbArrived;
            }
        }

        private void OnDisable()
        {
            if (cabinet != null)
            {
                cabinet.Settled -= OnSettled;
                cabinet.LineSwept -= OnLineSwept;
                cabinet.Aligned -= OnAligned;
            }

            if (sweep != null)
            {
                sweep.OrbArrived -= OnOrbArrived;
            }
        }

        private void OnSettled(int hits)
        {
            _hits = hits;
            if (hits < 2)
            {
                Hide();
            }
        }

        // リールの段: 2本目で押し、3本目で跳ね上げる。
        private void OnLineSwept(SlotLineHit hit, int index)
        {
            if (label == null || cabinet.Rules == null || _hits < 2 || index < 2)
            {
                return;
            }

            var window = LocalRect(cabinet.ReelWindowRect);
            _position = new Vector2(window.center.x, window.yMax + _layer.rect.height * reelLift);
            _tier = index;
            SetText(cabinet.Rules.MultiHitRate(index), index);
            label.fontSize = reelFontSize;
            label.enabled = true;
            if (index == 2)
            {
                Pop(2.6f, 1f);
                Burst(_position, 12, 0.6f, false);
            }
            else
            {
                Pop(1.5f, 1.1f);
                Burst(_position, 22, 0.8f, true);
            }

            _phase = Phase.OnReels;
            _phaseAge = 0f;
        }

        // 盤面の段: 効果が出るたびに脈打つ。
        private void OnAligned(SlotSymbol symbol)
        {
            if (_phase == Phase.Slammed || _phase == Phase.Docked)
            {
                _pulseAge = 0f;
            }
        }

        private void OnOrbArrived(Vector2 position)
        {
            if (_phase == Phase.OnReels || _phase == Phase.Following)
            {
                Slam(position);
            }
        }

        private void Slam(Vector2 position)
        {
            _position = position;
            _dock = position + new Vector2(0f, _layer.rect.height * dockRise);
            label.fontSize = slamFontSize;
            _trembling = false;
            Pop(1.8f, 1f);
            Burst(position, 30, 1.2f, _tier >= 3);
            _phase = Phase.Slammed;
            _phaseAge = 0f;
            SlamCount++;
        }

        private void Update()
        {
            var dt = Time.deltaTime;
            StepEffects(dt);
            if (_phase == Phase.Hidden || label == null)
            {
                return;
            }

            _phaseAge += dt;
            _popAge += dt;
            _pulseAge += dt;
            var turnOver = battle == null || !battle.IsAlignTurn;
            switch (_phase)
            {
                case Phase.OnReels:
                    if (sweep != null && sweep.TryGetLeadOrb(out _, out _))
                    {
                        _phase = Phase.Following;
                        _phaseAge = 0f;
                    }
                    else if (_phaseAge > orbWaitSeconds || (turnOver && !cabinet.IsSpinning))
                    {
                        Slam(new Vector2(0f, _layer.rect.height * fallbackBoardY));
                    }

                    break;
                case Phase.Following:
                    if (sweep != null && sweep.TryGetLeadOrb(out var orb, out var charging))
                    {
                        // 玉の少し上を一緒に飛ぶ。
                        _position = orb + new Vector2(0f, reelFontSize * 0.45f);
                        _trembling = charging;
                    }
                    else if (_phaseAge > orbWaitSeconds)
                    {
                        Slam(new Vector2(0f, _layer.rect.height * fallbackBoardY));
                    }

                    break;
                case Phase.Slammed:
                    if (_phaseAge >= slamHoldSeconds)
                    {
                        _phase = Phase.Docked;
                        _phaseAge = 0f;
                        _from = _position;
                    }

                    break;
                case Phase.Docked:
                    {
                        var t = dockSeconds > 0f ? Mathf.Clamp01(_phaseAge / dockSeconds) : 1f;
                        var eased = 1f - (1f - t) * (1f - t);
                        _position = Vector2.Lerp(_from, _dock, eased);
                        if (t >= 1f && turnOver)
                        {
                            _phase = Phase.Leaving;
                            _phaseAge = 0f;
                        }
                    }

                    break;
                case Phase.Leaving:
                    if (_phaseAge >= fadeSeconds)
                    {
                        Hide();
                        return;
                    }

                    break;
            }

            Draw();
        }

        private void Draw()
        {
            var pop = Mathf.Clamp01(_popAge / stampSeconds);
            // 行き過ぎて戻る（オーバーシュート）。
            var back = 1f + 2.2f * Mathf.Pow(pop - 1f, 3f) + 1.2f * Mathf.Pow(pop - 1f, 2f);
            var scale = Mathf.LerpUnclamped(_popFrom, _popTo, back);
            if (_phase == Phase.Docked)
            {
                var t = dockSeconds > 0f ? Mathf.Clamp01(_phaseAge / dockSeconds) : 1f;
                scale = Mathf.Lerp(_popTo, dockScale, 1f - (1f - t) * (1f - t));
            }
            else if (_phase == Phase.Leaving)
            {
                scale = dockScale;
            }

            if (_pulseAge < 0.3f)
            {
                scale *= 1f + 0.25f * (1f - _pulseAge / 0.3f);
            }

            var shake = _trembling ? new Vector2(Random.Range(-4f, 4f), Random.Range(-3f, 3f)) : Vector2.zero;
            _rect.anchoredPosition = _position + shake;
            _rect.localScale = Vector3.one * scale;
            _rect.localRotation = Quaternion.Euler(0f, 0f, tilt);

            var alpha = _phase == Phase.Leaving ? 1f - Mathf.Clamp01(_phaseAge / fadeSeconds) : 1f;
            // 押された瞬間と脈打つ瞬間は白く光る。
            var flash = Mathf.Max(1f - Mathf.Clamp01(_popAge / 0.15f), _pulseAge < 0.2f ? 1f - _pulseAge / 0.2f : 0f);
            label.color = new Color(1f, 1f, 1f, alpha);
            var top = _tier >= 3 ? tripleTop : doubleTop;
            var bottom = _tier >= 3 ? tripleBottom : doubleBottom;
            top = Color.Lerp(top, Color.white, flash);
            bottom = Color.Lerp(bottom, Color.white, flash * 0.7f);
            label.colorGradient = new VertexGradient(top, top, bottom, bottom);
        }

        private void SetText(double rate, int tier)
        {
            label.SetText("×" + rate.ToString("0.##", CultureInfo.InvariantCulture));
            label.enableVertexGradient = true;
            _tier = tier;
        }

        private void Pop(float from, float to)
        {
            _popFrom = from;
            _popTo = to;
            _popAge = 0f;
        }

        private void Hide()
        {
            _phase = Phase.Hidden;
            _trembling = false;
            if (label != null)
            {
                label.enabled = false;
            }
        }

        // 星の粒と輪を散らす。hot は三重（燃える色）。
        private void Burst(Vector2 at, int count, float size, bool hot)
        {
            var spark = hot ? new Color(1f, 0.55f, 0.15f) : new Color(1f, 0.9f, 0.45f);
            var spawned = 0;
            for (var i = 0; i < SparkCount && spawned < count; i++)
            {
                if (_sparks[i] == null || _sparks[i].enabled)
                {
                    continue;
                }

                var dir = Random.insideUnitCircle.normalized;
                _sparks[i].enabled = true;
                _sparks[i].color = spark;
                _sparks[i].rectTransform.anchoredPosition = at;
                _sparkVelocity[i] = dir * Random.Range(500f, 1100f) * size;
                _sparkLife[i] = Random.Range(0.35f, 0.6f);
                _sparkAge[i] = 0f;
                spawned++;
            }

            for (var r = 0; r < 2; r++)
            {
                for (var i = 0; i < RingCount; i++)
                {
                    if (_rings[i] == null || _rings[i].enabled)
                    {
                        continue;
                    }

                    _rings[i].enabled = true;
                    _rings[i].color = r == 0 ? Color.white : spark;
                    _rings[i].rectTransform.anchoredPosition = at;
                    _ringAge[i] = -0.06f * r;
                    _ringSize[i] = 700f * size * (r == 0 ? 1f : 1.4f);
                    break;
                }
            }
        }

        private void StepEffects(float dt)
        {
            for (var i = 0; i < SparkCount; i++)
            {
                var s = _sparks[i];
                if (s == null || !s.enabled)
                {
                    continue;
                }

                _sparkAge[i] += dt;
                var t = _sparkAge[i] / _sparkLife[i];
                if (t >= 1f)
                {
                    s.enabled = false;
                    continue;
                }

                _sparkVelocity[i] *= Mathf.Exp(-4f * dt);
                var rect = s.rectTransform;
                rect.anchoredPosition += _sparkVelocity[i] * dt;
                var size = Mathf.Lerp(70f, 12f, t);
                rect.sizeDelta = new Vector2(size, size);
                rect.localRotation = Quaternion.Euler(0f, 0f, _sparkAge[i] * 400f + i * 37f);
                var c = s.color;
                s.color = new Color(c.r, c.g, c.b, 1f - t);
            }

            for (var i = 0; i < RingCount; i++)
            {
                var r = _rings[i];
                if (r == null || !r.enabled)
                {
                    continue;
                }

                _ringAge[i] += dt;
                var t = Mathf.Clamp01(_ringAge[i] / 0.45f);
                if (_ringAge[i] >= 0.45f)
                {
                    r.enabled = false;
                    continue;
                }

                var size = Mathf.Lerp(60f, _ringSize[i], 1f - (1f - t) * (1f - t));
                r.rectTransform.sizeDelta = new Vector2(size, size);
                var c = r.color;
                r.color = new Color(c.r, c.g, c.b, _ringAge[i] < 0f ? 0f : 1f - t);
            }
        }

        private RawImage CreateImage(string name, Texture2D texture)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.gameObject.layer = gameObject.layer;
            rect.SetParent(_layer, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            var image = rect.gameObject.AddComponent<RawImage>();
            image.texture = texture;
            image.material = _additive;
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
