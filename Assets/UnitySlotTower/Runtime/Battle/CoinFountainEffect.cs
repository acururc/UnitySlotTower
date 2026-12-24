using UnityEngine;
using UnityEngine.UI;
using UnitySlotTower.Core.Battle;
using UnitySlotTower.Core.Simulation;
using UnitySlotTower.Core.Slot;
using UnitySlotTower.Slot;

namespace UnitySlotTower.Battle
{
    /// <summary>
    /// コインの噴水の演出と、倒した敵のドロップが表示へ飛ぶ演出（spec 009 FR-001・FR-002・FR-005・FR-006・FR-009、plan 2章・7章）。
    /// 金貨は筐体（下）→戦闘モニター（上）→上端の帯をまたぐので、<see cref="SlotAlignEffect"/> と同じ UI Canvas いっぱいの透明な層に UI の Image で描く。
    /// 揃うと中段の真ん中のマスから金貨が噴き上がって戦闘カメラが弱く揺れ（ヒットストップなし）、金貨は戦闘モニターの黄金の縁の次に伸びる先へ吸い込まれる。
    /// Core が倍率を上げる瞬間（<see cref="BattleController.CoinGained"/>、揃ってから coin_delay_seconds）に縁が伸び、場の敵が金色に光り、倍率の文字が弾む。
    /// 縁は1段目で下の辺の全体に現れ、左右の辺は段（1〜4）ごとに 1/4 ずつ上へ伸び、ステージの間ずっと残る（spec 031 FR-011）。
    /// 倍率が 1 より上の間は倍率の表示の周りがきらめく。敵を倒すと（<see cref="BattleController.EnemyDefeated"/>）、落とした所持金は緑のお札が所持金の数字へ、
    /// スロットコインは金色のコインが台のコインの数へ飛び、着いた瞬間にその分だけ数字が増えて弾む（飛んでいる間は表示に入れない）。
    /// 時間は戦闘の時間（Time.deltaTime）。部品はこの層の子に作って使い回す。絵は Setup（Build Coin Fountain Effect）が作る自作の PNG。
    /// </summary>
    public sealed class CoinFountainEffect : MonoBehaviour
    {
        private const int MaxCoins = 480;
        private const int MaxPuffs = 48;
        private const int MaxSparkles = 5;

        // 待ちが 0 のとき（倍率はもう上がっている）に噴水を見せる長さ（秒）。
        private const float FallbackSeconds = 1.2f;

        private const int KindFountain = 0;
        private const int KindBill = 1;
        private const int KindDropCoin = 2;

        private const int PunchRate = 0;
        private const int PunchMoney = 1;
        private const int PunchCredit = 2;

        [SerializeField] private SlotCabinet cabinet;
        [SerializeField] private BattleController battle;
        [SerializeField] private BattleFieldView fieldView;
        [SerializeField] private OperationBarStatus status;
        [SerializeField] private Camera battleCamera;

        [Header("絵（Setup が入れる）")]
        [SerializeField] private Sprite coinSprite;
        [Tooltip("所持金のお札（MoneyIconArt と同じ緑）。")]
        [SerializeField] private Sprite billSprite;
        [SerializeField] private Sprite sparkleSprite;
        [Tooltip("閃光と光の輪の絵（丸い光）。")]
        [SerializeField] private Sprite glowSprite;

        [Header("噴き出し")]
        [SerializeField, Min(0)] private int fountainCoins = 5;

        [Header("黄金の縁（spec 021 変更6 FR-008・FR-012）")]
        [Tooltip("味方・敵の表示。倍率が上がる瞬間に場の敵を金色に光らせる。空なら Awake で探す。")]
        [SerializeField] private BattleActorsView actorsView;
        [Tooltip("縁の絵（辺に沿って繰り返す、下が外側・上が内側）。Setup が金色の結晶の帯を入れる（spec 021 変更7）。空なら金貨の絵。")]
        [SerializeField] private Sprite frameSprite;
        [Tooltip("縁の角の絵（左下が角、線の太さの正方形、対角線で左右対称）。内角は2辺に台が付く留め継ぎ、外角は角の点から扇に広がる結晶（変更9）。")]
        [SerializeField] private Sprite frameInnerCornerSprite;
        [SerializeField] private Sprite frameOuterCornerSprite;
        [SerializeField] private Color frameColor = Color.white;
        [Tooltip("左上の発動中のスキルの欄。縁が出ていないときも、左の縁の内側（縁の太さ＋すき間）に左端を合わせる（変更9）。")]
        [SerializeField] private RectTransform skillTray;
        [SerializeField, Range(0f, 1f)] private float skillTrayGap = 0.15f;
        [Tooltip("開閉式の札。下の縁は札の列の上端に沿い、つまみの上を回り込む（spec 021 変更8）。空なら Awake で探す。")]
        [SerializeField] private CardDrawer drawer;
        [Tooltip("所持金の枠の左右の斜辺が、上端で内へ寄る幅（枠の高さに対する割合）。縁は枠の上の角まで敷き、斜辺との間にすき間を作らない（spec 032）。")]
        [SerializeField, Range(0f, 1f)] private float tabSlant = 44f / 74f;
        [Tooltip("縁を描く層。HUD（発動中スキル・ボタン・札）より後ろに置き、HUD を縁の上に重ねる（変更8）。この層と同じ親で画面いっぱい。空ならこの層。")]
        [SerializeField] private RectTransform frameLayer;
        [Tooltip("縁の上のきらめきの絵（空なら sparkleSprite）、1段あたりの数、大きさ（縁の太さ = 1）、1回の長さ（秒、最小〜最大）。")]
        [SerializeField] private Sprite frameGlintSprite;
        [SerializeField, Min(0)] private int frameGlintsPerStage = 3;
        [SerializeField, Min(0f)] private float frameGlintSize = 1.7f;
        [SerializeField] private Vector2 frameGlintSeconds = new Vector2(0.35f, 0.75f);
        [Tooltip("縁に沿って下の中央から先へ流れる光の筋: 1往復の秒数と色。")]
        [SerializeField, Min(0.2f)] private float frameSweepSeconds = 1.8f;
        [SerializeField] private Color frameSweepColor = new Color(1f, 0.97f, 0.8f, 0.45f);
        [Tooltip("縁の太さ（戦闘モニターの幅に対する割合）と、1段目の下の中央の片側の幅（同じく割合）。")]
        [SerializeField, Range(0.01f, 0.1f)] private float frameThickness = 0.06f;
        [SerializeField, Range(0.05f, 0.5f)] private float frameFirstHalfWidth = 0.2f;
        [Tooltip("縁が1段分伸びる秒数。")]
        [SerializeField, Min(0.05f)] private float frameGrowSeconds = 0.6f;
        [Tooltip("金貨が縁の伸びる先に着き終える時点（待ち時間に対する割合）。最後の1枚が着いてから倍率が上がる。")]
        [SerializeField, Range(0.3f, 1f)] private float frameAbsorbRatio = 0.85f;
        [Tooltip("金貨を出し終えるまでの時間（秒）。噴水のように少しずつ出す。")]
        [SerializeField, Min(0f)] private float gushSeconds = 0.3f;
        [Tooltip("金貨の大きさ（中段のマスの高さに対する割合）。")]
        [SerializeField, Min(0f)] private float coinSize = 0.42f;
        [Tooltip("一番高い所に着くまでの時間（秒、最小〜最大）。")]
        [SerializeField] private Vector2 riseSeconds = new Vector2(0.5f, 0.65f);
        [Tooltip("一番高い所の高さ（戦闘モニターの下端 0 → 上端 1、最小〜最大）と、横の広がり（戦闘モニターの幅に対する割合）。")]
        [SerializeField] private Vector2 apexHeight = new Vector2(0.45f, 0.9f);
        [SerializeField, Range(0f, 1f)] private float spread = 0.85f;
        [Tooltip("金貨が回る速さ（毎秒の回転、最小〜最大）。")]
        [SerializeField] private Vector2 spinTurns = new Vector2(1.5f, 3f);
        [Tooltip("噴き出しの閃光の大きさ（中段のマスの高さ = 1）。")]
        [SerializeField, Min(0f)] private float launchFlashSize = 3.5f;
        [SerializeField] private Color flashColor = new Color(1f, 0.9f, 0.45f, 0.9f);

