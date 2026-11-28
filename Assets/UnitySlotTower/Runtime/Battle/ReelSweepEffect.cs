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
    /// そのラインの3マスを左から右へ「先頭」が走り、出目ごとの粒（赤7 炎・青7 氷・緑7 芽吹く光・黄7 毒の泡・バー 闘気・コイン 金貨）を出す。
    /// 先頭が通ったマスの図柄を一瞬大きくし、走り終わるとライン全体に締めの粒を出す。賭け枚数が多いほど粒が多く大きい。
    /// 粒は UI の RawImage を使い回す（UI Canvas いっぱいの透明な層の子）。時間は Time.deltaTime なので一時停止で止まり、倍速で速い。
    /// 見た目の数値は Inspector で調整する。
    /// </summary>
    public sealed class ReelSweepEffect : MonoBehaviour
    {
        private const int MaxParticles = 600;

        [SerializeField] private SlotCabinet cabinet;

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
        [SerializeField] private float[] amountByBet = { 1f, 1.5f, 2.2f };
        [Tooltip("粒の大きさの倍率。")]
        [SerializeField] private float[] sizeByBet = { 1f, 1.15f, 1.3f };

        [Header("全体")]
        [Tooltip("1秒あたりに出す粒の基本の数（出目ごとの割合を掛ける）。")]
        [SerializeField, Min(0f)] private float emitRate = 90f;
        [Tooltip("先頭が通ったマスの図柄を大きくする倍率と秒数。")]
        [SerializeField, Min(1f)] private float symbolPulse = 1.3f;
        [SerializeField, Min(0.05f)] private float pulseSeconds = 0.3f;
        [Tooltip("2本目・3本目のラインで粒を増やす割合。")]
        [SerializeField, Min(0f)] private float multiLineStep = 0.2f;

        private readonly Vector3[] _corners = new Vector3[4];
        private readonly List<Pulse> _pulses = new List<Pulse>();
        private Particle[] _particles;
        private RawImage[] _images;
        private int _activeParticles;
        private int _nextFree;
        private RectTransform _layer;
        private int _playing;

        /// <summary>走っている演出があるか（粒が残っている間も含む）。</summary>
        public bool IsPlaying => _playing > 0 || _activeParticles > 0 || _pulses.Count > 0;

        /// <summary>出ている粒の数（テスト用。演出が終われば 0）。</summary>
        public int ActiveParticleCount => _activeParticles;

        /// <summary>これまでに走らせたラインの数（テスト用）。</summary>
        public int PlayCount { get; private set; }

        /// <summary>直近に走らせたラインの図柄・行・賭け枚数（テスト用）。</summary>
        public SlotSymbol? LastSymbol { get; private set; }

        public int LastRow { get; private set; }
        public int LastPower { get; private set; }

        private struct Particle
        {
            public bool Active;
            public Vector2 Position;
            public Vector2 Velocity;
            public float Age;
            public float Life;
            public float Size0;
            public float Size1;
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

        // 1本のラインを走らせるのに使う値。
        private struct Sweep
        {
            public SlotSymbol Symbol;
            public Rect[] Cells;
            public float Height;
            public float Amount;
            public float Size;
        }

        private void Awake()
        {
            _layer = (RectTransform)transform;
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
        }

        private void OnLineSwept(SlotLineHit hit, int index)
        {
            Play(hit.Symbol, hit.Row, cabinet.SpinBet, index, cabinet.ReelLineSeconds);
        }

        /// <summary>
        /// row 段（上段 -1・中段 0・下段 1）のラインに symbol の演出を seconds 秒で走らせる（撮影・確認用にも公開）。
        /// power は賭け枚数（1〜3）、index はこの回の何本目か（1〜3）。
        /// </summary>
        public void Play(SlotSymbol symbol, int row, int power, int index, float seconds)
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
            };
            var cells = new RectTransform[SlotMachine.ReelCount];
            for (var i = 0; i < cells.Length; i++)
            {
                cells[i] = cabinet.ReelCell(i, row);
                sweep.Cells[i] = LocalRect(cells[i]);
                sweep.Height = Mathf.Max(sweep.Height, sweep.Cells[i].height);
            }

            _ = Run(sweep, cells, Mathf.Max(0.05f, seconds));
        }

        private async Awaitable Run(Sweep sweep, RectTransform[] cells, float seconds)
        {
            _playing++;
            var token = destroyCancellationToken;
            try
            {
                var left = sweep.Cells[0].xMin;
                var right = sweep.Cells[sweep.Cells.Length - 1].xMax;
                var passed = 0;
                var carry = 0f;
                // 締めの粒の分だけ早めに走り終える。
                var travel = seconds * 0.8f;
                for (var t = 0f; t < travel; t += Time.deltaTime)
                {
                    var s = Mathf.Clamp01(t / travel);
                    var headX = Mathf.Lerp(left, right, s);
                    while (passed < cells.Length && headX >= sweep.Cells[passed].center.x)
                    {
                        CellBurst(sweep, sweep.Cells[passed]);
                        StartPulse(cells[passed]);
                        passed++;
                    }

                    carry += emitRate * sweep.Amount * Time.deltaTime;
                    var cell = CellAt(sweep.Cells, headX);
                    for (; carry >= 1f; carry -= 1f)
                    {
                        EmitAtHead(sweep, headX, cell);
                    }

                    await Awaitable.NextFrameAsync(token);
                }

                for (; passed < cells.Length; passed++)
                {
                    CellBurst(sweep, sweep.Cells[passed]);
                    StartPulse(cells[passed]);
                }

                Finale(sweep);
            }
            catch (OperationCanceledException)
            {
                // シーンを離れた: 層ごと消えるので片付けない。
            }
            finally
            {
                _playing--;
            }
        }

        private void Update()
        {
            var dt = Time.deltaTime;
            StepParticles(dt);
            StepPulses(dt);
        }

        // ---- 出目ごとの粒 ----

        // 先頭の位置から流れ続ける粒。
        private void EmitAtHead(Sweep w, float x, Rect cell)
        {
            var h = w.Height;
            var k = w.Size;
            var y = RandomY(cell, 0.45f);
            switch (w.Symbol)
            {
                case SlotSymbol.Red7:
                    // 炎が立ち上り、火の粉が舞う。
                    Spawn(flameTexture, new Vector2(x + Jitter(h * 0.15f), cell.yMin + h * UnityEngine.Random.Range(0.05f, 0.4f)),
                        new Vector2(Jitter(h * 0.2f), h * UnityEngine.Random.Range(1.2f, 2.2f)),
                        UnityEngine.Random.Range(0.35f, 0.6f), h * 0.55f * k, h * 0.15f * k,
                        new Color(1f, 0.9f, 0.45f, 1f), new Color(1f, 0.15f, 0.05f, 0f), spin: Jitter(90f), drag: 1.5f);
                    if (Chance(0.5f))
                    {
                        Spawn(sparkTexture, new Vector2(x, y), new Vector2(Jitter(h * 1.2f), h * UnityEngine.Random.Range(1f, 2.5f)),
                            UnityEngine.Random.Range(0.4f, 0.8f), h * 0.12f * k, h * 0.04f * k,
                            new Color(1f, 0.85f, 0.4f, 1f), new Color(1f, 0.3f, 0.1f, 0f), gravity: -h * 2.5f, spin: Jitter(360f));
                    }

                    break;
                case SlotSymbol.Blue7:
                    // 氷の結晶がマスを覆っていき、冷気が流れる。
                    Spawn(starTexture, new Vector2(x + Jitter(h * 0.12f), y), Vector2.zero,
                        UnityEngine.Random.Range(0.6f, 0.9f), h * 0.05f * k, h * UnityEngine.Random.Range(0.25f, 0.4f) * k,
                        new Color(0.85f, 0.97f, 1f, 0.95f), new Color(0.4f, 0.75f, 1f, 0f), spin: Jitter(40f), rotation: UnityEngine.Random.Range(0f, 360f), fadeIn: 0.05f);
                    if (Chance(0.35f))
                    {
                        Spawn(smokeTexture, new Vector2(x, y), new Vector2(h * UnityEngine.Random.Range(0.3f, 0.8f), Jitter(h * 0.15f)),
                            UnityEngine.Random.Range(0.6f, 1f), h * 0.4f * k, h * 0.9f * k,
                            new Color(0.75f, 0.9f, 1f, 0.45f), new Color(0.6f, 0.8f, 1f, 0f), spin: Jitter(30f), drag: 1f, fadeIn: 0.2f);
                    }

                    break;
                case SlotSymbol.Green7:
                    // 光の粒が下から芽吹くように上がる。
                    Spawn(circleTexture, new Vector2(x + Jitter(h * 0.25f), cell.yMin + h * UnityEngine.Random.Range(0f, 0.2f)),
                        new Vector2(0f, h * UnityEngine.Random.Range(0.8f, 1.6f)),
                        UnityEngine.Random.Range(0.6f, 1f), h * 0.16f * k, h * 0.04f * k,
                        new Color(0.8f, 1f, 0.5f, 1f), new Color(0.3f, 1f, 0.4f, 0f), sway: h * 0.4f, fadeIn: 0.15f);
                    if (Chance(0.3f))
                    {
                        Spawn(twinkleTexture, new Vector2(x + Jitter(h * 0.3f), y), new Vector2(0f, h * 0.4f),
                            UnityEngine.Random.Range(0.4f, 0.7f), h * 0.05f * k, h * 0.22f * k,
                            new Color(1f, 1f, 0.8f, 1f), new Color(0.5f, 1f, 0.5f, 0f), spin: Jitter(120f));
                    }

                    break;
                case SlotSymbol.Yellow7:
                    // 毒の泡が湧いてふくらみ、霧が漂う。
                    Spawn(circleTexture, new Vector2(x + Jitter(h * 0.3f), cell.yMin + h * UnityEngine.Random.Range(0f, 0.3f)),
                        new Vector2(Jitter(h * 0.1f), h * UnityEngine.Random.Range(0.4f, 0.9f)),
                        UnityEngine.Random.Range(0.5f, 0.9f), h * 0.06f * k, h * UnityEngine.Random.Range(0.18f, 0.3f) * k,
                        new Color(0.85f, 1f, 0.2f, 0.9f), new Color(0.6f, 0.2f, 0.8f, 0f), sway: h * 0.15f, fadeIn: 0.1f);
                    if (Chance(0.3f))
                    {
                        Spawn(smokeTexture, new Vector2(x, y), new Vector2(h * 0.2f, h * 0.25f),
                            UnityEngine.Random.Range(0.7f, 1.1f), h * 0.4f * k, h * 0.85f * k,
                            new Color(0.65f, 0.75f, 0.15f, 0.45f), new Color(0.45f, 0.15f, 0.55f, 0f), spin: Jitter(25f), drag: 0.8f, fadeIn: 0.25f);
                    }

                    break;
                case SlotSymbol.Bar:
                    // 白い闘気が燃え上がり、火花が走る。
                    Spawn(flameTexture, new Vector2(x + Jitter(h * 0.25f), cell.yMin + h * UnityEngine.Random.Range(0f, 0.3f)),
                        new Vector2(Jitter(h * 0.1f), h * UnityEngine.Random.Range(1.8f, 2.8f)),
                        UnityEngine.Random.Range(0.3f, 0.5f), h * 0.35f * k, h * 0.6f * k,
                        new Color(1f, 1f, 1f, 0.9f), new Color(0.4f, 0.75f, 1f, 0f), drag: 1.2f);
                    if (Chance(0.4f))
                    {
                        Spawn(sparkTexture, new Vector2(x, y), new Vector2(h * UnityEngine.Random.Range(1f, 2.5f), Jitter(h * 1.5f)),
                            UnityEngine.Random.Range(0.25f, 0.45f), h * 0.14f * k, h * 0.03f * k,
                            new Color(1f, 1f, 0.9f, 1f), new Color(0.6f, 0.85f, 1f, 0f), spin: Jitter(360f), drag: 2f);
                    }

                    break;
                case SlotSymbol.Coin:
                    // 金貨が跳ね上がって回り、きらめきが散る。
                    if (Chance(0.45f))
                    {
                        Spawn(coinTexture, new Vector2(x + Jitter(h * 0.2f), cell.center.y),
                            new Vector2(Jitter(h * 0.8f), h * UnityEngine.Random.Range(2.2f, 3.4f)),
                            UnityEngine.Random.Range(0.7f, 1f), h * 0.28f * k, h * 0.24f * k,
                            Color.white, new Color(1f, 0.95f, 0.7f, 0f), gravity: -h * 7f, flip: UnityEngine.Random.Range(10f, 18f));
                    }

                    Spawn(sparkleTexture, new Vector2(x + Jitter(h * 0.3f), y), new Vector2(Jitter(h * 0.3f), h * 0.3f),
                        UnityEngine.Random.Range(0.3f, 0.6f), h * 0.05f * k, h * 0.22f * k,
                        new Color(1f, 0.95f, 0.6f, 1f), new Color(1f, 0.75f, 0.2f, 0f), spin: Jitter(200f));
                    break;
            }
        }

        // 先頭がマスの中心を通ったときの粒。
        private void CellBurst(Sweep w, Rect cell)
        {
            var h = w.Height;
            var k = w.Size;
            var c = cell.center;
            var count = Mathf.RoundToInt(8 * w.Amount);
            switch (w.Symbol)
            {
                case SlotSymbol.Red7:
                    Spawn(fireTexture, c, Vector2.zero, 0.35f, h * 0.6f * k, h * 1.3f * k,
                        new Color(1f, 0.85f, 0.4f, 0.9f), new Color(1f, 0.2f, 0f, 0f), rotation: UnityEngine.Random.Range(0f, 360f));
                    Spawn(scorchTexture, c, Vector2.zero, 0.9f, h * 0.9f * k, h * 1f * k,
                        new Color(0.45f, 0.08f, 0.02f, 0.6f), new Color(0.2f, 0.02f, 0f, 0f), rotation: UnityEngine.Random.Range(0f, 360f), fadeIn: 0.05f);
                    for (var i = 0; i < count; i++)
                    {
                        var v = UnityEngine.Random.insideUnitCircle.normalized * h * UnityEngine.Random.Range(1.5f, 3f);
                        Spawn(sparkTexture, c, v, UnityEngine.Random.Range(0.3f, 0.6f), h * 0.12f * k, h * 0.03f * k,
                            new Color(1f, 0.8f, 0.3f, 1f), new Color(1f, 0.2f, 0f, 0f), gravity: -h * 3f, drag: 1.5f);
                    }

                    break;
                case SlotSymbol.Blue7:
                    Spawn(circleTexture, c, Vector2.zero, 0.3f, h * 0.4f * k, h * 1.2f * k,
                        new Color(0.85f, 0.97f, 1f, 0.8f), new Color(0.5f, 0.8f, 1f, 0f));
                    for (var i = 0; i < count; i++)
                    {
                        Spawn(starTexture, c + UnityEngine.Random.insideUnitCircle * h * 0.35f, Vector2.zero,
                            UnityEngine.Random.Range(0.5f, 0.8f), 0f, h * UnityEngine.Random.Range(0.2f, 0.35f) * k,
                            new Color(1f, 1f, 1f, 1f), new Color(0.5f, 0.8f, 1f, 0f), rotation: UnityEngine.Random.Range(0f, 360f), fadeIn: 0.1f);
                    }

                    break;
                case SlotSymbol.Green7:
                    Spawn(greenCircleTexture, c, Vector2.zero, 0.8f, h * 0.5f * k, h * 1.1f * k,
                        new Color(0.6f, 1f, 0.6f, 0.9f), new Color(0.3f, 1f, 0.5f, 0f), spin: 120f, fadeIn: 0.15f);
                    for (var i = 0; i < count; i++)
                    {
                        Spawn(twinkleTexture, c + UnityEngine.Random.insideUnitCircle * h * 0.4f, new Vector2(0f, h * 0.6f),
                            UnityEngine.Random.Range(0.4f, 0.7f), h * 0.05f * k, h * 0.2f * k,
                            new Color(1f, 1f, 0.8f, 1f), new Color(0.4f, 1f, 0.5f, 0f), spin: Jitter(150f));
                    }

                    break;
                case SlotSymbol.Yellow7:
                    for (var i = 0; i < count; i++)
                    {
                        var v = UnityEngine.Random.insideUnitCircle * h * 1.2f;
                        Spawn(circleTexture, c + UnityEngine.Random.insideUnitCircle * h * 0.2f, v,
                            UnityEngine.Random.Range(0.35f, 0.6f), h * 0.08f * k, h * 0.2f * k,
                            new Color(0.85f, 1f, 0.25f, 1f), new Color(0.55f, 0.15f, 0.75f, 0f), drag: 2f);
                    }

                    Spawn(smokeTexture, c, Vector2.zero, 0.8f, h * 0.6f * k, h * 1.3f * k,
                        new Color(0.6f, 0.7f, 0.1f, 0.5f), new Color(0.4f, 0.1f, 0.5f, 0f), spin: 40f, fadeIn: 0.2f);
                    break;
                case SlotSymbol.Bar:
                    Spawn(barCircleTexture, c, Vector2.zero, 0.6f, h * 1.2f * k, h * 0.7f * k,
                        new Color(1f, 1f, 1f, 0.9f), new Color(0.5f, 0.8f, 1f, 0f), spin: -200f, fadeIn: 0.1f);
                    Spawn(circleTexture, c, Vector2.zero, 0.25f, h * 0.3f * k, h * 1.3f * k,
                        new Color(1f, 1f, 1f, 0.8f), new Color(0.6f, 0.85f, 1f, 0f));
                    break;
                case SlotSymbol.Coin:
                    Spawn(coinGlowTexture, c, Vector2.zero, 0.4f, h * 0.6f * k, h * 1.3f * k,
                        new Color(1f, 0.9f, 0.5f, 0.9f), new Color(1f, 0.7f, 0.2f, 0f));
                    for (var i = 0; i < count / 2; i++)
                    {
                        Spawn(coinTexture, c, new Vector2(Jitter(h * 1.5f), h * UnityEngine.Random.Range(2.5f, 4f)),
                            UnityEngine.Random.Range(0.7f, 1f), h * 0.3f * k, h * 0.25f * k,
                            Color.white, new Color(1f, 0.95f, 0.7f, 0f), gravity: -h * 7f, flip: UnityEngine.Random.Range(10f, 18f));
                    }

                    break;
            }
        }

        // 走り終えたときにライン全体へ出す締めの粒。
        private void Finale(Sweep w)
        {
            var h = w.Height;
            var k = w.Size;
            var line = Rect.MinMaxRect(w.Cells[0].xMin, w.Cells[0].yMin, w.Cells[w.Cells.Length - 1].xMax, w.Cells[0].yMax);
            var count = Mathf.RoundToInt(14 * w.Amount);
            for (var i = 0; i < count; i++)
            {
                var p = new Vector2(UnityEngine.Random.Range(line.xMin, line.xMax), UnityEngine.Random.Range(line.yMin, line.yMax));
                switch (w.Symbol)
                {
                    case SlotSymbol.Red7:
                        Spawn(flameTexture, p, new Vector2(0f, h * UnityEngine.Random.Range(1.5f, 2.5f)), 0.5f, h * 0.6f * k, h * 0.2f * k,
                            new Color(1f, 0.8f, 0.35f, 1f), new Color(0.9f, 0.1f, 0f, 0f), drag: 1.5f);
                        break;
                    case SlotSymbol.Blue7:
                        // 凍ったラインが割れて破片が散る。
                        Spawn(twinkleTexture, p, UnityEngine.Random.insideUnitCircle * h * 2f + Vector2.up * h, UnityEngine.Random.Range(0.5f, 0.8f),
                            h * 0.18f * k, h * 0.06f * k, new Color(0.9f, 1f, 1f, 1f), new Color(0.4f, 0.7f, 1f, 0f),
                            gravity: -h * 5f, spin: Jitter(500f));
                        break;
                    case SlotSymbol.Green7:
                        Spawn(circleTexture, p, new Vector2(0f, h * 1.2f), UnityEngine.Random.Range(0.6f, 0.9f), h * 0.14f * k, 0f,
                            new Color(0.9f, 1f, 0.6f, 1f), new Color(0.3f, 1f, 0.4f, 0f), sway: h * 0.3f);
                        break;
                    case SlotSymbol.Yellow7:
                        Spawn(circleTexture, p, Vector2.zero, UnityEngine.Random.Range(0.25f, 0.4f), h * 0.1f * k, h * 0.3f * k,
                            new Color(0.9f, 1f, 0.3f, 1f), new Color(0.6f, 0.2f, 0.8f, 0f));
                        break;
                    case SlotSymbol.Bar:
                        Spawn(sparkTexture, p, UnityEngine.Random.insideUnitCircle.normalized * h * 3f, 0.35f, h * 0.16f * k, h * 0.03f * k,
                            new Color(1f, 1f, 1f, 1f), new Color(0.5f, 0.8f, 1f, 0f), spin: Jitter(360f), drag: 2f);
                        break;
                    case SlotSymbol.Coin:
                        Spawn(sparkleTexture, p, Vector2.up * h * 0.5f, UnityEngine.Random.Range(0.4f, 0.7f), h * 0.05f * k, h * 0.25f * k,
                            new Color(1f, 1f, 0.7f, 1f), new Color(1f, 0.75f, 0.2f, 0f), spin: Jitter(200f));
                        break;
                }
            }

            // 青7・バーはライン全体が光る。
            if (w.Symbol == SlotSymbol.Blue7 || w.Symbol == SlotSymbol.Bar)
            {
                var tint = w.Symbol == SlotSymbol.Blue7 ? new Color(0.8f, 0.95f, 1f, 0.7f) : new Color(1f, 1f, 1f, 0.7f);
                foreach (var cell in w.Cells)
                {
                    Spawn(circleTexture, cell.center, Vector2.zero, 0.3f, h * 0.8f * k, h * 1.4f * k, tint, new Color(tint.r, tint.g, tint.b, 0f));
                }
            }
        }

        // ---- 粒の仕組み ----

        private void Spawn(Texture2D texture, Vector2 position, Vector2 velocity, float life, float size0, float size1,
            Color color0, Color color1, float gravity = 0f, float spin = 0f, float drag = 0f, float rotation = 0f,
            float flip = 0f, float sway = 0f, float fadeIn = 0f)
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
                Position = position,
                Velocity = velocity,
                Life = Mathf.Max(0.05f, life),
                Size0 = size0,
                Size1 = size1,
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
            rect.sizeDelta = new Vector2(size, size);
            rect.localRotation = Quaternion.Euler(0f, 0f, p.Rotation);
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
            var rect = new GameObject("Reel Sweep Particle", typeof(RectTransform)).GetComponent<RectTransform>();
            rect.gameObject.layer = gameObject.layer;
            rect.SetParent(_layer, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            var image = rect.gameObject.AddComponent<RawImage>();
            image.raycastTarget = false;
            _images[index] = image;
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

                var k = Mathf.Sin(Mathf.PI * pulse.Age / pulseSeconds);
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

        private static float RandomY(Rect cell, float spread) => cell.center.y + UnityEngine.Random.Range(-spread, spread) * cell.height;

        private static float Jitter(float amount) => UnityEngine.Random.Range(-amount, amount);

        private static bool Chance(float p) => UnityEngine.Random.value < p;

        private static float Pick(float[] values, int index, float fallback) =>
            values != null && values.Length > 0 ? values[Mathf.Clamp(index, 0, values.Length - 1)] : fallback;
    }
}
