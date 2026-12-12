using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnitySlotTower.Core.Slot;
using UnitySlotTower.Slot;

namespace UnitySlotTower.Battle
{
    /// <summary>
    /// 揃ったラインのリールの上の演出（spec 017 FR-003・FR-005・FR-007）。筐体のリールの段（<see cref="SlotCabinet.LineSwept"/>）で、
    /// そのラインの3マスを左から右へ「先頭」が走る。走っている間はリール窓を暗くし、通った跡に出目の色の帯を残す。
    /// 先頭が通ったマスはそのまま出目ごとに燃え続ける（赤7 炎・白7 凍る・緑7 光の柱・黄7 毒の泡・バーと青7 闘気・コイン 金貨）。
    /// 走り終えると右端に出目の玉が溜まり、その回の最後のラインが走り終えたら玉がカーブを描いて戦闘モニターへ飛び上がる
    /// （視線をリールから盤面へ運ぶ）。賭け枚数が多いほど粒が多く大きく、揺れが強い。
    /// 粒は UI の RawImage を使い回し、光るものは加算（<see cref="additiveShader"/>）。時間は Time.deltaTime なので一時停止で止まり、倍速で速い。
    /// </summary>
    public sealed class ReelSweepEffect : MonoBehaviour
    {
        private const int MaxParticles = 1000;

        [SerializeField] private SlotCabinet cabinet;
        [Tooltip("戦闘モニターを写すカメラ（玉の行き先）。")]
        [SerializeField] private Camera battleCamera;
        [Tooltip("光る粒の加算シェーダー（UnitySlotTower/UI Additive）。")]
        [SerializeField] private Shader additiveShader;

        [Header("素材（Setup がつなぐ）")]
        [SerializeField] private Texture2D flameTexture;
        [SerializeField] private Texture2D fireTexture;
        [SerializeField] private Texture2D sparkTexture;
        [SerializeField] private Texture2D smokeTexture;
        [SerializeField] private Texture2D starTexture;
        [SerializeField] private Texture2D twinkleTexture;
        [SerializeField] private Texture2D circleTexture;
        [SerializeField] private Texture2D scorchTexture;
        [SerializeField] private Texture2D coinTexture;
        [SerializeField] private Texture2D coinGlowTexture;
        [SerializeField] private Texture2D sparkleTexture;
        [SerializeField] private Texture2D greenCircleTexture;
        [SerializeField] private Texture2D barCircleTexture;

        [Header("賭け枚数（1・2・3枚）")]
        [Tooltip("粒の量の倍率。")]
        [SerializeField] private float[] amountByBet = { 1f, 1.6f, 2.4f };
        [Tooltip("粒の大きさの倍率。")]
        [SerializeField] private float[] sizeByBet = { 1f, 1.2f, 1.4f };

        [Header("全体")]
        [Tooltip("先頭から1秒あたりに出す粒の数。")]
        [SerializeField, Min(0f)] private float headRate = 160f;
        [Tooltip("通ったマス1つから1秒あたりに出し続ける粒の数。")]
        [SerializeField, Min(0f)] private float cellRate = 70f;
        [Tooltip("1本の秒数のうち先頭が走る割合（残りは締めと玉）。")]
        [SerializeField, Range(0.3f, 1f)] private float travelShare = 0.65f;
        [Tooltip("走っている間のリール窓の暗さ（0〜1）。")]
        [SerializeField, Range(0f, 1f)] private float dimAlpha = 0.55f;
        [Tooltip("通った跡の帯の明るさ（0〜1）。")]
        [SerializeField, Range(0f, 1f)] private float bandAlpha = 0.6f;
        [Tooltip("先頭が通ったマスの図柄を大きくする倍率と秒数。")]
        [SerializeField, Min(1f)] private float symbolPulse = 1.45f;
        [SerializeField, Min(0.05f)] private float pulseSeconds = 0.3f;
        [Tooltip("マスを通ったときのリール窓の揺れ（px、賭け1枚）と秒数。")]
        [SerializeField, Min(0f)] private float shakePixels = 12f;
        [SerializeField, Min(0.01f)] private float shakeSeconds = 0.25f;
        [Tooltip("2本目・3本目のラインで粒を増やす割合。")]
        [SerializeField, Min(0f)] private float multiLineStep = 0.2f;

        [Header("戦闘モニターへ飛ぶ玉")]
        [Tooltip("玉が右端から盤面の右上の上空まで昇る秒数。")]
        [SerializeField, Min(0.05f)] private float orbRiseSeconds = 0.35f;
        [Tooltip("上空の高さ（モニター中心から、画面の高さに対する割合）。")]
        [SerializeField] private float orbApexHeight = 0.13f;
        [Tooltip("上空での溜めの秒数（縮んで震えながら粒を吸い込む）。")]
        [SerializeField, Min(0f)] private float orbChargeSeconds = 0.3f;
        [Tooltip("溜めが弾けて盤面の中央へ叩き込むまでの秒数（加速しながら落ちる）。")]
        [SerializeField, Min(0.05f)] private float orbLaunchSeconds = 0.18f;
        [Tooltip("玉の大きさ（マスの高さに対する倍率）。")]
        [SerializeField, Min(0f)] private float orbSize = 1.1f;
        [Tooltip("最後のラインを待たずに飛ばすまでの秒数（取りこぼし防止）。")]
        [SerializeField, Min(0.1f)] private float orbMaxWait = 2f;

        private readonly Vector3[] _corners = new Vector3[4];
        private readonly List<Pulse> _pulses = new List<Pulse>();
        private readonly List<Orb> _orbs = new List<Orb>();
        private float _nextLaunchDelay;
        private float _launchDelay;
        private Particle[] _particles;
        private RawImage[] _images;
        private int _activeParticles;
        private int _nextFree;
        private RectTransform _layer;
        private Material _additive;
        private Image _dim;
        private int _sweeping;
        private float _shakeLeft;
        private float _shakeAmplitude;
        private RectTransform _shaken;
        private Vector3 _shakeBase;

        /// <summary>走っている演出があるか（粒・玉・揺れが残っている間も含む）。</summary>
        public bool IsPlaying => _sweeping > 0 || _activeParticles > 0 || _pulses.Count > 0 || _orbs.Count > 0 || _shakeLeft > 0f;

        /// <summary>出ている粒の数（テスト用。演出が終われば 0）。</summary>
        public int ActiveParticleCount => _activeParticles;

        /// <summary>これまでに走らせたラインの数（テスト用）。</summary>
        public int PlayCount { get; private set; }

        /// <summary>戦闘モニターへ飛ばし終えた玉の数（テスト用）。</summary>
        public int OrbArrivedCount { get; private set; }

        /// <summary>玉が戦闘モニターに着いた。位置はこの層の中心からの座標（spec 018 の倍率の数字が合わせる）。</summary>
        public event Action<Vector2> OrbArrived;

        /// <summary>
        /// 飛び立った先頭の玉の位置（この層の中心からの座標）と、盤面の上で溜めている最中か（spec 018 の倍率の数字が一緒に飛ぶ）。
        /// 飛び立った玉がなければ false。
        /// </summary>
        public bool TryGetLeadOrb(out Vector2 position, out bool charging)
        {
            foreach (var orb in _orbs)
            {
                if (orb.Launched)
                {
                    position = orb.Position;
                    charging = orb.FlightAge >= orbRiseSeconds && orb.FlightAge < orbRiseSeconds + orbChargeSeconds + orb.Delay;
                    return true;
                }
            }

            position = Vector2.zero;
            charging = false;
            return false;
        }

        /// <summary>直近に走らせたラインの図柄・行・賭け枚数（テスト用）。</summary>
        public SlotSymbol? LastSymbol { get; private set; }

        public int LastRow { get; private set; }
        public int LastPower { get; private set; }