        [Header("吸い込み")]
        [Tooltip("吸い込みが始まる時点（待ち時間に対する割合）。最後の金貨は待ち時間ちょうどに着く。")]
        [SerializeField, Range(0.1f, 0.9f)] private float absorbStart = 0.5f;
        [Tooltip("1枚が倍率の表示まで飛ぶ時間（待ち時間に対する割合）。")]
        [SerializeField, Range(0.05f, 0.5f)] private float absorbFlight = 0.33f;
        [Tooltip("飛ぶ道の膨らみ（距離に対する割合）。")]
        [SerializeField, Range(0f, 0.5f)] private float arc = 0.15f;

        [Header("山場（倍率が上がる瞬間）")]
        [SerializeField, Min(0.05f)] private float punchSeconds = 0.3f;
        [SerializeField, Min(1f)] private float punchScale = 1.5f;
        [Tooltip("光の輪の大きさ（倍率の表示の高さ = 1、始め → 終わり）と長さ（秒）。")]
        [SerializeField] private Vector2 gainRingSize = new Vector2(1f, 5f);
        [SerializeField, Min(0.05f)] private float gainRingSeconds = 0.45f;

        [Header("倒したとき（お札・コイン）")]
        [Tooltip("同時に出ている、倒したときのお札とコインの合計の上限（大量に飛んでよい、spec 021 D-25。壊れない程度の安全の上限）。超えた分は飛ばさずすぐ表示に入れる。")]
        [SerializeField, Min(0)] private int maxKillCoins = 400;
        [Tooltip("倒したときのお札・コインの大きさ（噴水の金貨に対する割合）。")]
        [SerializeField, Min(0f)] private float killCoinScale = 0.6f;
        [Tooltip("飛び出してから表示へ向かうまで（秒）と、飛ぶ時間（秒）。")]
        [SerializeField, Min(0f)] private float killHopSeconds = 0.22f;
        [SerializeField, Min(0.05f)] private float killFlightSeconds = 0.45f;
        [Tooltip("着いたときに数字を弾ませる時間（秒）と倍率。")]
        [SerializeField, Min(0.05f)] private float arrivePunchSeconds = 0.15f;
        [SerializeField, Min(1f)] private float arrivePunchScale = 1.2f;
        [SerializeField] private Color billFlashColor = new Color(0.55f, 1f, 0.6f, 0.8f);

        [Header("きらめき")]
        [Tooltip("倍率の表示の周りのきらめきの大きさ（倍率の表示の高さ = 1）と点滅の速さ（毎秒）。続く効果なので控えめに。")]
        [SerializeField, Min(0f)] private float sparkleSize = 0.6f;
        [SerializeField, Min(0f)] private float sparkleRate = 0.9f;
        [SerializeField] private Color sparkleColor = new Color(1f, 0.92f, 0.5f, 0.85f);

        [Header("揺れ")]
        [SerializeField, Min(0f)] private float shakeSeconds = 0.5f;
        [Tooltip("揺れの幅（ワールド）。黄7・バーと同じくらい（spec 009 D-04）。")]
        [SerializeField, Min(0f)] private float shakeAmplitude = 0.45f;

        private struct Coin
        {
            public Image Image;
            public bool Active;
            public int Kind;
            public int Amount;
            public bool Homing;
            public float Age;
            public float LaunchDelay;
            public Vector2 From;
            public Vector2 Velocity;
            public float Gravity;
            public float HomeAt;
            public float HomeSeconds;
            public Vector2 HomeFrom;
            public float Side;
            public float Size;
            public float SpinPhase;
            public float SpinSpeed;
        }

        private struct Puff
        {
            public Image Image;
            public bool Active;
            public float Age;
            public float Seconds;
            public Vector2 Position;
            public Vector2 Size;
            public Color Color;
        }

        private struct Punch
        {
            public RectTransform Target;
            public Vector3 Base;
            public float Age;
            public float Seconds;
            public float Scale;
        }

        // --- 黄金の縁（spec 021 変更6〜8 FR-012）: 倍率の段で伸びる縁。揃うと金貨が次に伸びる先へ吸い込まれる。
        // 道は片側4本の線: 0 つまみの上辺（中央から外へ）、1 つまみの横を下りる、2 札の列の上端（閉じていれば戦闘モニターの下端）を角まで、
        // 3 角から戦闘モニターの上の端まで。左（0〜3）と右（4〜7）。線の上の帯は法線の側（戦場の側）に縁の太さだけ置く。
        private const int FrameSegments = 4;
        private readonly Vector2[] _segFrom = new Vector2[FrameSegments * 2];
        private readonly Vector2[] _segDir = new Vector2[FrameSegments * 2];
        private readonly Vector2[] _segNormal = new Vector2[FrameSegments * 2];
        private readonly float[] _segLength = new float[FrameSegments * 2];
        private readonly float[] _segShown = new float[FrameSegments * 2];
        private readonly RawImage[] _strips = new RawImage[FrameSegments * 2];
        // 線ごとの、結晶の帯の使い始め（帯の長さに対する割合）。同じ形が並ばないように全部ずらす（spec 031 FR-014）。
        private static readonly float[] StripStarts = { 0.18f, 0.9f, 0.79f, 0f, 0.58f, 0.31f, 0.1f, 0.4f };
        // 変更9: 線と次の線の継ぎ目の角（片側 3つ、継ぎ目 j は線 j と j+1 の間）。
        private const int FrameJoints = FrameSegments - 1;
        private readonly Image[] _joints = new Image[FrameJoints * 2];
        private float _frameThicknessNow;
        private float _frameFill;
        private bool _coinsToFrame;
        private Vector2 _tipLeft;
        private Vector2 _tipRight;

        // 変更7: きらめき、流れる光の筋（左右）。
        private const int MaxFrameGlints = 16;

        private struct Glint
        {
            public Image Image;
            public float Age;
            public float Seconds;
        }

        private readonly Glint[] _glints = new Glint[MaxFrameGlints];
        private readonly Image[] _sweeps = new Image[2];

        /// <summary>縁の上で光っているきらめきの数（テスト用）。</summary>
        public int FrameGlintCount { get; private set; }

        /// <summary>今の倍率の段（0〜4、テスト用）。</summary>
        public int FrameStage { get; private set; }

        /// <summary>下の縁（つまみの周りと札の上）が出ているか、左右の辺が出ているか（テスト用）。</summary>
        public bool IsFrameBottomShown => _segShown[FrameSegments] > 1f;
        public bool IsFrameSideShown => _segShown[FrameSegments + 3] > 1f;

        /// <summary>中央から右へ下の縁が伸びた長さの2倍（つまみの周り＋札の上、この層の単位）と、右の辺の長さ（テスト用）。</summary>
        public float FrameBottomWidth => 2f * (_segShown[FrameSegments] + _segShown[FrameSegments + 1] + _segShown[FrameSegments + 2]);
        public float FrameSideLength => _segShown[FrameSegments + 3];

        /// <summary>出ている角の数（テスト用、変更9）。</summary>
        public int FrameJointCount
        {
            get
            {
                var count = 0;
                foreach (var joint in _joints)
                {
                    count += joint != null && joint.gameObject.activeSelf ? 1 : 0;
                }

                return count;
            }
        }

