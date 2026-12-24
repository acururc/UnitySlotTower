using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnitySlotTower.Battle;
using UnitySlotTower.Core.Run;
using UnitySlotTower.Core.Slot;
using UnitySlotTower.Slot;

namespace UnitySlotTower.Flow
{
    /// <summary>
    /// ステージクリアの報酬の3択（spec 019 FR-301、G-11、spec 028 FR-004）。札は上げる図柄の絵と「ラインが揃ったときにその図柄になる割合」
    /// （いま ▶ 後の %）、下げる図柄の絵と割合で、文は出さない。クリックか、左右と Enter で選ぶ。見た目は spec 028 FR-006（案 A）。
    /// </summary>
    public sealed class RewardChoiceScreen : MonoBehaviour
    {
        private const string ActionMap = "SlotTower";

        [Serializable]
        public sealed class Card
        {
            public Button button;
            [Tooltip("上げる図柄の絵。")]
            public Image icon;
            [Tooltip("札の上の面（上げる図柄の色で染める、spec 032 FR-004）。")]
            public Graphic glow;
            [Tooltip("上げる図柄のいまの揃う割合（%）。")]
            public TMP_Text nowShare;
            [Tooltip("上げる図柄の選んだ後の揃う割合（%）。")]
            public TMP_Text afterShare;
            [Tooltip("下げる図柄の行（下げる図柄がない報酬では隠す）。")]
            public GameObject downRow;
            [Tooltip("下げる図柄の絵。")]
            public Image downIcon;
            [Tooltip("下げる図柄のいまの揃う割合（%）。")]
            public TMP_Text downNowShare;
            [Tooltip("下げる図柄の選んだ後の揃う割合（%）。")]
            public TMP_Text downAfterShare;
            public GameObject frame;
        }

        [SerializeField] private InputActionAsset inputActions;
        [Tooltip("開いている間はレバーを受け付けない。")]
        [SerializeField] private SlotCabinet slotCabinet;
        [SerializeField] private GameObject panel;
        [SerializeField] private Card[] cards = new Card[3];
        [Tooltip("札の上の進み具合（spec 032 FR-004）。")]
        [SerializeField] private StageTrack stageTrack;
        [SerializeField] private BattleController battle;

        [Tooltip("リールの図柄の絵（SlotSymbol の並び: 赤7・青7・緑7・黄7・バー・コイン・白7）。")]
        [SerializeField] private Sprite[] symbolSprites = new Sprite[7];

        [Tooltip("上げる図柄の後ろの光の色（SlotSymbol の並び）。")]
        [SerializeField] private Color[] symbolGlows = new Color[7];

        [Tooltip("選んでいる札を上へ浮かせる量（px）。")]
        [SerializeField] private float selectedLift = 24f;

        private readonly List<RunReward> _choices = new List<RunReward>(3);
        private readonly List<int> _nowPercents = new List<int>(3);
        private readonly List<int> _afterPercents = new List<int>(3);
        private readonly List<int> _downNowPercents = new List<int>(3);
        private readonly List<int> _downAfterPercents = new List<int>(3);
        private Action<RunReward> _onChosen;
        private InputAction _cursor;
        private InputAction _confirm;
        private Vector2 _lastCursorValue;
        private int _openedFrame = -1;

        /// <summary>開いているか。</summary>
        public bool IsOpen => panel != null && panel.activeSelf;

        /// <summary>キーボードで選んでいる札（0 から）。</summary>
        public int Selected { get; private set; }

        /// <summary>いま出している報酬。</summary>
        public IReadOnlyList<RunReward> Choices => _choices;

        /// <summary><paramref name="index"/> 番目の札の上げる図柄のいまの揃う割合（%、整数。抽選表がなければ -1）。</summary>
        public int NowPercentOf(int index) => _nowPercents[index];

