using TMPro;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;
using UnitySlotTower.Core.Battle;
using UnitySlotTower.Core.Ui;
using UnitySlotTower.Ui;

namespace UnitySlotTower.Battle
{
    /// <summary>
    /// 操作バーの状態表示とボタン（T308・T349・T365、plan 16.8・17.2・17.5）: ライフ・所持金・残りの敵の数、
    /// 撤退（T384 から選んだ味方の詳細の板 UnitDetailPanel の中。出し入れは板がする）・一時停止（一時停止中は色を変える）・倍速（×1・×2・×3）、
    /// この戦闘のバーの攻撃力倍率とコインの所持金倍率（×1.2 など。倍率なしのときは薄く ×1.0）、
    /// 時間のある効果（白7の停止・黄7の毒・バーの攻撃力・青7の攻撃速度）の残り時間の円（T611、spec 002 FR-113）。
    /// </summary>
    public sealed class OperationBarStatus : MonoBehaviour
    {
        [SerializeField] private BattleController battle;
        [SerializeField] private UnitPlacementInput placementInput;
        [SerializeField] private TMP_Text lifeText;
        [FormerlySerializedAs("coinText")]
        [SerializeField] private TMP_Text moneyText;
        [SerializeField] private Button retreatButton;
        [SerializeField] private Button pauseButton;
        [SerializeField] private Image pauseBackground;
        [SerializeField] private Color pausedColor = new Color(0.95f, 0.75f, 0.2f);
        [Tooltip("バーの攻撃力倍率（攻撃力の印の横）。")]
        [SerializeField] private CanvasGroup attackRateGroup;
        [SerializeField] private TMP_Text attackRateText;
        [Tooltip("コインの所持金倍率（所持金の印の横）。")]
        [SerializeField] private CanvasGroup moneyRateGroup;
        [SerializeField] private TMP_Text moneyRateText;
        [SerializeField, Range(0f, 1f)] private float inactiveRateAlpha = 0.3f;

        [Tooltip("左上の発動中のスキルの欄（spec 021 FR-002）。あれば倍率・停止・毒の出し入れを任せる（薄い表示は使わない）。")]
        [SerializeField] private SlotSkillTray skillTray;
        [Tooltip("残りの敵の数（FR-009）。")]
        [SerializeField] private TMP_Text remainingText;
        [Tooltip("倍速のボタン（FR-011）と倍率の数字（×2）。")]
        [SerializeField] private Button speedButton;
        [SerializeField] private TMP_Text speedText;
        [Tooltip("白7の停止のアイコン（T611、上端の帯）。発動中だけ濃く、残り時間を円のゲージで出す。")]
        [SerializeField] private CanvasGroup stopEffectGroup;
        [SerializeField] private Image stopEffectRing;
        [Tooltip("黄7の毒のアイコン（T611）。")]
        [SerializeField] private CanvasGroup poisonEffectGroup;
        [SerializeField] private Image poisonEffectRing;
        [Tooltip("バーの攻撃力の残り時間の円（T611、攻撃力の印のまわり）。")]
        [SerializeField] private Image attackRateRing;
        [Tooltip("青7の攻撃速度アップのアイコン（spec 023 FR-006、稲妻の人）。発動中だけ欄に出し、残り時間を円で出す。")]
        [SerializeField] private CanvasGroup speedEffectGroup;
        [SerializeField] private Image speedEffectRing;
        [Tooltip("いまのステージ／全体（3/8、spec 025 FR-003）。null なら出さない。")]
        [SerializeField] private TMP_Text stageText;
        [Tooltip("いまのステージまでの目盛り（spec 032 FR-003）。")]
        [SerializeField] private SegmentBar stageBar;
        [Tooltip("ライフの目盛り（spec 032 FR-003）。")]
        [SerializeField] private SegmentBar lifeBar;
        [Tooltip("置いている味方の数の目盛り（spec 025 FR-004、spec 032 FR-003）。null なら出さない。")]
        [SerializeField] private SegmentBar deployBar;
        [Tooltip("配置数が上限に達したときの目盛りの色。")]
        [SerializeField] private Color deployFullColor = new Color(1f, 0.3f, 0.3f);