        /// <summary>
        /// 出ている帯どうし・帯と角が重なる面積（この層の単位の2乗、テスト用、変更9。0 でなければ継ぎ目が重なる）。
        /// つまみの横の上下の角どうし（つまみが縁より低いと重なる、変更13）は数えない。
        /// </summary>
        public float FrameSeamOverlap()
        {
            var total = 0f;
            var count = _strips.Length + _joints.Length;
            for (var a = 0; a < count; a++)
            {
                for (var b = a + 1; b < count; b++)
                {
                    if (IsTabCornerPair(a, b))
                    {
                        continue;
                    }

                    if (PartRect(a, out var ra) && PartRect(b, out var rb))
                    {
                        total += Overlap(ra, rb);
                    }
                }
            }

            return total;
        }

        // 部品 a・b が同じ側のつまみの上の外角（継ぎ目 0）と下の内角（継ぎ目 1）か。
        private bool IsTabCornerPair(int a, int b)
        {
            var ja = a - _strips.Length;
            var jb = b - _strips.Length;
            return ja >= 0 && jb == ja + 1 && ja % FrameJoints == 0;
        }

        // 帯（0〜7）・角（8〜13）の今の四角（この層のローカル座標）。出ていなければ false。
        private bool PartRect(int index, out Rect rect)
        {
            rect = default;
            MaskableGraphic image = index < _strips.Length ? _strips[index] : _joints[index - _strips.Length];
            if (image == null || !image.gameObject.activeSelf)
            {
                return false;
            }

            if (index < _strips.Length)
            {
                StripSpan(index, out var a, out var b);
                var p = _segFrom[index] + _segDir[index] * a;
                var q = _segFrom[index] + _segDir[index] * b + _segNormal[index] * _frameThicknessNow;
                rect = Rect.MinMaxRect(Mathf.Min(p.x, q.x), Mathf.Min(p.y, q.y), Mathf.Max(p.x, q.x), Mathf.Max(p.y, q.y));
                return true;
            }

            var joint = index - _strips.Length;
            var o = joint / FrameJoints * FrameSegments + joint % FrameJoints;
            var corner = _segFrom[o + 1];
            var far = corner + (_segNormal[o] + _segNormal[o + 1]) * _frameThicknessNow;
            rect = Rect.MinMaxRect(Mathf.Min(corner.x, far.x), Mathf.Min(corner.y, far.y), Mathf.Max(corner.x, far.x), Mathf.Max(corner.y, far.y));
            return true;
        }

        /// <summary>発動中のスキルの欄の左端と、左の縁の内側の端との差（この層の単位、テスト用、変更9。0 以上なら重ならない）。</summary>
        public float SkillTrayClearance => skillTray == null ? 0f : LocalRect(skillTray).xMin - (BattleRect().xMin + BattleRect().width * frameThickness);

