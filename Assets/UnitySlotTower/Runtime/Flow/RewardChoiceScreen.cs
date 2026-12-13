using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnitySlotTower.Core.Run;
using UnitySlotTower.Core.Slot;
using UnitySlotTower.Slot;

namespace UnitySlotTower.Flow
{
    /// <summary>
    /// ステージクリアの報酬の3択（spec 019 FR-301、G-11、spec 025 FR-002）。札はリールの図柄の絵、段の印（いまの段 ▶ 選んだ後の段）、
    /// 「ラインが揃ったときにその図柄になる割合」（いま ▶ 後の %）で、文は出さない。クリックか、左右と Enter で選ぶ。枠の見た目は仮。
    /// </summary>
    public sealed class RewardChoiceScreen : MonoBehaviour
    {
        private const string ActionMap = "SlotTower";

        [Serializable]
        public sealed class Card
        {
            public Button button;
            public Image icon;
            [Tooltip("いまの段の印（左から1段目、2段目）。")]
            public Image[] nowPips;
            [Tooltip("選んだ後の段の印。")]
            public Image[] afterPips;
            [Tooltip("いまの揃う割合（%）。")]
            public TMP_Text nowShare;
            [Tooltip("選んだ後の揃う割合（%）。")]
            public TMP_Text afterShare;
            public GameObject frame;
        }

        [SerializeField] private InputActionAsset inputActions;
        [Tooltip("開いている間はレバーを受け付けない。")]
        [SerializeField] private SlotCabinet slotCabinet;
        [SerializeField] private GameObject panel;
        [SerializeField] private Card[] cards = new Card[3];

        [Tooltip("リールの図柄の絵（SlotSymbol の並び: 赤7・青7・緑7・黄7・バー・コイン・白7）。")]
        [SerializeField] private Sprite[] symbolSprites = new Sprite[7];

        [SerializeField] private Color filledPip = new Color(1f, 0.85f, 0.2f);
        [Tooltip("選ぶと増える段の印。")]
        [SerializeField] private Color gainedPip = new Color(0.45f, 1f, 0.45f);
        [SerializeField] private Color emptyPip = new Color(1f, 1f, 1f, 0.18f);

        private readonly List<RunReward> _choices = new List<RunReward>(3);
        private readonly List<int> _levels = new List<int>(3);
        private readonly List<int> _nowPercents = new List<int>(3);
        private readonly List<int> _afterPercents = new List<int>(3);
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

        /// <summary><paramref name="index"/> 番目の札に出したいまの段（選ぶと1つ増える）。</summary>
        public int LevelOf(int index) => _levels[index];

        /// <summary><paramref name="index"/> 番目の札のいまの揃う割合（%、整数。抽選表がなければ -1）。</summary>
        public int NowPercentOf(int index) => _nowPercents[index];

        /// <summary><paramref name="index"/> 番目の札の選んだ後の揃う割合（%、整数。抽選表がなければ -1）。</summary>
        public int AfterPercentOf(int index) => _afterPercents[index];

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
        /// 報酬を出す。<paramref name="taken"/> は取った回数（段の印に使う）。選ばれたら閉じて <paramref name="onChosen"/> を1回呼ぶ。
        /// </summary>
        public void Open(IReadOnlyList<RunReward> choices, RunRewards taken, Action<RunReward> onChosen)
        {
            if (choices == null || choices.Count == 0)
            {
                throw new ArgumentException("報酬がない", nameof(choices));
            }

            _choices.Clear();
            _levels.Clear();
            _nowPercents.Clear();
            _afterPercents.Clear();
            var patterns = slotCabinet != null ? slotCabinet.Patterns : null;
            Func<SlotSymbol, int> bonus = taken != null ? taken.WeightBonus : null;
            for (var i = 0; i < choices.Count && i < cards.Length; i++)
            {
                var reward = choices[i];
                _choices.Add(reward);
                _levels.Add(taken != null ? taken.Taken(reward.Id) : 0);
                var hasShare = patterns != null && reward.Kind == RunRewardKind.Weight;
                _nowPercents.Add(hasShare ? ToPercent(SlotMachine.HitShare(patterns, bonus, reward.Symbol)) : -1);
                _afterPercents.Add(hasShare
                    ? ToPercent(SlotMachine.HitShare(patterns, bonus, reward.Symbol, (int)reward.Amount))
                    : -1);
            }

            _onChosen = onChosen;
            for (var i = 0; i < cards.Length; i++)
            {
                var shown = i < _choices.Count;
                cards[i].button.gameObject.SetActive(shown);
                if (shown)
                {
                    Show(cards[i], _choices[i], _levels[i]);
                    ShowShare(cards[i].nowShare, _nowPercents[i]);
                    ShowShare(cards[i].afterShare, _afterPercents[i]);
                }
            }

            _openedFrame = Time.frameCount;
            Select(0);
            if (slotCabinet != null) slotCabinet.HeldByScreen = true;
            panel.SetActive(true);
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

        private void Show(Card card, RunReward reward, int level)
        {
            var symbol = (int)reward.Symbol;
            card.icon.sprite = symbol >= 0 && symbol < symbolSprites.Length ? symbolSprites[symbol] : null;
            card.icon.enabled = card.icon.sprite != null;
            var max = reward.Max > 0 ? reward.Max : level + 1;
            ShowPips(card.nowPips, level, level, max);
            ShowPips(card.afterPips, level, level + 1, max);
        }

        private static void ShowShare(TMP_Text text, int percent)
        {
            if (text == null) return;
            text.gameObject.SetActive(percent >= 0);
            if (percent >= 0) text.SetText("{0}%", (float)percent);
        }

        // 1..kept は取った段、kept+1..filled は選ぶと増える段、残りは空き。max を超える印は隠す。
        private void ShowPips(Image[] pips, int kept, int filled, int max)
        {
            if (pips == null) return;
            for (var i = 0; i < pips.Length; i++)
            {
                if (pips[i] == null) continue;
                pips[i].gameObject.SetActive(i < max);
                pips[i].color = i < kept ? filledPip : i < filled ? gainedPip : emptyPip;
            }
        }

        private void Select(int index)
        {
            Selected = Mathf.Clamp(index, 0, Mathf.Max(0, _choices.Count - 1));
            for (var i = 0; i < cards.Length; i++)
            {
                if (cards[i].frame != null) cards[i].frame.SetActive(i == Selected);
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