        private Color _pauseNormalColor;
        private int _shownStage = -1;
        private int _shownStageCount = -1;
        private int _shownLife = -1;
        private int _shownMoney = -1;
        private bool _shownPaused;
        private int _shownAttackRate = -1;
        private int _shownMoneyRate = -1;
        private int _shownRemaining = -1;
        private int _shownSpeed = -1;
        private Graphic[] _lifeGraphics;
        private Color[] _lifeColors;
        private Vector3 _lifeScale;
        private bool _lifeFlashing;

        public bool IsLifeFlashing => _lifeFlashing;
        public float LifeNumberScale => lifeText.transform.localScale.x / _lifeScale.x;

        /// <summary>バーの攻撃力倍率の表示（揃った時の演出の行き先: T366）。</summary>
        public RectTransform AttackRateRect => (RectTransform)attackRateGroup.transform;

        /// <summary>コインの所持金倍率の表示（揃った時の演出の行き先: T366）。</summary>
        public RectTransform MoneyRateRect => (RectTransform)moneyRateGroup.transform;

        /// <summary>所持金の数字（コインの金貨の行き先: spec 009 FR-001・FR-005）。</summary>
        public RectTransform MoneyRect => moneyText.rectTransform;

        /// <summary>コインの所持金倍率の文字（噴水の金貨が着いたときに弾ませる: spec 009 FR-001。枠は SlotAlignEffect が大きさを変える）。</summary>
        public RectTransform MoneyRateTextRect => moneyRateText.rectTransform;

        /// <summary>まだ表示に入れない所持金（飛んでいるお札の分、spec 009 FR-009）。表示は max(0, 所持金 − これ)。</summary>
        public int MoneyHeldBack { get; set; }

        /// <summary>いま表示している所持金（テスト用）。</summary>
        public int ShownMoney => _shownMoney;

        /// <summary>ステージの表示（テスト用、spec 025 FR-003）。</summary>
        public TMP_Text StageText => stageText;

        /// <summary>配置数・ライフの目盛り（テスト用、spec 032 FR-003）。</summary>
        public SegmentBar DeployBar => deployBar;
        public SegmentBar LifeBar => lifeBar;

        /// <summary>配置数が上限のときの色（テスト用）。</summary>
        public Color DeployFullColor => deployFullColor;

        /// <summary>白7の停止のアイコン（揃った時の演出の行き先: T611）。</summary>
        public RectTransform StopEffectRect => (RectTransform)stopEffectGroup.transform;

        /// <summary>青7の攻撃速度のアイコン（揃った時の演出の行き先: spec 023 FR-006）。なければ null。</summary>
        public RectTransform SpeedEffectRect => speedEffectGroup != null ? (RectTransform)speedEffectGroup.transform : null;

        /// <summary>攻撃速度の残り時間の円の割合（効果がないときは0）。</summary>
        public float SpeedRingFill => speedEffectRing != null ? RingFill(speedEffectRing) : 0f;

        /// <summary>攻撃速度のアイコンが発動中か。</summary>
        public bool IsSpeedEffectShown => skillTray != null && skillTray.IsActive(SlotSkillTray.Speed);

        /// <summary>黄7の毒のアイコン（揃った時の演出の行き先: T611）。</summary>
        public RectTransform PoisonEffectRect => (RectTransform)poisonEffectGroup.transform;

        /// <summary>停止の残り時間の円の割合（効果がないときは0）。</summary>
        public float StopRingFill => RingFill(stopEffectRing);

        /// <summary>毒の残り時間の円の割合。</summary>
        public float PoisonRingFill => RingFill(poisonEffectRing);

        /// <summary>バーの攻撃力の残り時間の円の割合。</summary>
        public float AttackRingFill => RingFill(attackRateRing);