        /// <summary>縁の部品がクリックを受けるか（テスト用、受けてはいけない）。</summary>
        public bool FrameBlocksClicks
        {
            get
            {
                foreach (var strip in _strips)
                {
                    if (strip != null && strip.raycastTarget)
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        /// <summary>縁の帯が HUD より後ろに描かれるか（テスト用、変更8）。</summary>
        public bool FrameBehindHud => frameLayer != null && frameLayer != _layer
            && frameLayer.parent == _layer.parent && frameLayer.GetSiblingIndex() < _layer.GetSiblingIndex()
            && (drawer == null || frameLayer.GetSiblingIndex() < SiblingUnder(drawer.transform, frameLayer.parent))
            && frameLayer.GetSiblingIndex() < SiblingUnder(status.transform, frameLayer.parent);

        /// <summary>下の縁の帯が札の列・つまみに重なる面積（この層の単位の2乗、テスト用。0 でなければ重なる）。</summary>
        public float FrameHudOverlap()
        {
            if (drawer == null)
            {
                return 0f;
            }

            var cards = LocalRect(drawer.CardsRect);
            var tab = TabCore();
            var monitor = BattleRect();
            // 札の列は枠の外（下）へ隠れた分を除く。
            cards.yMin = Mathf.Max(cards.yMin, monitor.yMin);
            var total = 0f;
            for (var i = 0; i < _strips.Length; i++)
            {
                if (_segShown[i] <= 1f || i % FrameSegments == 3)
                {
                    continue;
                }

                var strip = StripRect(i);
                total += Overlap(strip, cards) + Overlap(strip, tab);
            }

            return total;
        }

        private static float Overlap(Rect a, Rect b)
        {
            var w = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin);
            var h = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin);
            return w > 0.5f && h > 0.5f ? w * h : 0f;
        }

        // 子孫 target を含む、parent の直接の子の並び順。
        private static int SiblingUnder(Transform target, Transform parent)
        {
            while (target != null && target.parent != parent)
            {
                target = target.parent;
            }

            return target != null ? target.GetSiblingIndex() : int.MaxValue;
        }

        private readonly Coin[] _coins = new Coin[MaxCoins];
        private readonly Puff[] _puffs = new Puff[MaxPuffs];
        private readonly Punch[] _punches = new Punch[3];
        private readonly Image[] _sparkles = new Image[MaxSparkles];
        private readonly Vector2[] _targets = new Vector2[3];
        private readonly Vector3[] _corners = new Vector3[4];
        private RectTransform _layer;
        private BattleCameraShake _shake;
        private int _activeCoins;
        private int _activeFountainCoins;
        private int _activeKillCoins;
        private int _activePuffs;
        private int _sparkleCount;

        /// <summary>噴水を始めた回数（テスト用）。</summary>
        public int PlayCount { get; private set; }

        /// <summary>倍率が上がって倍率の表示が弾んだ回数（テスト用）。</summary>
        public int GainCount { get; private set; }

        /// <summary>倒した敵から飛ばしたお札とコインの枚数の合計（テスト用）。</summary>
        public int KillCoinCount { get; private set; }

        /// <summary>倒した敵から飛ばしたお札の枚数の合計（テスト用）。</summary>
        public int BillCount { get; private set; }

        /// <summary>出ている金貨・お札の数（噴水と倒したときの両方）。</summary>
        public int ActiveCoinCount => _activeCoins;

        /// <summary>出ている噴水の金貨の数。</summary>
        public int ActiveFountainCoinCount => _activeFountainCoins;

        /// <summary>出ている、倒したときのお札とコインの数。</summary>
        public int ActiveKillCoinCount => _activeKillCoins;

        /// <summary>同時に出せる、倒したときのお札とコインの上限。</summary>
        public int MaxKillCoins => maxKillCoins;

        /// <summary>出ている倍率の表示の周りのきらめきの数（倍率が 1 より上の間だけ 0 より大きい）。</summary>
        public int SparkleCount => _sparkleCount;

        /// <summary>倍率の文字が弾んでいる。</summary>
        public bool IsPunching => _punches[PunchRate].Age >= 0f && _punches[PunchRate].Target != null;

        /// <summary>カメラが揺れている。</summary>
        public bool IsShaking => _shake != null && _shake.IsShaking;

        /// <summary>噴水の演出中か（噴水の金貨・倍率の弾み・揺れ）。倒したときのお札とコインは含めない。</summary>
        public bool IsFountainPlaying => _activeFountainCoins > 0 || IsPunching || IsShaking;

        /// <summary>演出中か（金貨・お札・閃光・弾み・揺れ・金色の光・スタンプのどれか。続くきらめきは含めない）。</summary>
        public bool IsPlaying => _activeCoins > 0 || _activePuffs > 0 || AnyPunch() || IsShaking;

        private void Awake()
        {
            _layer = (RectTransform)transform;
            _shake = BattleCameraShake.Of(battleCamera);
            if (actorsView == null)
            {
                actorsView = FindAnyObjectByType<BattleActorsView>();
            }

            if (drawer == null)
            {
                drawer = FindAnyObjectByType<CardDrawer>();
            }

            for (var i = 0; i < _punches.Length; i++)
            {
                _punches[i].Age = -1f;
            }
        }

        private void OnEnable()
        {
            cabinet.Aligned += OnAligned;
            battle.CoinGained += OnGained;
            battle.EnemyDefeated += ShowDefeated;
            battle.NodeBegan += Clear;
        }

        private void OnDisable()
        {
            cabinet.Aligned -= OnAligned;
            battle.CoinGained -= OnGained;
            battle.EnemyDefeated -= ShowDefeated;
            battle.NodeBegan -= Clear;
            // シーンを離れるときは部品が先に消えていることがあるので、表示の持ち越しと数字の大きさだけ戻す。
            for (var i = 0; i < _punches.Length; i++)
            {
                EndPunch(i);
            }

            _coinsToFrame = false;
            status.MoneyHeldBack = 0;
            cabinet.CreditHeldBack = 0;
        }

        // 前のステージの金貨・お札・閃光・きらめきを消し、表示を実際の値にそろえる（FR-009）。
        private void Clear()
        {
            for (var i = 0; i < MaxCoins; i++)
            {
                ReleaseCoin(i);
            }

            for (var i = 0; i < MaxPuffs; i++)
            {
                ReleasePuff(i);
            }

            for (var i = 0; i < _punches.Length; i++)
            {
                EndPunch(i);
            }

            SetSparkles(0);
            _coinsToFrame = false;
            HideFrame();
            status.MoneyHeldBack = 0;
            cabinet.CreditHeldBack = 0;
        }

        private void OnAligned(SlotSymbol symbol)
        {
            var effects = battle.Field?.Effects;
            if (symbol != SlotSymbol.Coin || effects == null)
            {
                return;
            }

            PlayCount++;
            var delay = (float)effects.CoinDelaySteps / SimulationClock.StepsPerSecond;
            if (delay <= 0f)
            {
                delay = FallbackSeconds;
            }

            var reel = LocalRect(cabinet.ReelCenterCell(1));
            var monitor = BattleRect();
            // 金貨は黄金の縁の次に伸びる先（左右の先端に交互）へ吸い込まれる。
            _coinsToFrame = true;
            FrameTips(Mathf.Min(4, FrameStage + 1), out _tipLeft, out _tipRight);
            var size = reel.height * coinSize;
            var count = Mathf.Max(1, fountainCoins);
            var hold = delay * frameAbsorbRatio;
            var homeStart = hold * absorbStart;
            var flight = hold * absorbFlight;
            var lastStart = Mathf.Max(homeStart, hold - flight);
            for (var i = 0; i < count; i++)
            {
                var u = count > 1 ? i / (float)(count - 1) : 0f;
                var launch = u * gushSeconds;
                // 横の広がりは順番を混ぜて、左右へ交互に散らす。
                var lane = ((i * 7) % count + 0.5f) / count;
                var apex = new Vector2(
                    monitor.center.x + (lane - 0.5f) * monitor.width * spread,
                    monitor.yMin + monitor.height * Random.Range(apexHeight.x, apexHeight.y));
                var rise = Random.Range(riseSeconds.x, riseSeconds.y);
                var from = reel.center + new Vector2(Random.Range(-0.3f, 0.3f) * reel.width, 0f);
                var gravity = 2f * Mathf.Max(1f, apex.y - from.y) / (rise * rise);
                // 吸い込みの順は打ち上げの順と同じ。最後の1枚が待ち時間ちょうどに着く。
                var homeAt = Mathf.Lerp(homeStart, lastStart, u);
                Spawn(KindFountain, i % 2, from, new Vector2((apex.x - from.x) / rise, gravity * rise), gravity, launch, homeAt - launch, flight,
                    size * Random.Range(0.8f, 1.2f));
            }

            AddPuff(reel.center, Vector2.one * reel.height * launchFlashSize * 0.5f, Vector2.one * reel.height * launchFlashSize, 0.35f, flashColor);
            _shake.Shake(shakeSeconds, shakeAmplitude);
        }

        // Core が倍率を上げた: 縁が伸び始め（UpdateFrame）、場の敵が金色に光り、倍率の文字を弾ませ、光の輪を広げる。
        private void OnGained()
        {
            GainCount++;
            _coinsToFrame = false;
            if (actorsView != null)
            {
                actorsView.FlashEnemiesGold(0f);
            }

            var rect = LocalRect(status.MoneyRateRect);
            AddPuff(rect.center, Vector2.one * rect.height * gainRingSize.x, Vector2.one * rect.height * gainRingSize.y, gainRingSeconds, flashColor);
            StartPunch(PunchRate, status.MoneyRateTextRect, punchSeconds, punchScale);
        }

        /// <summary>
        /// 倒した敵の場所から、落とした所持金はお札（1 枚＋倍率で増える）を所持金の数字へ、スロットコインは枚数分のコインを台のコインの数へ飛ばす。
        /// 飛んでいる分は表示に入れない（FR-009）。同時の上限を超えた分は飛ばさない。敵を倒した通知とテストから呼ぶ。
        /// </summary>
        public void ShowDefeated(BattleEnemy enemy, int money, int coins)
        {
            var effects = battle.Field?.Effects;
            if (fieldView.Map == null || (money <= 0 && coins <= 0))
            {
                return;
            }

            var from = ToLayer(fieldView.PositionToWorld(enemy.X, enemy.Y, enemy.Definition.IsAir) + Vector3.up * 0.3f);
            var size = LocalRect(cabinet.ReelCenterCell(1)).height * coinSize * killCoinScale;
            var gravity = size * 40f;
            var order = 0;
            if (money > 0)
            {
                var rate = effects?.MoneyRate ?? 1d;
                var bills = 1 + Mathf.Max(0, Mathf.RoundToInt((float)((rate - 1d) * 10d)));
                for (var i = 0; i < bills; i++)
                {
                    // 所持金を枚数で分けて持たせる（端数は最初のお札）。
                    var share = money / bills + (i == 0 ? money % bills : 0);
                    if (share > 0 && SpawnDrop(KindBill, share, from, size, gravity, order++))
                    {
                        BillCount++;
                        status.MoneyHeldBack += share;
                    }
                }
            }

            for (var i = 0; i < coins; i++)
            {
                if (SpawnDrop(KindDropCoin, 1, from, size, gravity, order++))
                {
                    cabinet.CreditHeldBack += 1;
                }
            }
        }

        private bool SpawnDrop(int kind, int amount, Vector2 from, float size, float gravity, int order)
        {
            if (_activeKillCoins >= maxKillCoins)
            {
                return false;
            }

            var hop = new Vector2(Random.Range(-1f, 1f) * size * 4f, Random.Range(6f, 9f) * size);
            if (!Spawn(kind, amount, from, hop, gravity, 0f, killHopSeconds + order * 0.05f, killFlightSeconds, size))
            {
                return false;
            }

            KillCoinCount++;
            return true;
        }

        private void Update()
        {
            // 勝利の帯の間は時間が止まる（timeScale 0）が、最後の敵のお札・コインは表示まで飛ばしきる（実時間で進める）。
            var dt = battle.IsShowingVictory ? Time.unscaledDeltaTime : Time.deltaTime;
            if (_activeCoins > 0)
            {
                _targets[KindFountain] = _coinsToFrame ? _tipLeft : LocalRect(status.MoneyRateRect).center;
                _targets[KindBill] = LocalRect(status.MoneyRect).center;
                _targets[KindDropCoin] = LocalRect(cabinet.CreditRect).center;
            }

            for (var i = 0; i < MaxCoins; i++)
            {
                if (_coins[i].Active)
                {
                    UpdateCoin(i, dt);
                }
            }

            for (var i = 0; i < MaxPuffs; i++)
            {
                if (_puffs[i].Active)
                {
                    UpdatePuff(i, dt);
                }
            }

            for (var i = 0; i < _punches.Length; i++)
            {
                UpdatePunch(i, dt);
            }
        }

        private void UpdateCoin(int i, float dt)
        {
            ref var coin = ref _coins[i];
            coin.Age += dt;
            var t = coin.Age - coin.LaunchDelay;
            var image = coin.Image;
            if (t < 0f)
            {
                image.enabled = false;
                return;
            }

            image.enabled = true;
            // 噴水の金貨は縁の左右の先端へ交互に（Amount が 1 なら右）。
            var to = coin.Kind == KindFountain && _coinsToFrame && coin.Amount == 1 ? _tipRight : _targets[coin.Kind];
            var rect = image.rectTransform;
            Vector2 position;
            var scale = 1f;
            if (t < coin.HomeAt)
            {
                position = coin.From + coin.Velocity * t + new Vector2(0f, -0.5f * coin.Gravity * t * t);
            }
            else
            {
                if (!coin.Homing)
                {
                    coin.Homing = true;
                    coin.HomeFrom = rect.anchoredPosition;
                }

                var f = Mathf.Clamp01((t - coin.HomeAt) / coin.HomeSeconds);
                if (f >= 1f)
                {
                    Arrive(i, to);
                    return;
                }

                // 始めはゆっくり、だんだん速く吸い込まれる。
                var e = f * f;
                var line = to - coin.HomeFrom;
                var side = new Vector2(-line.y, line.x) * (arc * coin.Side);
                position = Vector2.Lerp(coin.HomeFrom, to, e) + side * (4f * e * (1f - e));
                scale = Mathf.Lerp(1f, 0.55f, e);
            }

            rect.anchoredPosition = position;
            // 金貨は横に回り、お札は縦に裏返るように見せる（真横でも少し残す）。
            var turn = Mathf.Max(0.12f, Mathf.Abs(Mathf.Cos(coin.SpinPhase + coin.SpinSpeed * t)));
            rect.sizeDelta = coin.Kind == KindBill
                ? new Vector2(coin.Size * 1.6f * scale, coin.Size * turn * scale)
                : new Vector2(coin.Size * turn * scale, coin.Size * scale);
        }

        // 行き先に着いた: 小さくきらめき、お札とコインは持っていた分を表示に入れて数字を弾ませる。
        private void Arrive(int i, Vector2 to)
        {
            ref var coin = ref _coins[i];
            var tiny = coin.Size * 0.8f;
            switch (coin.Kind)
            {
                case KindBill:
                    status.MoneyHeldBack = Mathf.Max(0, status.MoneyHeldBack - coin.Amount);
                    StartPunch(PunchMoney, status.MoneyRect, arrivePunchSeconds, arrivePunchScale);
                    AddPuff(to, Vector2.one * tiny, Vector2.one * tiny * 2.2f, 0.18f, billFlashColor);
                    break;
                case KindDropCoin:
                    cabinet.CreditHeldBack = Mathf.Max(0, cabinet.CreditHeldBack - coin.Amount);
                    StartPunch(PunchCredit, cabinet.CreditRect, arrivePunchSeconds, arrivePunchScale);
                    AddPuff(to, Vector2.one * tiny, Vector2.one * tiny * 2.2f, 0.18f, flashColor);
                    break;
                default:
                    AddPuff(to, Vector2.one * tiny, Vector2.one * tiny * 2.2f, 0.18f, flashColor);
                    break;
            }

            ReleaseCoin(i);
        }

        private void UpdatePuff(int i, float dt)
        {
            ref var puff = ref _puffs[i];
            puff.Age += dt;
            var p = puff.Age / puff.Seconds;
            if (p >= 1f)
            {
                ReleasePuff(i);
                return;
            }

            var rect = puff.Image.rectTransform;
            rect.anchoredPosition = puff.Position;
            rect.sizeDelta = Vector2.one * Mathf.Lerp(puff.Size.x, puff.Size.y, 1f - (1f - p) * (1f - p));
            var color = puff.Color;
            color.a *= (1f - p) * (1f - p);
            puff.Image.color = color;
        }

        // 数字を一瞬大きくして戻す。弾んでいる最中にもう一度来たら、元の大きさは覚えたまま最初から弾ませる。
        private void StartPunch(int slot, RectTransform target, float seconds, float scale)
        {
            ref var punch = ref _punches[slot];
            if (punch.Age < 0f || punch.Target != target)
            {
                EndPunch(slot);
                punch.Target = target;
                punch.Base = target.localScale;
            }

            punch.Age = 0f;
            punch.Seconds = seconds;
            punch.Scale = scale;
        }

        private void UpdatePunch(int slot, float dt)
        {
            ref var punch = ref _punches[slot];
            if (punch.Age < 0f)
            {
                return;
            }

            punch.Age += dt;
            var p = punch.Age / punch.Seconds;
            if (p >= 1f || punch.Target == null)
            {
                EndPunch(slot);
                return;
            }

            punch.Target.localScale = punch.Base * (1f + (punch.Scale - 1f) * Mathf.Sin(Mathf.PI * p));
        }

        private void EndPunch(int slot)
        {
            ref var punch = ref _punches[slot];
            if (punch.Age >= 0f && punch.Target != null)
            {
                punch.Target.localScale = punch.Base;
            }

            punch.Age = -1f;
        }

        private bool AnyPunch()
        {
            for (var i = 0; i < _punches.Length; i++)
            {
                if (_punches[i].Age >= 0f)
                {
                    return true;
                }
            }

            return false;
        }

        // 倍率が 1 より上の間、倍率の表示の周りにきらめきを置く（数は倍率に合わせて 1〜5）。
        private void LateUpdate()
        {
            var effects = battle.Field?.Effects;
            var tenths = effects == null ? 0 : Mathf.RoundToInt((float)((effects.MoneyRate - 1d) * 10d));
            UpdateFrame(effects);
            KeepTrayInsideFrame();
            SetSparkles(Mathf.Clamp(tenths, 0, MaxSparkles));
            if (_sparkleCount == 0)
            {
                return;
            }

            var rect = LocalRect(status.MoneyRateRect);
            var radius = new Vector2(rect.width * 0.6f + rect.height * 0.3f, rect.height * 0.8f);
            for (var i = 0; i < _sparkleCount; i++)
            {
                var phase = i * 2.39996f; // 黄金角でばらす。
                var angle = phase + Time.time * 0.35f;
                var twinkle = Mathf.Sin(Time.time * Mathf.PI * 2f * sparkleRate + phase * 3f);
                twinkle = twinkle > 0f ? twinkle * twinkle : 0f;
                var image = _sparkles[i];
                var r = image.rectTransform;
                r.anchoredPosition = rect.center + new Vector2(Mathf.Cos(angle) * radius.x, Mathf.Sin(angle) * radius.y);
                r.sizeDelta = Vector2.one * rect.height * sparkleSize * (0.4f + 0.6f * twinkle);
                r.localRotation = Quaternion.Euler(0f, 0f, Time.time * 40f + i * 30f);
                var color = sparkleColor;
                color.a *= twinkle;
                image.color = color;
            }
        }

        // 黄金の縁（spec 021 変更6 FR-012）: お金の倍率の段（0〜4）に合わせて、戦闘モニターの下・左・右の辺に縁を出す。
        // 段は Core の倍率から毎フレーム決める（ステージが変わって倍率が 1 に戻れば消える）。広がるときは縁がゆっくり伸び、伸びる先が光る。
        private void UpdateFrame(SlotEffects effects)
        {
            var stage = FrameStageOf(effects);
            if (stage < _frameFill - 0.001f)
            {
                // 減るのはステージの開始だけ: すぐ消す。
                _frameFill = stage;
            }
            else if (stage > _frameFill)
            {
                var before = _frameFill;
                _frameFill = Mathf.MoveTowards(_frameFill, stage, Time.deltaTime / frameGrowSeconds);
                if (before <= 0f && _frameFill > 0f)
                {
                    FlashFrameBottom();
                }

                if (Mathf.FloorToInt(before * 4f) != Mathf.FloorToInt(_frameFill * 4f))
                {
                    // 伸びている間、先端に小さな光を足していく。
                    FrameTips(_frameFill, out var left, out var right);
                    var size = BattleRect().width * frameThickness * 2.5f;
                    AddPuff(left, Vector2.one * size * 0.4f, Vector2.one * size, 0.3f, flashColor);
                    AddPuff(right, Vector2.one * size * 0.4f, Vector2.one * size, 0.3f, flashColor);
                }
            }

            FrameStage = stage;
            DrawFrame();
        }

        // 下の辺の縁が現れる瞬間に、辺の全体を光らせる（spec 031 FR-011）。
        private void FlashFrameBottom()
        {
            const int perSide = 4;
            var monitor = BattleRect();
            _frameThicknessNow = monitor.width * frameThickness;
            BuildFramePath(monitor, _frameThicknessNow);
            FrameExtent(_frameFill);
            var size = _frameThicknessNow * 3.5f;
            for (var side = 0; side < 2; side++)
            {
                var bottom = ShownPath(side) - _segShown[side * FrameSegments + 3];
                for (var i = 0; i < perSide; i++)
                {
                    AddPuff(PathPoint(side, bottom * (i + 0.5f) / perSide, 0.5f, out _), Vector2.one * size * 0.5f, Vector2.one * size, 0.4f, flashColor);
                }
            }
        }

        // 発動中のスキルの欄を左の縁の内側へ寄せる（変更9）。縁が出ていなくても同じ所に置き、縁が伸びても動かない。
        private void KeepTrayInsideFrame()
        {
            if (skillTray == null || battleCamera == null)
            {
                return;
            }

            var monitor = BattleRect();
            var inside = monitor.xMin + monitor.width * frameThickness * (1f + skillTrayGap);
            var shift = inside - LocalRect(skillTray).xMin;
            if (Mathf.Abs(shift) < 0.01f)
            {
                return;
            }

            var parent = skillTray.parent;
            var local = parent != null ? parent.InverseTransformVector(_layer.TransformVector(new Vector3(shift, 0f, 0f))).x : shift;
            skillTray.anchoredPosition += new Vector2(local, 0f);
        }

        /// <summary>倍率の段（倍率 1 で 0、coin_rates の表を4つに割って1ずつ、上限で 4。表が4つなら表の段そのまま）。</summary>
        private int FrameStageOf(SlotEffects effects)
        {
            var rules = cabinet.Rules;
            if (effects == null || rules == null)
            {
                return 0;
            }

            var rate = effects.MoneyRate;
            if (rate <= 1.0001d)
            {
                return 0;
            }

            if (rate >= rules.CoinCap - 1e-6d)
            {
                return 4;
            }

            return Mathf.Clamp(Mathf.CeilToInt((float)(effects.MoneySteps * 4d / rules.CoinRates.Count) - 1e-3f), 1, 4);
        }

        // 縁の道を今の HUD に合わせて作る（札の開閉・画面の大きさに毎フレーム合わせる、変更8）。
        private void BuildFramePath(Rect monitor, float thickness)
        {
            var baseY = monitor.yMin;
            var tab = new Rect(monitor.center.x, monitor.yMin, 0f, 0f);
            if (drawer != null)
            {
                baseY = Mathf.Clamp(LocalRect(drawer.CardsRect).yMax, monitor.yMin, monitor.yMax);
                tab = TabCore();
            }

            // 上の線はつまみの上端に付ける（変更11: 縁は細くせず、すき間も出さない）。つまみの横も角で曲げて飾る（変更13）。
            // つまみが縁の太さより低いと、横を下りる線は角2つに収まり、上の外角と下の内角が少し重なる。
            var tabTop = Mathf.Clamp(tab.yMax, baseY, monitor.yMax);
            var drop = tabTop - baseY;
            for (var side = 0; side < 2; side++)
            {
                var sign = side == 0 ? -1f : 1f;
                var tabEdge = side == 0 ? Mathf.Min(tab.xMin, tab.center.x) : Mathf.Max(tab.xMax, tab.center.x);
                var edgeX = side == 0 ? monitor.xMin : monitor.xMax;
                var o = side * FrameSegments;
                SetSegment(o, new Vector2(tab.center.x, tabTop), new Vector2(sign, 0f), Vector2.up, Mathf.Abs(tabEdge - tab.center.x));
                // 線どうしは角の点でつながる（帯の重なる正方形は角の絵が受け持つ、変更9）。
                SetSegment(o + 1, new Vector2(tabEdge, tabTop), Vector2.down, new Vector2(sign, 0f), drop);
                SetSegment(o + 2, new Vector2(tabEdge, baseY), new Vector2(sign, 0f), Vector2.up, Mathf.Abs(edgeX - tabEdge));
                SetSegment(o + 3, new Vector2(edgeX, baseY), Vector2.up, new Vector2(-sign, 0f), monitor.yMax - baseY);
            }
        }

        // 所持金の枠（台形）の、上端の角より内側の四角。縁は枠より後ろに描くので、斜辺の下へ入った分は枠に隠れる。
        private Rect TabCore()
        {
            var tab = LocalRect(drawer.TabRect);
            var slant = Mathf.Min(tab.height * tabSlant, tab.width * 0.45f);
            return Rect.MinMaxRect(tab.xMin + slant, tab.yMin, tab.xMax - slant, tab.yMax);
        }

        private void SetSegment(int index, Vector2 from, Vector2 direction, Vector2 normal, float length)
        {
            _segFrom[index] = from;
            _segDir[index] = direction;
            _segNormal[index] = normal;
            _segLength[index] = Mathf.Max(0f, length);
        }

        // 段の広さを線ごとの見えている長さにする（spec 031 FR-011）: 下の辺（線 0〜2）は1段目から全体、左右の辺（線 3）は1段ごとに 1/4 ずつ上へ。
        private void FrameExtent(float fill)
        {
            for (var o = 0; o < _segShown.Length; o += FrameSegments)
            {
                for (var i = 0; i < FrameSegments - 1; i++)
                {
                    _segShown[o + i] = fill > 0f ? _segLength[o + i] : 0f;
                }

                _segShown[o + 3] = Mathf.Clamp01(fill * 0.25f) * _segLength[o + 3];
            }
        }

        // 縁の伸びる先（この層のローカル座標）: 左右それぞれ、見えている最後の線の先（帯の太さの真ん中）。
        private void FrameTips(float fill, out Vector2 left, out Vector2 right)
        {
            var monitor = BattleRect();
            var thickness = monitor.width * frameThickness;
            _frameThicknessNow = thickness;
            BuildFramePath(monitor, thickness);
            FrameExtent(fill);
            left = PathPoint(0, float.MaxValue, 0.5f, out _);
            right = PathPoint(1, float.MaxValue, 0.5f, out _);
            // 戻す（描くときにまた今の段で作る）。
            FrameExtent(_frameFill);
        }

        // 道の上の点: 片側（0 左、1 右）の中央から distance 進んだ所（見えている長さまで）。inward は帯の太さに対する内側の位置（0 線の上、1 帯の内側の端）。
        private Vector2 PathPoint(int side, float distance, float inward, out Vector2 direction)
        {
            var o = side * FrameSegments;
            var last = o;
            for (var i = o; i < o + FrameSegments; i++)
            {
                if (_segShown[i] <= 0f)
                {
                    continue;
                }

                last = i;
                if (distance <= _segShown[i])
                {
                    direction = _segDir[i];
                    return _segFrom[i] + _segDir[i] * distance + _segNormal[i] * (_frameThicknessNow * inward);
                }

                distance -= _segShown[i];
            }

            direction = _segDir[last];
            return _segFrom[last] + _segDir[last] * _segShown[last] + _segNormal[last] * (_frameThicknessNow * inward);
        }

        private float ShownPath(int side)
        {
            var total = 0f;
            for (var i = side * FrameSegments; i < (side + 1) * FrameSegments; i++)
            {
                total += _segShown[i];
            }

            return total;
        }

        // 線 index の帯の四角（この層のローカル座標、線は縦か横だけ）。
        private Rect StripRect(int index)
        {
            var a = _segFrom[index];
            var b = a + _segDir[index] * _segShown[index] + _segNormal[index] * _frameThicknessNow;
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
        }

        // 縁を描く。絵は frameSprite（金色の結晶の帯）を線に沿って繰り返し、結晶の先を戦場の側へ向ける。
        // その上にきらめき・流れる光の筋を重ねる（spec 021 変更7）。どれもクリックは通し、HUD より後ろの層に描く（変更8）。
        private void DrawFrame()
        {
            if (_frameFill > 0f)
            {
                EnsureFrameParts();
            }

            var monitor = BattleRect();
            _frameThicknessNow = monitor.width * frameThickness;
            BuildFramePath(monitor, _frameThicknessNow);
            FrameExtent(_frameFill);
            // 1段目で下の辺の全体が一度に現れるので、少しかけて明るくする（spec 031 FR-011）。
            var color = frameColor;
            color.a *= Mathf.Clamp01(_frameFill * 2f);
            for (var i = 0; i < _strips.Length; i++)
            {
                PlaceStrip(i);
                if (_strips[i] != null) _strips[i].color = color;
            }

            for (var i = 0; i < _joints.Length; i++)
            {
                PlaceJoint(i);
                if (_joints[i] != null) _joints[i].color = color;
            }

            DrawGlints();
            DrawSweeps();
        }

        // 縁の部品を初めて出すときにまとめて作る。作った順に重なる: 帯 → 光の筋 → きらめき（毎フレーム並べ替えない）。
        private void EnsureFrameParts()
        {
            if (_strips[0] != null)
            {
                return;
            }

            for (var i = 0; i < _strips.Length; i++)
            {
                var rect = NewPart("Gold Frame " + i, FrameParent);
                _strips[i] = rect.gameObject.AddComponent<RawImage>();
                _strips[i].texture = (frameSprite != null ? frameSprite : coinSprite).texture;
                _strips[i].raycastTarget = false;
                _strips[i].color = frameColor;
            }

            for (var i = 0; i < _joints.Length; i++)
            {
                _joints[i] = NewImage("Gold Frame Corner " + i, frameInnerCornerSprite != null ? frameInnerCornerSprite : coinSprite, FrameParent);
                _joints[i].color = frameColor;
            }

            for (var i = 0; i < _sweeps.Length; i++)
            {
                _sweeps[i] = NewImage("Gold Sweep", glowSprite, FrameParent);
            }

            var glint = frameGlintSprite != null ? frameGlintSprite : sparkleSprite;
            for (var i = 0; i < MaxFrameGlints; i++)
            {
                _glints[i].Image = NewImage("Gold Glint", glint, FrameParent);
                // すぐ置き直す（置き直すときに出す時をずらす）。
                _glints[i].Age = 1f;
                _glints[i].Seconds = 1f;
            }
        }

        private RectTransform FrameParent => frameLayer != null ? frameLayer : _layer;

        // この層のローカル座標を、縁を描く層のローカル座標にする（同じ親で画面いっぱいなら同じ値）。
        private Vector2 ToFrame(Vector2 local) =>
            FrameParent == _layer ? local : (Vector2)FrameParent.InverseTransformPoint(_layer.TransformPoint(local));

        // 線 1本の帯: 横に長い帯を線の向きに回し、絵の上（結晶の先）を法線の側へ向ける。
        private void PlaceStrip(int index)
        {
            var strip = _strips[index];
            StripSpan(index, out var from, out var to);
            var show = _segShown[index] > 1f && to - from > 1f;
            Show(strip, show);
            if (!show)
            {
                return;
            }

            var rect = strip.rectTransform;
            var normal = _segNormal[index];
            var center = _segFrom[index] + _segDir[index] * ((from + to) * 0.5f) + normal * (_frameThicknessNow * 0.5f);
            rect.anchoredPosition = ToFrame(center);
            rect.sizeDelta = new Vector2(to - from, _frameThicknessNow);
            rect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(normal.y, normal.x) * Mathf.Rad2Deg - 90f);
            // 絵の1枚の高さを帯の太さに合わせる。絵は線の始まりに固定し、線が伸びても結晶は滑らない。
            var texture = strip.texture;
            if (texture != null && _frameThicknessNow > 0f)
            {
                var unit = _frameThicknessNow * texture.width / texture.height;
                var start = StripStarts[index] + from / unit;
                var length = (to - from) / unit;
                var forward = Vector2.Dot(_segDir[index], new Vector2(normal.y, -normal.x)) > 0f;
                strip.uvRect = forward ? new Rect(start, 0f, length, 1f) : new Rect(start + length, 0f, -length, 1f);
            }
        }