        private struct Particle
        {
            public bool Active;
            public bool Additive;
            public bool Align;
            public Vector2 Position;
            public Vector2 Velocity;
            public float Age;
            public float Life;
            public float Size0;
            public float Size1;
            public float Aspect;
            public float Rotation;
            public float Spin;
            public float Gravity;
            public float Drag;
            public float Flip;
            public float Sway;
            public float FadeIn;
            public Color Color0;
            public Color Color1;
        }

        private struct Pulse
        {
            public RectTransform Cell;
            public float Age;
        }

        private sealed class Orb
        {
            public SlotSymbol Symbol;
            public Vector2 Start;
            public Vector2 Position;
            public float Height;
            public float Size;
            public float Amount;
            public float Age;
            public bool Launched;
            public float FlightAge;
            public float Delay;
            public bool Burst;
            public RawImage Core;
            public RawImage Halo;
        }

        // 1本のラインを走らせるのに使う値。
        private struct Sweep
        {
            public SlotSymbol Symbol;
            public Rect[] Cells;
            public float Height;
            public float Amount;
            public float Size;
            public int Power;
        }

        private void Awake()
        {
            _layer = (RectTransform)transform;
            if (additiveShader != null)
            {
                _additive = new Material(additiveShader) { name = "Reel Sweep Additive" };
            }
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
                cabinet.LineSwept += OnLineSwept;
            }
        }

        private void OnDisable()
        {
            if (cabinet != null)
            {
                cabinet.LineSwept -= OnLineSwept;
            }

            ResetPulses();
            StopShake();
        }

        private void OnLineSwept(SlotLineHit hit, int index)
        {
            var total = cabinet.Hits != null ? cabinet.Hits.Count : index;
            Play(hit.Symbol, hit.Row, cabinet.SpinBet, index, total, cabinet.ReelLineSeconds);
        }

        /// <summary>
        /// row 段（上段 -1・中段 0・下段 1）のラインに symbol の演出を seconds 秒で走らせる（撮影・確認用にも公開）。
        /// power は賭け枚数（1〜3）、index はこの回の何本目か、total はこの回の本数（最後の1本で玉をモニターへ飛ばす）。
        /// </summary>
        public void Play(SlotSymbol symbol, int row, int power, int index, int total, float seconds)
        {
            PlayCount++;
            LastSymbol = symbol;
            LastRow = row;
            LastPower = power;
            var bet = Mathf.Clamp(power, SlotMachine.MinBet, SlotMachine.MaxBet) - 1;
            var sweep = new Sweep
            {
                Symbol = symbol,
                Cells = new Rect[SlotMachine.ReelCount],
                Amount = Pick(amountByBet, bet, 1f) * (1f + multiLineStep * Mathf.Max(0, index - 1)),
                Size = Pick(sizeByBet, bet, 1f),
                Power = bet + 1,
            };
            var cells = new RectTransform[SlotMachine.ReelCount];
            for (var i = 0; i < cells.Length; i++)
            {
                cells[i] = cabinet.ReelCell(i, row);
                sweep.Cells[i] = LocalRect(cells[i]);
                sweep.Height = Mathf.Max(sweep.Height, sweep.Cells[i].height);
            }

            if (index >= total)
            {
                // 二重・三重は倍率を見せる間だけ玉の飛び立ちを遅らせる（spec 018 FR-006）。
                _nextLaunchDelay = cabinet != null ? cabinet.MultiHitPause(total) : 0f;
            }

            _ = Run(sweep, cells, Mathf.Max(0.05f, seconds), index >= total);
        }

        private async Awaitable Run(Sweep sweep, RectTransform[] cells, float seconds, bool last)
        {
            _sweeping++;
            var token = destroyCancellationToken;
            var band = TakeBand(sweep);
            try
            {
                var left = sweep.Cells[0].xMin;
                var right = sweep.Cells[sweep.Cells.Length - 1].xMax;
                var passed = 0;
                var headCarry = 0f;
                var cellCarry = 0f;
                var travel = seconds * travelShare;
                for (var t = 0f; t < travel; t += Time.deltaTime)
                {
                    var s = Mathf.Clamp01(t / travel);
                    s = s * s * (3f - 2f * s) * 0.3f + s * 0.7f; // はじめと終わりを少しためる。
                    var headX = Mathf.Lerp(left, right, s);
                    while (passed < cells.Length && headX >= sweep.Cells[passed].center.x)
                    {
                        PassCell(sweep, cells[passed], sweep.Cells[passed]);
                        passed++;
                    }

                    UpdateBand(band, sweep, left, headX, 1f);
                    var dt = Time.deltaTime;
                    headCarry += headRate * sweep.Amount * dt;
                    for (; headCarry >= 1f; headCarry -= 1f)
                    {
                        EmitHead(sweep, headX, CellAt(sweep.Cells, headX));
                    }

                    cellCarry += cellRate * sweep.Amount * dt * passed;
                    for (; cellCarry >= 1f; cellCarry -= 1f)
                    {
                        EmitCell(sweep, sweep.Cells[UnityEngine.Random.Range(0, passed)]);
                    }

                    await Awaitable.NextFrameAsync(token);
                }

                for (; passed < cells.Length; passed++)
                {
                    PassCell(sweep, cells[passed], sweep.Cells[passed]);
                }

                Finale(sweep);
                AddOrb(sweep, new Vector2(right, sweep.Cells[sweep.Cells.Length - 1].center.y));
                if (last)
                {
                    _launchDelay = _nextLaunchDelay;
                    if (_launchDelay <= 0f)
                    {
                        LaunchOrbs();
                    }
                }

                // 帯を消す。
                for (var t = 0f; t < 0.25f; t += Time.deltaTime)
                {
                    UpdateBand(band, sweep, left, right, 1f - t / 0.25f);
                    await Awaitable.NextFrameAsync(token);
                }
            }
            catch (OperationCanceledException)
            {
                // シーンを離れた: 層ごと消えるので片付けない。
                return;
            }
            finally
            {
                _sweeping--;
            }

            if (band != null)
            {
                Destroy(band.gameObject);
            }
        }

        private void Update()
        {
            var dt = Time.deltaTime;
            StepParticles(dt);
            StepPulses(dt);
            StepOrbs(dt);
            StepShake(dt);
            StepDim(dt);
        }

        // ---- 出目の色 ----

        private static Color MainColor(SlotSymbol symbol)
        {
            switch (symbol)
            {
                case SlotSymbol.Red7: return new Color(1f, 0.35f, 0.08f);
                case SlotSymbol.White7: return new Color(0.8f, 0.95f, 1f);
                case SlotSymbol.Blue7: return new Color(0.25f, 0.5f, 1f);
                case SlotSymbol.Green7: return new Color(0.35f, 1f, 0.45f);
                case SlotSymbol.Yellow7: return new Color(0.75f, 0.35f, 1f);
                case SlotSymbol.Bar: return new Color(0.7f, 0.88f, 1f);
                default: return new Color(1f, 0.78f, 0.2f);
            }
        }

        private static Color Clear(Color color) => new Color(color.r, color.g, color.b, 0f);

        // ---- 先頭 ----