        /// <summary>停止のアイコンが発動中の濃さか。</summary>
        public bool IsStopEffectShown => skillTray != null ? skillTray.IsActive(SlotSkillTray.Stop) : stopEffectGroup.alpha >= 1f;

        /// <summary>毒のアイコンが発動中の濃さか。</summary>
        public bool IsPoisonEffectShown => skillTray != null ? skillTray.IsActive(SlotSkillTray.Poison) : poisonEffectGroup.alpha >= 1f;

        private void Awake()
        {
            _pauseNormalColor = pauseBackground.color;
            _lifeScale = lifeText.transform.localScale;
            var icon = lifeText.transform.parent.Find("Life Icon");
            var graphics = icon != null ? icon.GetComponentsInChildren<Graphic>(true) : System.Array.Empty<Graphic>();
            _lifeGraphics = new Graphic[graphics.Length + 1];
            System.Array.Copy(graphics, _lifeGraphics, graphics.Length);
            _lifeGraphics[graphics.Length] = lifeText;
            _lifeColors = new Color[_lifeGraphics.Length];
        }

        private void OnEnable()
        {
            retreatButton.onClick.AddListener(placementInput.RetreatSelected);
            pauseButton.onClick.AddListener(battle.TogglePause);
            speedButton.onClick.AddListener(battle.CycleBattleSpeed);
        }

        private void OnDisable()
        {
            RestoreLife();
            retreatButton.onClick.RemoveListener(placementInput.RetreatSelected);
            pauseButton.onClick.RemoveListener(battle.TogglePause);
            speedButton.onClick.RemoveListener(battle.CycleBattleSpeed);
        }

        private void LateUpdate()
        {
            var run = battle.Run;
            if (run == null)
            {
                return;
            }

            SetNumber(lifeText, run.Field.Life, ref _shownLife);
            UpdateLifeFlash();
            SetNumber(moneyText, Mathf.Max(0, run.Wallet.Coins - MoneyHeldBack), ref _shownMoney, NumericText.YenFormat);
            SetNumber(remainingText, run.RemainingEnemies, ref _shownRemaining);
            SetFraction(stageText, battle.StageNumber, battle.StageCount, ref _shownStage, ref _shownStageCount);
            if (stageBar != null) stageBar.Show(battle.StageNumber);
            if (lifeBar != null) lifeBar.Show(run.Field.Life);
            if (deployBar != null)
            {
                var deployed = run.Summoner.DeployedCount;
                deployBar.Show(deployed, deployed >= run.Summoner.DeployLimit ? deployFullColor : (Color?)null);
            }
            SetNumber(speedText, battle.BattleSpeed, ref _shownSpeed, "×{0}");
            var boosts = run.Field.Effects;
            SetRate(SlotSkillTray.Attack, attackRateGroup, attackRateText, boosts?.AttackRate ?? 1d, ref _shownAttackRate);
            SetRate(SlotSkillTray.Money, moneyRateGroup, moneyRateText, boosts?.MoneyRate ?? 1d, ref _shownMoneyRate);
            SetTimer(SlotSkillTray.Stop, stopEffectGroup, stopEffectRing, boosts?.StopStepsLeft ?? 0, boosts?.StopSteps ?? 0);
            SetTimer(SlotSkillTray.Poison, poisonEffectGroup, poisonEffectRing, boosts?.PoisonStepsLeft ?? 0, boosts?.PoisonSteps ?? 0);
            SetTimer(-1, null, attackRateRing, boosts?.AttackStepsLeft ?? 0, boosts?.AttackSteps ?? 0);
            if (speedEffectGroup != null)
            {
                SetTimer(SlotSkillTray.Speed, speedEffectGroup, speedEffectRing, boosts?.SpeedStepsLeft ?? 0, boosts?.SpeedSteps ?? 0);
            }

            if (battle.IsPaused != _shownPaused)
            {
                _shownPaused = battle.IsPaused;
                speedButton.gameObject.SetActive(!_shownPaused);
                pauseBackground.color = _shownPaused ? pausedColor : _pauseNormalColor;
            }
        }