        // 継ぎ目 joint（片側 0〜2、全体で 0〜5）の前の線の番号。
        private static int JointSegment(int joint) => joint / FrameJoints * FrameSegments + joint % FrameJoints;

        // 継ぎ目に角を出すか: 次の線が伸び始めていて、両方の線に長さがある。
        private bool JointShown(int joint)
        {
            var o = JointSegment(joint);
            return _segShown[o + 1] > 1f && _segLength[o] > 1f && _segLength[o + 1] > 1f;
        }

        // 内角（次の線の帯が前の線の帯の上に重なる側へ曲がる）か。外角は前の線の先の外側に正方形のすき間ができる。
        private bool InnerJoint(int joint)
        {
            var o = JointSegment(joint);
            return Vector2.Dot(_segNormal[o + 1], _segDir[o]) < 0f;
        }

        // 線 index の帯を描く範囲（線の始まりからの長さ）。内角の正方形の分は角の絵に任せて帯を短くする。
        private void StripSpan(int index, out float from, out float to)
        {
            var s = index % FrameSegments;
            var side = index / FrameSegments * FrameJoints;
            from = s > 0 && JointShown(side + s - 1) && InnerJoint(side + s - 1) ? _frameThicknessNow : 0f;
            var end = s < FrameSegments - 1 && JointShown(side + s) && InnerJoint(side + s) ? _frameThicknessNow : 0f;
            to = Mathf.Max(from, Mathf.Min(_segShown[index], _segLength[index] - end));
        }