        /// <summary><paramref name="index"/> 番目の札の上げる図柄の選んだ後の揃う割合（%、整数。抽選表がなければ -1）。</summary>
        public int AfterPercentOf(int index) => _afterPercents[index];

        /// <summary><paramref name="index"/> 番目の札の下げる図柄のいまの揃う割合（%、整数。下げる図柄か抽選表がなければ -1）。</summary>
        public int DownNowPercentOf(int index) => _downNowPercents[index];

        /// <summary><paramref name="index"/> 番目の札の下げる図柄の選んだ後の揃う割合（%、整数。下げる図柄か抽選表がなければ -1）。</summary>
        public int DownAfterPercentOf(int index) => _downAfterPercents[index];

        /// <summary>割合（0〜1）を % の整数に丸める（0.5 は切り上げ）。</summary>
        public static int ToPercent(double share) => (int)Math.Round(share * 100, MidpointRounding.AwayFromZero);

        private void Awake()
        {
            var map = inputActions.FindActionMap(ActionMap, true);
            _cursor = map.FindAction("Cursor", true);
            _confirm = map.FindAction("Confirm", true);
            for (var i = 0; i < cards.Length; i++)
            {
                var index = i;
                cards[i].button.onClick.AddListener(() => Choose(index));
            }

            panel.SetActive(false);
        }

        private void OnEnable()
        {
            _cursor.performed += OnCursorAction;
            _cursor.canceled += OnCursorAction;
            _confirm.performed += OnConfirmAction;
            _cursor.actionMap.Enable();
        }

        private void OnDisable()
        {
            _cursor.performed -= OnCursorAction;
            _cursor.canceled -= OnCursorAction;
            _confirm.performed -= OnConfirmAction;
        }

        /// <summary>
        /// 報酬を出す。<paramref name="taken"/> は取った報酬（いまの重みに使う）。選ばれたら閉じて <paramref name="onChosen"/> を1回呼ぶ。
        /// </summary>
        public void Open(IReadOnlyList<RunReward> choices, RunRewards taken, Action<RunReward> onChosen)
        {
            if (choices == null || choices.Count == 0)
            {
                throw new ArgumentException("報酬がない", nameof(choices));
            }

            _choices.Clear();
            _nowPercents.Clear();
            _afterPercents.Clear();
            _downNowPercents.Clear();
            _downAfterPercents.Clear();
            var patterns = slotCabinet != null ? slotCabinet.Patterns : null;
            Func<SlotSymbol, int> bonus = taken != null ? taken.WeightBonus : null;
            for (var i = 0; i < choices.Count && i < cards.Length; i++)
            {
                var reward = choices[i];
                _choices.Add(reward);
                var shift = reward.IsConcreteShift;
                var hasShare = patterns != null && (reward.Kind == RunRewardKind.Weight || shift);
                var after = hasShare ? AfterBonus(bonus, reward) : null;
                _nowPercents.Add(hasShare ? ToPercent(SlotMachine.HitShare(patterns, bonus, reward.Symbol)) : -1);
                _afterPercents.Add(hasShare ? ToPercent(SlotMachine.HitShare(patterns, after, reward.Symbol)) : -1);
                _downNowPercents.Add(hasShare && shift ? ToPercent(SlotMachine.HitShare(patterns, bonus, reward.DownSymbol)) : -1);
                _downAfterPercents.Add(hasShare && shift ? ToPercent(SlotMachine.HitShare(patterns, after, reward.DownSymbol)) : -1);
            }

            _onChosen = onChosen;
            for (var i = 0; i < cards.Length; i++)
            {
                var shown = i < _choices.Count;
                cards[i].button.gameObject.SetActive(shown);
                if (shown)
                {
                    Show(cards[i], _choices[i]);
                    ShowShare(cards[i].nowShare, _nowPercents[i]);
                    ShowShare(cards[i].afterShare, _afterPercents[i]);
                    ShowShare(cards[i].downNowShare, _downNowPercents[i]);
                    ShowShare(cards[i].downAfterShare, _downAfterPercents[i]);
                }
            }

            _openedFrame = Time.frameCount;
            Select(0);
            if (slotCabinet != null) slotCabinet.HeldByScreen = true;
            panel.SetActive(true);
            // いま終えたステージまでが金、次が水色。
            if (stageTrack != null && battle != null && battle.StageCount > 0) stageTrack.Show(battle, battle.StageNumber, battle.StageNumber + 1, false);
        }