        private void EmitHead(Sweep w, float x, Rect cell)
        {
            var h = w.Height;
            var k = w.Size;
            var center = new Vector2(x, cell.center.y);
            var main = MainColor(w.Symbol);
            // どの出目も先頭は強く光る。
            if (Chance(0.25f))
            {
                Spawn(circleTexture, center, Vector2.zero, 0.12f, h * 1.3f * k, h * 1.6f * k,
                    new Color(Mathf.Lerp(main.r, 1f, 0.5f), Mathf.Lerp(main.g, 1f, 0.5f), Mathf.Lerp(main.b, 1f, 0.5f), 0.8f), Clear(main));
            }

            switch (w.Symbol)
            {
                case SlotSymbol.Red7:
                    // 火の玉が転がっていく: 渦を巻く炎の芯と、後ろへ流れる炎。
                    Spawn(fireTexture, center + Rnd(h * 0.1f), Vector2.zero, 0.18f, h * 1.1f * k, h * 0.7f * k,
                        new Color(1f, 0.85f, 0.4f, 1f), new Color(1f, 0.25f, 0f, 0f), spin: Jitter(400f), rotation: Random360());
                    Spawn(flameTexture, center + Rnd(h * 0.2f), new Vector2(-h * Rng(0.5f, 1.5f), h * Rng(1.5f, 3f)),
                        Rng(0.35f, 0.55f), h * 0.8f * k, h * 0.2f * k, new Color(1f, 0.8f, 0.3f, 1f), new Color(1f, 0.1f, 0f, 0f),
                        aspect: 0.7f, drag: 1.2f);
                    break;
                case SlotSymbol.White7:
                    // 冷気の先端から氷の破片が飛ぶ。
                    var dir = UnityEngine.Random.insideUnitCircle.normalized;
                    Spawn(starTexture, center + dir * h * 0.2f, dir * h * Rng(2f, 4f), Rng(0.25f, 0.4f), h * 0.45f * k, h * 0.1f * k,
                        new Color(0.9f, 1f, 1f, 1f), new Color(0.3f, 0.7f, 1f, 0f), aspect: 0.3f, align: true, drag: 3f);
                    if (Chance(0.4f))
                    {
                        Spawn(smokeTexture, center + Rnd(h * 0.3f), new Vector2(h * Rng(0.2f, 0.6f), Jitter(h * 0.2f)), Rng(0.6f, 0.9f),
                            h * 0.6f * k, h * 1.2f * k, new Color(0.8f, 0.95f, 1f, 0.5f), new Color(0.6f, 0.85f, 1f, 0f),
                            spin: Jitter(30f), fadeIn: 0.2f, additive: false);
                    }

                    break;
                case SlotSymbol.Green7:
                    // 光の芽が足元から伸びる。
                    Spawn(circleTexture, new Vector2(x + Jitter(h * 0.25f), cell.yMin), new Vector2(0f, h * Rng(2f, 3.5f)),
                        Rng(0.35f, 0.6f), h * 0.3f * k, h * 0.08f * k, new Color(0.85f, 1f, 0.55f, 1f), new Color(0.3f, 1f, 0.4f, 0f),
                        aspect: 0.4f, align: true, sway: h * 0.2f);
                    break;
                case SlotSymbol.Yellow7:
                    // 毒の泡がぶくぶく湧く（不透明の泡と、紫に光る芯）。
                    Spawn(circleTexture, new Vector2(x + Jitter(h * 0.3f), cell.yMin + h * Rng(0f, 0.4f)),
                        new Vector2(Jitter(h * 0.2f), h * Rng(0.6f, 1.4f)), Rng(0.35f, 0.6f), h * 0.08f * k, h * Rng(0.25f, 0.4f) * k,
                        new Color(0.8f, 1f, 0.15f, 0.95f), new Color(0.55f, 0.85f, 0.1f, 0f), sway: h * 0.1f, additive: false);
                    if (Chance(0.35f))
                    {
                        Spawn(circleTexture, center + Rnd(h * 0.2f), Vector2.zero, 0.25f, h * 0.9f * k, h * 1.3f * k,
                            new Color(0.7f, 0.2f, 1f, 0.6f), new Color(0.5f, 0.1f, 0.8f, 0f));
                    }

                    break;
                case SlotSymbol.Blue7:
                    // spec 024: 青い疾風の筋が横に吹き抜ける（バーより細く長く速い）。
                    Spawn(sparkTexture, new Vector2(x - h * Rng(0.2f, 1f), cell.center.y + Jitter(h * 0.6f)),
                        new Vector2(h * Rng(9f, 14f), Jitter(h * 0.6f)), Rng(0.12f, 0.2f), h * 1.2f * k, h * 0.6f * k,
                        new Color(0.75f, 0.95f, 1f, 1f), new Color(0.15f, 0.45f, 1f, 0f), aspect: 7f, align: true);
                    break;
                case SlotSymbol.Bar:
                    // 闘気の衝撃が横に走る（集中線）。
                    Spawn(sparkTexture, new Vector2(x - h * Rng(0f, 0.6f), cell.center.y + Jitter(h * 0.5f)),
                        new Vector2(h * Rng(5f, 9f), 0f), Rng(0.15f, 0.25f), h * 0.9f * k, h * 0.5f * k,
                        new Color(1f, 1f, 1f, 1f), new Color(0.5f, 0.8f, 1f, 0f), aspect: 4f, align: true);
                    break;
                case SlotSymbol.Coin:
                    // 金貨がはじけ飛ぶ。
                    if (Chance(0.6f))
                    {
                        Spawn(coinTexture, center + Rnd(h * 0.2f), new Vector2(Jitter(h * 1.5f), h * Rng(2.5f, 4f)),
                            Rng(0.7f, 1f), h * 0.35f * k, h * 0.3f * k, Color.white, new Color(1f, 0.95f, 0.7f, 0f),
                            gravity: -h * 8f, flip: Rng(10f, 18f), additive: false);
                    }

                    Spawn(sparkleTexture, center + Rnd(h * 0.4f), Rnd(h * 0.5f), Rng(0.3f, 0.5f), h * 0.1f * k, h * 0.45f * k,
                        new Color(1f, 0.95f, 0.6f, 1f), new Color(1f, 0.7f, 0.1f, 0f), spin: Jitter(200f));
                    break;
            }
        }

        // ---- 通ったマスが出し続ける粒（出目ごとのはっきりした動き） ----