        // 角 1つ: 角の点から2本の線の法線の側へ、縁の太さの正方形。絵は左下が角なので、対角線（1,1）を2本の法線の和へ回す。
        private void PlaceJoint(int joint)
        {
            var image = _joints[joint];
            var show = JointShown(joint);
            Show(image, show);
            if (!show)
            {
                return;
            }

            var o = JointSegment(joint);
            var inner = InnerJoint(joint);
            var sprite = inner ? frameInnerCornerSprite : frameOuterCornerSprite;
            if (sprite != null && image.sprite != sprite)
            {
                image.sprite = sprite;
            }

            var diagonal = _segNormal[o] + _segNormal[o + 1];
            var rect = image.rectTransform;
            rect.anchoredPosition = ToFrame(_segFrom[o + 1] + diagonal * (_frameThicknessNow * 0.5f));
            rect.sizeDelta = Vector2.one * _frameThicknessNow;
            rect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(diagonal.y, diagonal.x) * Mathf.Rad2Deg - 45f);
        }

        // きらめき: 出ている縁の上のでたらめな場所で、ふくらんで光って消える。段が上がるほど数を増やす。
        private void DrawGlints()
        {
            var left = ShownPath(0);
            var right = ShownPath(1);
            var target = left + right > 1f ? Mathf.Min(MaxFrameGlints, frameGlintsPerStage * Mathf.CeilToInt(_frameFill)) : 0;
            var shown = 0;
            for (var i = 0; i < MaxFrameGlints; i++)
            {
                ref var glint = ref _glints[i];
                var show = i < target && glint.Image != null && glint.Image.sprite != null;
                Show(glint.Image, show);
                if (!show)
                {
                    continue;
                }

                glint.Age += Time.deltaTime;
                var rect = glint.Image.rectTransform;
                if (glint.Age >= glint.Seconds)
                {
                    glint.Age = -Random.Range(0f, 0.5f);
                    glint.Seconds = Random.Range(frameGlintSeconds.x, Mathf.Max(frameGlintSeconds.x, frameGlintSeconds.y));
                    var side = Random.value * (left + right) < left ? 0 : 1;
                    var point = PathPoint(side, Random.Range(0f, side == 0 ? left : right), Random.Range(0.2f, 0.85f), out _);
                    rect.anchoredPosition = ToFrame(point);
                    rect.localRotation = Quaternion.Euler(0f, 0f, Random.Range(-15f, 15f));
                }

                var t = Mathf.Sin(Mathf.Clamp01(glint.Age / glint.Seconds) * Mathf.PI);
                rect.sizeDelta = Vector2.one * _frameThicknessNow * frameGlintSize * t;
                glint.Image.color = new Color(1f, 1f, 1f, t);
                shown++;
            }

            FrameGlintCount = shown;
        }