        /// <summary><paramref name="index"/> 番目の札を選ぶ。開いていなければ何もしない。</summary>
        public void Choose(int index)
        {
            if (!IsOpen || index < 0 || index >= _choices.Count)
            {
                return;
            }

            var chosen = _choices[index];
            var callback = _onChosen;
            _onChosen = null;
            panel.SetActive(false);
            if (slotCabinet != null) slotCabinet.HeldByScreen = false;
            callback?.Invoke(chosen);
        }

        // 選んだ後の重みの足し分（weight は上げるだけ、shift は上げ +量・下げ −量）。
        private static Func<SlotSymbol, int> AfterBonus(Func<SlotSymbol, int> bonus, RunReward reward)
        {
            var amount = (int)reward.Amount;
            var up = reward.Symbol;
            var shift = reward.IsConcreteShift;
            var down = shift ? reward.DownSymbol : up;
            return s => (bonus?.Invoke(s) ?? 0) + (s == up ? amount : 0) - (shift && s == down ? amount : 0);
        }

        private void Show(Card card, RunReward reward)
        {
            ShowIcon(card.icon, reward.Symbol);
            if (card.glow != null)
            {
                var index = (int)reward.Symbol;
                card.glow.enabled = index >= 0 && index < symbolGlows.Length;
                if (card.glow.enabled) card.glow.color = symbolGlows[index];
            }

            var shift = reward.IsConcreteShift;
            if (card.downRow != null) card.downRow.SetActive(shift);
            if (shift) ShowIcon(card.downIcon, reward.DownSymbol);
        }

        private void ShowIcon(Image icon, SlotSymbol symbol)
        {
            if (icon == null) return;
            var index = (int)symbol;
            icon.sprite = index >= 0 && index < symbolSprites.Length ? symbolSprites[index] : null;
            icon.enabled = icon.sprite != null;
        }

        private static void ShowShare(TMP_Text text, int percent)
        {
            if (text == null) return;
            text.gameObject.SetActive(percent >= 0);
            if (percent >= 0) text.SetText("{0}%", (float)percent);
        }

        private void Select(int index)
        {
            Selected = Mathf.Clamp(index, 0, Mathf.Max(0, _choices.Count - 1));
            for (var i = 0; i < cards.Length; i++)
            {
                var selected = i == Selected;
                if (cards[i].frame != null) cards[i].frame.SetActive(selected);
                // 選んでいる札は上へ浮く（spec 028 FR-006）。
                if (cards[i].button != null)
                {
                    ((RectTransform)cards[i].button.transform).anchoredPosition = new Vector2(0f, selected ? selectedLift : 0f);
                }
            }
        }

        private void OnCursorAction(InputAction.CallbackContext context)
        {
            // 押し続けで繰り返さず、新しく押された左右だけ1回動かす。
            var value = context.ReadValue<Vector2>();
            var dx = value.x != 0f && _lastCursorValue.x == 0f ? (int)Mathf.Sign(value.x) : 0;
            _lastCursorValue = value;
            if (IsOpen && dx != 0)
            {
                Select(Selected + dx);
            }
        }

        // 開いたフレームの Enter（戦闘側の操作の続き）では決めない。
        private void OnConfirmAction(InputAction.CallbackContext context)
        {
            if (IsOpen && Time.frameCount != _openedFrame)
            {
                Choose(Selected);
            }
        }
    }
}