        private void EmitCell(Sweep w, Rect cell)
        {
            var h = w.Height;
            var k = w.Size;
            switch (w.Symbol)
            {
                case SlotSymbol.Red7:
                    // マスが燃え続ける: 背の高い炎・火の粉・黒い煙。
                    Spawn(flameTexture, new Vector2(cell.center.x + Jitter(h * 0.35f), cell.yMin + h * Rng(0f, 0.25f)),
                        new Vector2(Jitter(h * 0.3f), h * Rng(2.2f, 3.5f)), Rng(0.4f, 0.65f), h * 0.85f * k, h * 0.25f * k,
                        new Color(1f, 0.85f, 0.35f, 1f), new Color(1f, 0.1f, 0f, 0f), aspect: 0.65f, drag: 1.2f, spin: Jitter(40f));
                    if (Chance(0.35f))
                    {
                        Spawn(sparkTexture, new Vector2(cell.center.x + Jitter(h * 0.4f), cell.center.y), new Vector2(Jitter(h), h * Rng(2f, 4f)),
                            Rng(0.6f, 1f), h * 0.18f * k, h * 0.05f * k, new Color(1f, 0.85f, 0.4f, 1f), new Color(1f, 0.3f, 0f, 0f),
                            sway: h * 0.3f);
                    }

                    if (Chance(0.12f))
                    {
                        Spawn(smokeTexture, new Vector2(cell.center.x, cell.yMax), new Vector2(Jitter(h * 0.2f), h * Rng(1f, 1.6f)),
                            Rng(0.8f, 1.2f), h * 0.5f * k, h * 1.3f * k, new Color(0.15f, 0.1f, 0.08f, 0.5f), new Color(0.1f, 0.08f, 0.06f, 0f),
                            spin: Jitter(40f), fadeIn: 0.2f, additive: false);
                    }

                    break;
                case SlotSymbol.White7:
                    // マスが凍る: 冷たい光が張りつき、雪がちらつく。
                    if (Chance(0.4f))
                    {
                        Spawn(circleTexture, cell.center, Vector2.zero, 0.25f, h * 1.1f * k, h * 1.2f * k,
                            new Color(0.7f, 0.92f, 1f, 0.35f), new Color(0.5f, 0.8f, 1f, 0f));
                    }

                    Spawn(twinkleTexture, new Vector2(cell.center.x + Jitter(h * 0.5f), cell.yMax + h * 0.2f),
                        new Vector2(Jitter(h * 0.2f), -h * Rng(0.4f, 0.9f)), Rng(0.8f, 1.2f), h * 0.18f * k, h * 0.1f * k,
                        new Color(1f, 1f, 1f, 1f), new Color(0.6f, 0.85f, 1f, 0f), spin: Jitter(120f), sway: h * 0.25f);
                    break;
                case SlotSymbol.Green7:
                    // 光の柱が立ち、粒が螺旋に昇る。
                    if (Chance(0.3f))
                    {
                        Spawn(circleTexture, new Vector2(cell.center.x, cell.center.y + h * 0.6f), Vector2.zero, 0.25f,
                            h * 2.6f * k, h * 2.8f * k, new Color(0.5f, 1f, 0.55f, 0.45f), new Color(0.3f, 1f, 0.4f, 0f), aspect: 0.25f);
                    }

                    Spawn(circleTexture, new Vector2(cell.center.x + Jitter(h * 0.35f), cell.yMin), new Vector2(0f, h * Rng(1.5f, 2.5f)),
                        Rng(0.6f, 0.9f), h * 0.16f * k, h * 0.05f * k, new Color(0.9f, 1f, 0.6f, 1f), new Color(0.3f, 1f, 0.4f, 0f),
                        sway: h * 0.35f);
                    break;
                case SlotSymbol.Yellow7:
                    // 毒の沼: 泡がふくらんで弾け、紫の霧が這い、しずくが垂れる。
                    Spawn(circleTexture, new Vector2(cell.center.x + Jitter(h * 0.4f), cell.yMin + h * Rng(0f, 0.5f)),
                        new Vector2(0f, h * Rng(0.2f, 0.6f)), Rng(0.4f, 0.6f), h * 0.05f * k, h * Rng(0.25f, 0.45f) * k,
                        new Color(0.75f, 1f, 0.2f, 0.9f), new Color(0.6f, 0.9f, 0.1f, 0f), additive: false);
                    if (Chance(0.25f))
                    {
                        Spawn(smokeTexture, new Vector2(cell.center.x + Jitter(h * 0.3f), cell.yMin + h * 0.2f),
                            new Vector2(Jitter(h * 0.4f), h * Rng(0.1f, 0.4f)), Rng(0.8f, 1.2f), h * 0.6f * k, h * 1.3f * k,
                            new Color(0.45f, 0.1f, 0.55f, 0.55f), new Color(0.3f, 0.05f, 0.4f, 0f), spin: Jitter(30f), fadeIn: 0.2f, additive: false);
                    }

                    if (Chance(0.2f))
                    {
                        Spawn(circleTexture, new Vector2(cell.center.x + Jitter(h * 0.4f), cell.yMin), new Vector2(0f, -h * 0.5f),
                            Rng(0.5f, 0.8f), h * 0.1f * k, h * 0.08f * k, new Color(0.8f, 1f, 0.2f, 1f), new Color(0.5f, 0.8f, 0.1f, 0f),
                            gravity: -h * 4f, aspect: 0.7f, align: true, additive: false);
                    }

                    break;
                case SlotSymbol.Blue7:
                    // spec 024: 風が渦を巻いて斜めに昇る。
                    {
                        var side = Chance(0.5f) ? 1f : -1f;
                        Spawn(sparkTexture, new Vector2(cell.center.x - side * h * 0.4f, cell.yMin + h * Rng(0f, 0.5f)),
                            new Vector2(side * h * Rng(2.5f, 4f), h * Rng(2f, 3.5f)), Rng(0.2f, 0.32f), h * 0.9f * k, h * 0.4f * k,
                            new Color(0.8f, 0.97f, 1f, 0.95f), new Color(0.2f, 0.5f, 1f, 0f), aspect: 5f, align: true, drag: 1f);
                    }

                    break;
                case SlotSymbol.Bar:
                    // 白い闘気が燃え上がり、稲妻のような火花が散る。
                    Spawn(flameTexture, new Vector2(cell.center.x + Jitter(h * 0.4f), cell.yMin), new Vector2(0f, h * Rng(3f, 4.5f)),
                        Rng(0.25f, 0.4f), h * 0.7f * k, h * 1f * k, new Color(0.9f, 0.97f, 1f, 0.85f), new Color(0.3f, 0.6f, 1f, 0f),
                        aspect: 0.45f, drag: 1.5f);
                    if (Chance(0.35f))
                    {
                        var dir = UnityEngine.Random.insideUnitCircle.normalized;
                        Spawn(sparkTexture, cell.center + dir * h * 0.3f, dir * h * Rng(3f, 6f), Rng(0.1f, 0.2f), h * 0.5f * k, h * 0.2f * k,
                            new Color(1f, 1f, 1f, 1f), new Color(0.5f, 0.8f, 1f, 0f), aspect: 3f, align: true);
                    }

                    break;
                case SlotSymbol.Coin:
                    // 金貨が噴き上がり続け、光の筋が回る。
                    Spawn(coinTexture, new Vector2(cell.center.x + Jitter(h * 0.2f), cell.center.y),
                        new Vector2(Jitter(h * 1.2f), h * Rng(3f, 4.5f)), Rng(0.8f, 1.1f), h * 0.32f * k, h * 0.28f * k,
                        Color.white, new Color(1f, 0.95f, 0.7f, 0f), gravity: -h * 8f, flip: Rng(10f, 18f), additive: false);
                    if (Chance(0.3f))
                    {
                        Spawn(sparkTexture, cell.center, Vector2.zero, 0.3f, h * 2f * k, h * 2.2f * k,
                            new Color(1f, 0.85f, 0.35f, 0.6f), new Color(1f, 0.7f, 0.1f, 0f), aspect: 0.12f, rotation: Random360(), spin: Jitter(120f));
                    }

                    break;
            }
        }

        // ---- 先頭がマスの中心を通った瞬間 ----