        // 光の筋: 下の中央から左右へ、縁に沿って先まで流れて消える。少し休んでまた流れる。
        private void DrawSweeps()
        {
            var phase = Mathf.Repeat(Time.time / frameSweepSeconds, 1f) * 1.3f;
            var fade = phase < 1f ? Mathf.Sin(phase * Mathf.PI) : 0f;
            for (var side = 0; side < _sweeps.Length; side++)
            {
                var path = ShownPath(side);
                var show = path > 1f && _sweeps[side] != null && glowSprite != null;
                Show(_sweeps[side], show);
                if (!show)
                {
                    continue;
                }

                var rect = _sweeps[side].rectTransform;
                rect.anchoredPosition = ToFrame(PathPoint(side, Mathf.Clamp01(phase) * path, 0.5f, out var direction));
                rect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
                rect.sizeDelta = new Vector2(_frameThicknessNow * 4f, _frameThicknessNow * 1.6f);
                var color = frameSweepColor;
                color.a *= fade;
                _sweeps[side].color = color;
            }
        }

        private void HideFrame()
        {
            _frameFill = 0f;
            FrameStage = 0;
            for (var i = 0; i < _strips.Length; i++)
            {
                _segShown[i] = 0f;
                Show(_strips[i], false);
            }

            foreach (var joint in _joints)
            {
                Show(joint, false);
            }

            for (var i = 0; i < MaxFrameGlints; i++)
            {
                Show(_glints[i].Image, false);
            }

            foreach (var sweep in _sweeps)
            {
                Show(sweep, false);
            }

            FrameGlintCount = 0;
        }