        private void UpdateLifeFlash()
        {
            var left = battle.BaseFlashUntil - Time.unscaledTime;
            if (left <= 0f)
            {
                RestoreLife();
                return;
            }
            if (!_lifeFlashing)
            {
                for (var i = 0; i < _lifeGraphics.Length; i++) _lifeColors[i] = _lifeGraphics[i].color;
                _lifeFlashing = true;
            }
            for (var i = 0; i < _lifeGraphics.Length; i++) _lifeGraphics[i].color = UnitySlotTower.Ui.UiStyle.Danger;
            var progress = 1f - Mathf.Clamp01(left / BattlePresentationTiming.BaseFlash);
            // 最初の半分で punch し、残りの赤い表示の間は通常の大きさに戻す。
            lifeText.transform.localScale = _lifeScale * (1f + 0.3f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(progress * 2f)));
        }

        private void RestoreLife()
        {
            if (!_lifeFlashing) return;
            _lifeFlashing = false;
            for (var i = 0; i < _lifeGraphics.Length; i++) _lifeGraphics[i].color = _lifeColors[i];
            lifeText.transform.localScale = _lifeScale;
        }

        // 倍率を小数1桁で出す（×1.2）。表示が変わるときだけ書き換える。
        private void SetRate(int trayIndex, CanvasGroup group, TMP_Text text, double rate, ref int shownTenths)
        {
            var tenths = (int)System.Math.Round(rate * 10, System.MidpointRounding.AwayFromZero);
            if (tenths == shownTenths)
            {
                return;
            }

            shownTenths = tenths;
            if (skillTray != null && skillTray.Holds(trayIndex))
            {
                skillTray.SetActive(trayIndex, tenths > 10);
            }
            else
            {
                // 欄の外（所持金の隣のお金の倍率、spec 021 変更10）は、倍率が上がっている間だけ出す。
                group.alpha = tenths > 10 ? 1f : skillTray != null ? 0f : inactiveRateAlpha;
            }

            text.SetText("×{0:1}", tenths / 10f);
        }

        // 時間のある効果（FR-113）: 発動中はアイコンを濃くし、円のゲージを残り時間の割合だけ出す。ないときは薄くして円を隠す。
        private void SetTimer(int trayIndex, CanvasGroup group, Image ring, int stepsLeft, int steps)
        {
            var active = stepsLeft > 0 && steps > 0;
            if (group != null && skillTray != null)
            {
                skillTray.SetActive(trayIndex, active);
            }
            else if (group != null)
            {
                // 一時停止中は同じ場所にタイトルへ戻るボタン（QuitToTitle）が出るので隠す。
                var alpha = battle.IsPaused ? 0f : active ? 1f : inactiveRateAlpha;
                if (group.alpha != alpha)
                {
                    group.alpha = alpha;
                }
            }

            if (ring == null)
            {
                return;
            }

            if (ring.enabled != active)
            {
                ring.enabled = active;
            }

            // fillAmount は値が変わったときだけ描き直しになる。
            ring.fillAmount = active ? (float)stepsLeft / steps : 0f;
        }

        private static float RingFill(Image ring) => ring != null && ring.enabled ? ring.fillAmount : 0f;

        // 「今/全体」を出す。表示が変わったら true。
        private static bool SetFraction(TMP_Text text, int value, int total, ref int shownValue, ref int shownTotal)
        {
            if (text == null || (value == shownValue && total == shownTotal))
            {
                return false;
            }

            shownValue = value;
            shownTotal = total;
            text.SetText("{0}/{1}", (float)value, (float)total);
            return true;
        }

        private static void SetNumber(TMP_Text text, int value, ref int shown, string format = "{0}")
        {
            if (value != shown)
            {
                shown = value;
                text.SetText(format, value);
            }
        }
    }
}