        private void PassCell(Sweep w, RectTransform cellTransform, Rect cell)
        {
            StartPulse(cellTransform);
            Shake(w.Symbol == SlotSymbol.Red7 || w.Symbol == SlotSymbol.Bar ? 1.4f : 1f, w.Power);
            var h = w.Height;
            var k = w.Size;
            var c = cell.center;
            var main = MainColor(w.Symbol);
            var count = Mathf.RoundToInt(14 * w.Amount);
            // どの出目も閃光と輪。
            Spawn(circleTexture, c, Vector2.zero, 0.25f, h * 0.8f * k, h * 2.2f * k, new Color(1f, 1f, 1f, 0.9f), Clear(main));
            switch (w.Symbol)
            {
                case SlotSymbol.Red7:
                    Spawn(fireTexture, c, Vector2.zero, 0.4f, h * 1.2f * k, h * 2.4f * k,
                        new Color(1f, 0.8f, 0.3f, 1f), new Color(1f, 0.15f, 0f, 0f), rotation: Random360(), spin: Jitter(90f));
                    Spawn(scorchTexture, c, Vector2.zero, 1.2f, h * 1.1f * k, h * 1.2f * k,
                        new Color(0.3f, 0.05f, 0f, 0.7f), new Color(0.15f, 0.02f, 0f, 0f), rotation: Random360(), fadeIn: 0.05f, additive: false);
                    for (var i = 0; i < count; i++)
                    {
                        var v = UnityEngine.Random.insideUnitCircle.normalized * h * Rng(2.5f, 5f);
                        Spawn(sparkTexture, c, v, Rng(0.3f, 0.6f), h * 0.3f * k, h * 0.1f * k,
                            new Color(1f, 0.85f, 0.35f, 1f), new Color(1f, 0.2f, 0f, 0f), gravity: -h * 4f, drag: 1.5f, aspect: 2f, align: true);
                    }

                    break;
                case SlotSymbol.White7:
                    // 氷の結晶が一気に生える。
                    for (var i = 0; i < 7; i++)
                    {
                        var angle = i * Mathf.PI * 2f / 7f + Jitter(0.3f);
                        var dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                        Spawn(starTexture, c + dir * h * 0.35f * k, dir * h * 0.3f, Rng(0.7f, 0.9f), h * 0.2f * k, h * 0.85f * k,
                            new Color(0.95f, 1f, 1f, 1f), new Color(0.4f, 0.75f, 1f, 0f), aspect: 0.28f, align: true, fadeIn: 0.05f);
                    }

                    for (var i = 0; i < count / 2; i++)
                    {
                        Spawn(twinkleTexture, c + Rnd(h * 0.5f), Rnd(h), Rng(0.4f, 0.7f), h * 0.25f * k, 0f,
                            new Color(1f, 1f, 1f, 1f), new Color(0.6f, 0.85f, 1f, 0f), spin: Jitter(300f));
                    }

                    break;
                case SlotSymbol.Green7:
                    Spawn(greenCircleTexture, c, Vector2.zero, 0.9f, h * 0.6f * k, h * 1.8f * k,
                        new Color(0.6f, 1f, 0.6f, 1f), new Color(0.3f, 1f, 0.5f, 0f), spin: 150f, fadeIn: 0.1f);
                    for (var i = 0; i < count; i++)
                    {
                        var angle = i * Mathf.PI * 2f / count;
                        var dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                        Spawn(twinkleTexture, c + dir * h * 0.3f, dir * h * 1.5f + Vector2.up * h, Rng(0.5f, 0.8f), h * 0.25f * k, h * 0.05f * k,
                            new Color(1f, 1f, 0.8f, 1f), new Color(0.4f, 1f, 0.5f, 0f), spin: Jitter(200f), drag: 1f);
                    }

                    break;
                case SlotSymbol.Yellow7:
                    // 毒がはじける: 紫の光と、緑のしずくが飛び散って落ちる。
                    Spawn(circleTexture, c, Vector2.zero, 0.35f, h * 1f * k, h * 2f * k, new Color(0.7f, 0.2f, 1f, 0.8f), new Color(0.4f, 0.05f, 0.7f, 0f));
                    for (var i = 0; i < count; i++)
                    {
                        var v = UnityEngine.Random.insideUnitCircle.normalized * h * Rng(1.5f, 3.5f) + Vector2.up * h;
                        Spawn(circleTexture, c, v, Rng(0.5f, 0.8f), h * Rng(0.12f, 0.22f) * k, h * 0.06f * k,
                            new Color(0.8f, 1f, 0.2f, 1f), new Color(0.55f, 0.8f, 0.1f, 0f), gravity: -h * 7f, aspect: 0.75f, align: true, additive: false);
                    }

                    break;
                case SlotSymbol.Blue7:
                    // spec 024: 横に広がる風の輪と、渦を巻いて飛ぶ筋。
                    Spawn(circleTexture, c, Vector2.zero, 0.25f, h * 1.5f * k, h * 4f * k, new Color(0.6f, 0.9f, 1f, 0.6f), new Color(0.2f, 0.5f, 1f, 0f), aspect: 0.12f);
                    for (var i = 0; i < count; i++)
                    {
                        var dir = UnityEngine.Random.insideUnitCircle.normalized;
                        var curl = new Vector2(-dir.y, dir.x);
                        Spawn(sparkTexture, c + dir * h * 0.25f, (dir + curl * 0.8f) * h * Rng(5f, 9f), Rng(0.15f, 0.25f), h * 0.8f * k, h * 0.25f * k,
                            new Color(0.8f, 0.97f, 1f, 1f), new Color(0.2f, 0.5f, 1f, 0f), aspect: 5f, align: true);
                    }

                    break;
                case SlotSymbol.Bar:
                    // 衝撃波の輪と魔法陣。
                    Spawn(barCircleTexture, c, Vector2.zero, 0.5f, h * 0.6f * k, h * 2.2f * k,
                        new Color(1f, 1f, 1f, 1f), new Color(0.5f, 0.8f, 1f, 0f), spin: -300f);
                    Spawn(circleTexture, c, Vector2.zero, 0.2f, h * 2.5f * k, h * 3.5f * k, new Color(0.8f, 0.9f, 1f, 0.5f), new Color(0.5f, 0.8f, 1f, 0f), aspect: 0.15f);
                    for (var i = 0; i < count; i++)
                    {
                        var dir = UnityEngine.Random.insideUnitCircle.normalized;
                        Spawn(sparkTexture, c + dir * h * 0.2f, dir * h * Rng(5f, 9f), Rng(0.12f, 0.22f), h * 0.6f * k, h * 0.2f * k,
                            new Color(1f, 1f, 1f, 1f), new Color(0.5f, 0.8f, 1f, 0f), aspect: 4f, align: true);
                    }

                    break;
                case SlotSymbol.Coin:
                    Spawn(coinGlowTexture, c, Vector2.zero, 0.45f, h * 1f * k, h * 2.2f * k, new Color(1f, 0.9f, 0.5f, 1f), new Color(1f, 0.7f, 0.2f, 0f));
                    for (var i = 0; i < 8; i++)
                    {
                        Spawn(sparkTexture, c, Vector2.zero, 0.35f, h * 1.2f * k, h * 2.6f * k, new Color(1f, 0.9f, 0.4f, 0.9f),
                            new Color(1f, 0.7f, 0.1f, 0f), aspect: 0.1f, rotation: i * 22.5f, spin: 60f);
                    }

                    for (var i = 0; i < count / 2; i++)
                    {
                        Spawn(coinTexture, c, new Vector2(Jitter(h * 2f), h * Rng(3f, 5f)), Rng(0.8f, 1.1f), h * 0.35f * k, h * 0.3f * k,
                            Color.white, new Color(1f, 0.95f, 0.7f, 0f), gravity: -h * 8f, flip: Rng(10f, 18f), additive: false);
                    }

                    break;
            }
        }

        // ---- 走り終えたとき（粒は上へ向かわせ、視線を上へ） ----

        private void Finale(Sweep w)
        {
            var h = w.Height;
            var k = w.Size;
            var line = Rect.MinMaxRect(w.Cells[0].xMin, w.Cells[0].yMin, w.Cells[w.Cells.Length - 1].xMax, w.Cells[0].yMax);
            var main = MainColor(w.Symbol);
            var count = Mathf.RoundToInt(18 * w.Amount);
            // 右へ行くほど上へ強く吹き上がる。
            for (var i = 0; i < count; i++)
            {
                var u = UnityEngine.Random.value;
                var p = new Vector2(Mathf.Lerp(line.xMin, line.xMax, u), Rng(line.yMin, line.yMax));
                var up = new Vector2(h * u * 1.5f, h * Rng(2f, 4f) * (0.6f + u));
                switch (w.Symbol)
                {
                    case SlotSymbol.Red7:
                        Spawn(flameTexture, p, up, Rng(0.4f, 0.6f), h * 0.8f * k, h * 0.2f * k, new Color(1f, 0.8f, 0.3f, 1f), new Color(1f, 0.1f, 0f, 0f), aspect: 0.6f, align: true, drag: 1f);
                        break;
                    case SlotSymbol.White7:
                        Spawn(starTexture, p, up + Rnd(h * 2f), Rng(0.4f, 0.7f), h * 0.4f * k, h * 0.1f * k, new Color(0.95f, 1f, 1f, 1f), new Color(0.4f, 0.75f, 1f, 0f), aspect: 0.35f, align: true, gravity: -h * 3f);
                        break;
                    case SlotSymbol.Green7:
                        Spawn(circleTexture, p, up, Rng(0.5f, 0.8f), h * 0.2f * k, h * 0.04f * k, new Color(0.9f, 1f, 0.6f, 1f), new Color(0.3f, 1f, 0.4f, 0f), sway: h * 0.3f);
                        break;
                    case SlotSymbol.Yellow7:
                        Spawn(circleTexture, p, up * 0.6f, Rng(0.4f, 0.6f), h * 0.1f * k, h * 0.35f * k, new Color(0.8f, 1f, 0.2f, 0.9f), new Color(0.6f, 0.2f, 0.9f, 0f), additive: false);
                        break;
                    case SlotSymbol.Blue7: // spec 024: 青い風の筋が右上へ吹き抜ける。
                        Spawn(sparkTexture, p, new Vector2(up.x * 2f + h * 2f, up.y), Rng(0.15f, 0.25f), h * 1f * k, h * 0.3f * k, new Color(0.8f, 0.97f, 1f, 1f), new Color(0.2f, 0.5f, 1f, 0f), aspect: 6f, align: true);
                        break;
                    case SlotSymbol.Bar:
                        Spawn(sparkTexture, p, up * 1.5f, Rng(0.15f, 0.25f), h * 0.8f * k, h * 0.3f * k, new Color(1f, 1f, 1f, 1f), new Color(0.5f, 0.8f, 1f, 0f), aspect: 4f, align: true);
                        break;
                    default:
                        Spawn(sparkleTexture, p, up * 0.5f, Rng(0.4f, 0.7f), h * 0.1f * k, h * 0.4f * k, new Color(1f, 1f, 0.7f, 1f), new Color(1f, 0.75f, 0.2f, 0f), spin: Jitter(200f));
                        break;
                }
            }

            // ライン全体が出目の色で一度光る。
            foreach (var cell in w.Cells)
            {
                Spawn(circleTexture, cell.center, Vector2.zero, 0.3f, h * 1.2f * k, h * 1.8f * k,
                    new Color(Mathf.Lerp(main.r, 1f, 0.3f), Mathf.Lerp(main.g, 1f, 0.3f), Mathf.Lerp(main.b, 1f, 0.3f), 0.8f), Clear(main));
            }
        }