        private static void Show(Graphic image, bool show)
        {
            if (image != null && image.gameObject.activeSelf != show)
            {
                image.gameObject.SetActive(show);
            }
        }

        private void SetSparkles(int count)
        {
            if (count == _sparkleCount)
            {
                return;
            }

            for (var i = 0; i < MaxSparkles; i++)
            {
                var show = i < count;
                if (show && _sparkles[i] == null)
                {
                    _sparkles[i] = NewImage("Coin Sparkle", sparkleSprite);
                }

                if (_sparkles[i] != null && _sparkles[i].gameObject.activeSelf != show)
                {
                    _sparkles[i].gameObject.SetActive(show);
                }
            }

            _sparkleCount = count;
        }

        private bool Spawn(int kind, int amount, Vector2 from, Vector2 velocity, float gravity, float launchDelay, float homeAt, float homeSeconds, float size)
        {
            for (var i = 0; i < MaxCoins; i++)
            {
                if (_coins[i].Active)
                {
                    continue;
                }

                ref var coin = ref _coins[i];
                if (coin.Image == null)
                {
                    coin.Image = NewImage("Coin", coinSprite);
                }

                coin.Image.sprite = kind == KindBill ? billSprite : coinSprite;
                coin.Active = true;
                coin.Kind = kind;
                coin.Amount = amount;
                coin.Homing = false;
                coin.Age = 0f;
                coin.LaunchDelay = launchDelay;
                coin.From = from;
                coin.Velocity = velocity;
                coin.Gravity = gravity;
                coin.HomeAt = Mathf.Max(0f, homeAt);
                coin.HomeSeconds = Mathf.Max(0.05f, homeSeconds);
                coin.Side = Random.Range(-1f, 1f);
                coin.Size = size;
                coin.SpinPhase = Random.Range(0f, Mathf.PI);
                coin.SpinSpeed = Random.Range(spinTurns.x, spinTurns.y) * Mathf.PI * 2f;
                var rect = coin.Image.rectTransform;
                rect.anchoredPosition = from;
                rect.sizeDelta = Vector2.one * size;
                coin.Image.color = Color.white;
                coin.Image.enabled = launchDelay <= 0f;
                coin.Image.gameObject.SetActive(true);
                _activeCoins++;
                if (kind == KindFountain)
                {
                    _activeFountainCoins++;
                }
                else
                {
                    _activeKillCoins++;
                }

                return true;
            }

            return false;
        }

        private void ReleaseCoin(int i)
        {
            ref var coin = ref _coins[i];
            if (!coin.Active)
            {
                return;
            }

            coin.Active = false;
            coin.Image.gameObject.SetActive(false);
            _activeCoins--;
            if (coin.Kind == KindFountain)
            {
                _activeFountainCoins--;
            }
            else
            {
                _activeKillCoins--;
            }
        }

        private void AddPuff(Vector2 position, Vector2 from, Vector2 to, float seconds, Color color)
        {
            for (var i = 0; i < MaxPuffs; i++)
            {
                if (_puffs[i].Active)
                {
                    continue;
                }

                ref var puff = ref _puffs[i];
                if (puff.Image == null)
                {
                    puff.Image = NewImage("Coin Flash", glowSprite);
                }

                puff.Active = true;
                puff.Age = 0f;
                puff.Seconds = seconds;
                puff.Position = position;
                puff.Size = new Vector2(from.x, to.x);
                puff.Color = color;
                var rect = puff.Image.rectTransform;
                rect.anchoredPosition = position;
                rect.sizeDelta = from;
                puff.Image.color = color;
                puff.Image.gameObject.SetActive(true);
                _activePuffs++;
                return;
            }
        }

        private void ReleasePuff(int i)
        {
            ref var puff = ref _puffs[i];
            if (!puff.Active)
            {
                return;
            }

            puff.Active = false;
            puff.Image.gameObject.SetActive(false);
            _activePuffs--;
        }

        private Image NewImage(string name, Sprite sprite) => NewImage(name, sprite, _layer);

        private Image NewImage(string name, Sprite sprite, RectTransform parent)
        {
            var rect = NewPart(name, parent);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            image.preserveAspect = false;
            return image;
        }

        // 絵の無い、消えた状態の部品。
        private static RectTransform NewPart(string name, RectTransform parent)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.gameObject.layer = parent.gameObject.layer;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.gameObject.SetActive(false);
            return rect;
        }

        // 戦闘モニター（戦闘カメラの写す範囲）をこの層のローカル座標（中心が原点）にする。
        private Rect BattleRect()
        {
            var pixels = battleCamera.pixelRect;
            var min = ScreenToLayer(pixels.min);
            var max = ScreenToLayer(pixels.max);
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        private Vector2 ToLayer(Vector3 world) => ScreenToLayer(battleCamera.WorldToScreenPoint(world));

        private Vector2 ScreenToLayer(Vector2 screen)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_layer, screen, null, out var local);
            return local + _layer.rect.size * (_layer.pivot - new Vector2(0.5f, 0.5f));
        }

        // 部品の矩形をこの層のローカル座標（中心が原点）にする。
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