        // ---- 戦闘モニターへ飛ぶ玉 ----

        private void AddOrb(Sweep w, Vector2 position)
        {
            var main = MainColor(w.Symbol);
            var orb = new Orb
            {
                Symbol = w.Symbol,
                Start = position,
                Position = position,
                Height = w.Height,
                Size = w.Height * orbSize * w.Size,
                Amount = w.Amount,
                Halo = CreateLoose(circleTexture, true),
                Core = CreateLoose(w.Symbol == SlotSymbol.Coin ? coinGlowTexture : w.Symbol == SlotSymbol.Red7 ? fireTexture : circleTexture, true),
            };
            orb.Halo.color = new Color(main.r, main.g, main.b, 0.7f);
            orb.Core.color = new Color(Mathf.Lerp(main.r, 1f, 0.6f), Mathf.Lerp(main.g, 1f, 0.6f), Mathf.Lerp(main.b, 1f, 0.6f), 1f);
            _orbs.Add(orb);
            PlaceOrb(orb, 0f);
        }

        // 待っている玉をすべて飛ばす（溜まった順に少しずつずらす）。
        private void LaunchOrbs()
        {
            var order = 0;
            foreach (var orb in _orbs)
            {
                if (!orb.Launched)
                {
                    orb.Launched = true;
                    orb.Delay = 0.07f * order++;
                    orb.FlightAge = 0f;
                    orb.Start = orb.Position;
                }
            }
        }

        private void StepOrbs(float dt)
        {
            if (_orbs.Count == 0)
            {
                return;
            }

            if (_launchDelay > 0f)
            {
                _launchDelay -= dt;
                if (_launchDelay <= 0f)
                {
                    LaunchOrbs();
                }
            }

            var target = MonitorTarget();
            for (var i = _orbs.Count - 1; i >= 0; i--)
            {
                var orb = _orbs[i];
                orb.Age += dt;
                if (!orb.Launched && _launchDelay <= 0f && orb.Age > orbMaxWait)
                {
                    LaunchOrbs();
                }

                if (!orb.Launched)
                {
                    // 右端で脈打ちながら待つ。
                    PlaceOrb(orb, 0f);
                    if (Chance(dt * 30f))
                    {
                        Trail(orb, Vector2.zero);
                    }

                    continue;
                }

                orb.FlightAge += dt;
                // 盤面の右上の上空（ここで溜める）。
                var apex = new Vector2(Mathf.Lerp(target.x, orb.Start.x, 0.85f), target.y + _layer.rect.height * orbApexHeight);
                var previous = orb.Position;
                float s;
                if (orb.FlightAge < orbRiseSeconds)
                {
                    // 上昇: 右側をまっすぐ昇り、上空で勢いが止まる。
                    var r = orb.FlightAge / orbRiseSeconds;
                    var rise = 1f - (1f - r) * (1f - r);
                    var riseControl = new Vector2(orb.Start.x + orb.Height * 1.2f, Mathf.Lerp(orb.Start.y, apex.y, 0.75f));
                    orb.Position = Bezier(orb.Start, riseControl, apex, rise);
                    s = 0f;
                }
                else if (orb.FlightAge < orbRiseSeconds + orbChargeSeconds + orb.Delay)
                {
                    // 溜め: 縮みながら震え、周りの粒を吸い込む（うぅーん）。
                    var c = orbChargeSeconds > 0f ? Mathf.Clamp01((orb.FlightAge - orbRiseSeconds) / orbChargeSeconds) : 1f;
                    ChargeOrb(orb, apex, c, dt);
                    continue;
                }
                else
                {
                    if (!orb.Burst)
                    {
                        orb.Burst = true;
                        LaunchBurst(orb, apex, target);
                    }

                    // 急降下: 加速しながら盤面の中央へ叩き込む（どかん）。
                    s = Mathf.Clamp01((orb.FlightAge - orbRiseSeconds - orbChargeSeconds - orb.Delay) / orbLaunchSeconds);
                    orb.Position = Vector2.Lerp(apex, target, s * s);
                }

                var velocity = dt > 0f ? (orb.Position - previous) / dt : Vector2.zero;
                PlaceOrb(orb, s);
                var trails = Mathf.RoundToInt(3 * orb.Amount);
                for (var n = 0; n < trails; n++)
                {
                    Trail(orb, -velocity * 0.05f);
                }

                if (s >= 1f)
                {
                    Arrive(orb);
                    Destroy(orb.Core.gameObject);
                    Destroy(orb.Halo.gameObject);
                    _orbs.RemoveAt(i);
                    OrbArrivedCount++;
                }
            }
        }

        private void PlaceOrb(Orb orb, float flight)
        {
            var pulse = 1f + 0.15f * Mathf.Sin(orb.Age * 25f);
            var size = orb.Size * pulse * Mathf.Lerp(1f, 0.7f, flight);
            orb.Core.rectTransform.anchoredPosition = orb.Position;
            orb.Core.rectTransform.sizeDelta = new Vector2(size, size);
            orb.Core.rectTransform.localRotation = Quaternion.Euler(0f, 0f, orb.Age * 360f);
            orb.Halo.rectTransform.anchoredPosition = orb.Position;
            orb.Halo.rectTransform.sizeDelta = new Vector2(size * 2f, size * 2f);
        }

        // 溜め中の見た目: c は 0→1。終盤ほど小さく速く震え、粒を中心へ集める。
        private void ChargeOrb(Orb orb, Vector2 anchor, float c, float dt)
        {
            var shake = orb.Height * 0.12f * c * c;
            orb.Position = anchor + Rnd(shake);
            var size = orb.Size * Mathf.Lerp(1f, 0.55f, c * c) * (1f + 0.1f * Mathf.Sin(orb.Age * Mathf.Lerp(25f, 70f, c)));
            var halo = size * Mathf.Lerp(2f, 3f, c);
            orb.Core.rectTransform.anchoredPosition = orb.Position;
            orb.Core.rectTransform.sizeDelta = new Vector2(size, size);
            orb.Core.rectTransform.localRotation = Quaternion.Euler(0f, 0f, orb.Age * Mathf.Lerp(360f, 1440f, c));
            orb.Halo.rectTransform.anchoredPosition = orb.Position;
            orb.Halo.rectTransform.sizeDelta = new Vector2(halo, halo);
            if (Chance(dt * Mathf.Lerp(30f, 90f, c) * orb.Amount))
            {
                var h = orb.Height;
                var dir = UnityEngine.Random.insideUnitCircle.normalized;
                var dist = h * Rng(1.5f, 2.5f);
                var life = Rng(0.15f, 0.25f);
                Spawn(sparkTexture, anchor + dir * dist, -dir * dist / life, life, h * 0.4f, h * 0.1f,
                    new Color(1f, 1f, 1f, 0.9f), Clear(MainColor(orb.Symbol)), aspect: 3f, align: true, fadeIn: 0.3f);
            }
        }

        // 溜めが弾けた瞬間: 衝撃波と後ろへ散る火花、リール窓を揺らす（どかん）。
        private void LaunchBurst(Orb orb, Vector2 from, Vector2 target)
        {
            var h = orb.Height;
            var main = MainColor(orb.Symbol);
            Spawn(circleTexture, from, Vector2.zero, 0.2f, h * 0.8f, h * 3.5f, new Color(1f, 1f, 1f, 1f), Clear(main));
            Spawn(circleTexture, from, Vector2.zero, 0.35f, h * 1.5f, h * 5f, new Color(main.r, main.g, main.b, 0.7f), Clear(main));
            var back = (from - target).normalized;
            var count = Mathf.RoundToInt(10 * orb.Amount);
            for (var i = 0; i < count; i++)
            {
                var dir = (back + UnityEngine.Random.insideUnitCircle * 0.9f).normalized;
                Spawn(sparkTexture, orb.Start, dir * h * Rng(5f, 10f), Rng(0.15f, 0.3f), h * 0.6f, h * 0.1f,
                    new Color(1f, 1f, 1f, 1f), Clear(main), aspect: 3f, align: true, drag: 3f);
            }

        }

        private void Trail(Orb orb, Vector2 velocity)
        {
            var h = orb.Height;
            var main = MainColor(orb.Symbol);
            var p = orb.Position + Rnd(orb.Size * 0.2f);
            switch (orb.Symbol)
            {
                case SlotSymbol.Red7:
                    Spawn(flameTexture, p, velocity + Rnd(h * 0.5f), Rng(0.2f, 0.35f), h * 0.7f, h * 0.15f, new Color(1f, 0.8f, 0.3f, 1f), new Color(1f, 0.1f, 0f, 0f), aspect: 0.7f);
                    break;
                case SlotSymbol.White7:
                    Spawn(twinkleTexture, p, velocity + Rnd(h * 0.5f), Rng(0.3f, 0.5f), h * 0.3f, 0f, new Color(1f, 1f, 1f, 1f), new Color(0.5f, 0.8f, 1f, 0f), spin: Jitter(300f));
                    break;
                case SlotSymbol.Coin:
                    Spawn(sparkleTexture, p, velocity + Rnd(h * 0.5f), Rng(0.3f, 0.5f), h * 0.35f, h * 0.05f, new Color(1f, 0.95f, 0.6f, 1f), new Color(1f, 0.7f, 0.1f, 0f), spin: Jitter(200f));
                    break;
                default:
                    Spawn(circleTexture, p, velocity + Rnd(h * 0.4f), Rng(0.2f, 0.35f), h * 0.5f, h * 0.05f, new Color(Mathf.Lerp(main.r, 1f, 0.4f), Mathf.Lerp(main.g, 1f, 0.4f), Mathf.Lerp(main.b, 1f, 0.4f), 0.9f), Clear(main));
                    break;
            }
        }

        // モニターに着いた: 出目の色の閃光と輪（ここから盤面の演出へ）。
        private void Arrive(Orb orb)
        {
            var h = orb.Height;
            var main = MainColor(orb.Symbol);
            Spawn(circleTexture, orb.Position, Vector2.zero, 0.3f, h * 1.5f, h * 6f, new Color(1f, 1f, 1f, 1f), Clear(main));
            Spawn(circleTexture, orb.Position, Vector2.zero, 0.5f, h * 2.5f, h * 9f, new Color(main.r, main.g, main.b, 0.7f), Clear(main), aspect: 2.5f);
            var count = Mathf.RoundToInt(20 * orb.Amount);
            for (var i = 0; i < count; i++)
            {
                var dir = UnityEngine.Random.insideUnitCircle.normalized;
                Spawn(sparkTexture, orb.Position, dir * h * Rng(6f, 12f), Rng(0.25f, 0.4f), h * 0.7f, h * 0.1f,
                    new Color(1f, 1f, 1f, 1f), Clear(main), aspect: 3f, align: true, drag: 2f);
            }

            Shake(1f, 1);
            OrbArrived?.Invoke(orb.Position);
        }

        // 戦闘モニターの中心（層のローカル座標）。カメラが無ければ層の上のほう。
        private Vector2 MonitorTarget()
        {
            if (battleCamera != null)
            {
                var rect = battleCamera.pixelRect;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(_layer, rect.center, null, out var local);
                var offset = _layer.rect.size * (_layer.pivot - new Vector2(0.5f, 0.5f));
                return local + offset;
            }

            return new Vector2(0f, _layer.rect.height * 0.25f);
        }

        private static Vector2 Bezier(Vector2 a, Vector2 b, Vector2 c, float t)
        {
            var u = 1f - t;
            return u * u * a + 2f * u * t * b + t * t * c;
        }

        // ---- 帯・暗転・揺れ ----

        private RawImage TakeBand(Sweep w)
        {
            if (circleTexture == null)
            {
                return null;
            }

            var band = CreateLoose(circleTexture, true);
            band.name = "Reel Sweep Band";
            band.rectTransform.SetSiblingIndex(_dim != null ? _dim.rectTransform.GetSiblingIndex() + 1 : 0);
            return band;
        }

        private void UpdateBand(RawImage band, Sweep w, float left, float right, float alpha)
        {
            if (band == null)
            {
                return;
            }

            var main = MainColor(w.Symbol);
            var h = w.Height;
            var width = Mathf.Max(h, right - left + h * 0.8f);
            band.rectTransform.anchoredPosition = new Vector2((left + right) * 0.5f, w.Cells[0].center.y);
            band.rectTransform.sizeDelta = new Vector2(width, h * 1.5f);
            band.color = new Color(main.r, main.g, main.b, bandAlpha * alpha * (0.85f + 0.15f * Mathf.Sin(Time.time * 30f)));
        }

        private void StepDim(float dt)
        {
            var target = _sweeping > 0 ? dimAlpha : 0f;
            if (_dim == null)
            {
                if (target <= 0f || cabinet == null)
                {
                    return;
                }

                var rect = new GameObject("Reel Sweep Dim", typeof(RectTransform)).GetComponent<RectTransform>();
                rect.gameObject.layer = gameObject.layer;
                rect.SetParent(_layer, false);
                rect.SetAsFirstSibling();
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
                _dim = rect.gameObject.AddComponent<Image>();
                _dim.raycastTarget = false;
                _dim.color = Color.clear;
            }

            var window = LocalRect(cabinet.ReelWindowRect);
            _dim.rectTransform.anchoredPosition = window.center;
            _dim.rectTransform.sizeDelta = window.size;
            var a = Mathf.MoveTowards(_dim.color.a, target, dt * 4f);
            _dim.color = new Color(0f, 0f, 0f, a);
            _dim.enabled = a > 0f;
        }

        private void Shake(float strength, int power)
        {
            if (cabinet == null || shakePixels <= 0f)
            {
                return;
            }

            if (_shaken == null)
            {
                _shaken = cabinet.ReelWindowRect;
                _shakeBase = _shaken.localPosition;
            }

            _shakeLeft = shakeSeconds;
            _shakeAmplitude = Mathf.Max(_shakeLeft > 0f ? _shakeAmplitude : 0f, shakePixels * strength * (1f + 0.5f * (power - 1)));
        }

        private void StepShake(float dt)
        {
            if (_shaken == null)
            {
                return;
            }

            if (_shakeLeft <= 0f)
            {
                StopShake();
                return;
            }

            _shakeLeft -= dt;
            var k = Mathf.Clamp01(_shakeLeft / shakeSeconds);
            _shaken.localPosition = _shakeBase + (Vector3)(UnityEngine.Random.insideUnitCircle * _shakeAmplitude * k);
        }

        private void StopShake()
        {
            if (_shaken != null)
            {
                _shaken.localPosition = _shakeBase;
                _shaken = null;
            }

            _shakeLeft = 0f;
            _shakeAmplitude = 0f;
        }

        // ---- 粒の仕組み ----

        private void Spawn(Texture2D texture, Vector2 position, Vector2 velocity, float life, float size0, float size1,
            Color color0, Color color1, float gravity = 0f, float spin = 0f, float drag = 0f, float rotation = 0f,
            float flip = 0f, float sway = 0f, float fadeIn = 0f, float aspect = 1f, bool align = false, bool additive = true)
        {
            if (texture == null)
            {
                return;
            }

            EnsurePool();
            var index = -1;
            for (var n = 0; n < _particles.Length; n++)
            {
                var i = (_nextFree + n) % _particles.Length;
                if (!_particles[i].Active)
                {
                    index = i;
                    _nextFree = (i + 1) % _particles.Length;
                    break;
                }
            }

            if (index < 0)
            {
                return; // 上限: 出さない。
            }

            _particles[index] = new Particle
            {
                Active = true,
                Additive = additive,
                Align = align,
                Position = position,
                Velocity = velocity,
                Life = Mathf.Max(0.05f, life),
                Size0 = size0,
                Size1 = size1,
                Aspect = aspect,
                Rotation = rotation,
                Spin = spin,
                Gravity = gravity,
                Drag = drag,
                Flip = flip,
                Sway = sway,
                FadeIn = fadeIn,
                Color0 = color0,
                Color1 = color1,
            };
            var image = _images[index];
            if (image == null)
            {
                image = CreateImage(index);
            }

            image.texture = texture;
            image.material = additive ? _additive : null;
            image.gameObject.SetActive(true);
            image.rectTransform.SetAsLastSibling();
            _activeParticles++;
            Apply(index);
        }

        private void StepParticles(float dt)
        {
            if (_activeParticles == 0 || dt <= 0f)
            {
                return;
            }

            for (var i = 0; i < _particles.Length; i++)
            {
                ref var p = ref _particles[i];
                if (!p.Active)
                {
                    continue;
                }

                p.Age += dt;
                if (p.Age >= p.Life)
                {
                    p.Active = false;
                    _images[i].gameObject.SetActive(false);
                    _activeParticles--;
                    continue;
                }

                p.Velocity.y += p.Gravity * dt;
                if (p.Drag > 0f)
                {
                    p.Velocity *= Mathf.Max(0f, 1f - p.Drag * dt);
                }

                p.Position += p.Velocity * dt;
                p.Rotation += p.Spin * dt;
                Apply(i);
            }
        }

        private void Apply(int index)
        {
            ref var p = ref _particles[index];
            var t = Mathf.Clamp01(p.Age / p.Life);
            var rect = _images[index].rectTransform;
            var size = Mathf.Lerp(p.Size0, p.Size1, t);
            var sway = p.Sway > 0f ? Mathf.Sin(p.Age * 6f + index) * p.Sway * t : 0f;
            rect.anchoredPosition = p.Position + new Vector2(sway, 0f);
            // aspect は横幅の倍率。速度に向けるときは横（テクスチャの x）を進む向きにする。
            rect.sizeDelta = new Vector2(size * p.Aspect, size);
            var angle = p.Align && p.Velocity.sqrMagnitude > 1e-4f
                ? Mathf.Atan2(p.Velocity.y, p.Velocity.x) * Mathf.Rad2Deg + (p.Aspect < 1f ? -90f : 0f)
                : p.Rotation;
            rect.localRotation = Quaternion.Euler(0f, 0f, angle);
            rect.localScale = p.Flip > 0f ? new Vector3(Mathf.Max(0.1f, Mathf.Abs(Mathf.Cos(p.Age * p.Flip))), 1f, 1f) : Vector3.one;
            var color = Color.Lerp(p.Color0, p.Color1, t);
            if (p.FadeIn > 0f && t < p.FadeIn)
            {
                color.a *= t / p.FadeIn;
            }

            _images[index].color = color;
        }

        private void EnsurePool()
        {
            if (_particles != null)
            {
                return;
            }

            _particles = new Particle[MaxParticles];
            _images = new RawImage[MaxParticles];
        }

        private RawImage CreateImage(int index)
        {
            var image = CreateLoose(null, false);
            image.name = "Reel Sweep Particle";
            _images[index] = image;
            return image;
        }

        // 粒の使い回しとは別の RawImage（帯・玉）。
        private RawImage CreateLoose(Texture2D texture, bool additive)
        {
            var rect = new GameObject("Reel Sweep Part", typeof(RectTransform)).GetComponent<RectTransform>();
            rect.gameObject.layer = gameObject.layer;
            rect.SetParent(_layer, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            var image = rect.gameObject.AddComponent<RawImage>();
            image.raycastTarget = false;
            image.texture = texture;
            image.material = additive ? _additive : null;
            return image;
        }

        // ---- 図柄を大きくする ----

        private void StartPulse(RectTransform cell)
        {
            for (var i = 0; i < _pulses.Count; i++)
            {
                if (_pulses[i].Cell == cell)
                {
                    _pulses[i] = new Pulse { Cell = cell };
                    return;
                }
            }

            _pulses.Add(new Pulse { Cell = cell });
        }

        private void StepPulses(float dt)
        {
            for (var i = _pulses.Count - 1; i >= 0; i--)
            {
                var pulse = _pulses[i];
                pulse.Age += dt;
                if (pulse.Cell == null || pulse.Age >= pulseSeconds)
                {
                    if (pulse.Cell != null)
                    {
                        pulse.Cell.localScale = Vector3.one;
                    }

                    _pulses.RemoveAt(i);
                    continue;
                }

                // 一気にふくらみ、ゆっくり戻る。
                var u = pulse.Age / pulseSeconds;
                var k = u < 0.25f ? u / 0.25f : 1f - (u - 0.25f) / 0.75f;
                pulse.Cell.localScale = Vector3.one * (1f + (symbolPulse - 1f) * k);
                _pulses[i] = pulse;
            }
        }

        private void ResetPulses()
        {
            foreach (var pulse in _pulses)
            {
                if (pulse.Cell != null)
                {
                    pulse.Cell.localScale = Vector3.one;
                }
            }

            _pulses.Clear();
        }

        // ---- 補助 ----

        // 部品の矩形をこの層のローカル座標（中心が原点）にする（SlotAlignEffect と同じ）。
        private Rect LocalRect(RectTransform target)
        {
            target.GetWorldCorners(_corners);
            Vector2 min = _layer.InverseTransformPoint(_corners[0]);
            Vector2 max = _layer.InverseTransformPoint(_corners[2]);
            var offset = _layer.rect.size * (_layer.pivot - new Vector2(0.5f, 0.5f));
            return Rect.MinMaxRect(min.x + offset.x, min.y + offset.y, max.x + offset.x, max.y + offset.y);
        }

        // 先頭がいるマス（右端を越えていれば最後のマス）。
        private static Rect CellAt(Rect[] cells, float x)
        {
            for (var i = 0; i < cells.Length - 1; i++)
            {
                if (x <= cells[i].xMax)
                {
                    return cells[i];
                }
            }

            return cells[cells.Length - 1];
        }

        private static float Rng(float min, float max) => UnityEngine.Random.Range(min, max);

        private static Vector2 Rnd(float radius) => UnityEngine.Random.insideUnitCircle * radius;

        private static float Random360() => UnityEngine.Random.Range(0f, 360f);

        private static float Jitter(float amount) => UnityEngine.Random.Range(-amount, amount);

        private static bool Chance(float p) => UnityEngine.Random.value < p;

        private static float Pick(float[] values, int index, float fallback) =>
            values != null && values.Length > 0 ? values[Mathf.Clamp(index, 0, values.Length - 1)] : fallback;
    }
}
