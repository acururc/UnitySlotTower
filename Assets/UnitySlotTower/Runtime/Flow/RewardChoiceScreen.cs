using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnitySlotTower.Core.Run;
using UnitySlotTower.Slot;
using UnitySlotTower.Ui;

namespace UnitySlotTower.Flow
{
    /// <summary>
    /// ステージクリアの報酬の3択（spec 019 FR-301・FR-304）。札はアイコン（色の丸・上下の矢印・数）で区別し、
    /// 日本語モードでは文言も出す。クリックか、左右と Enter で選ぶ。見た目は仮（デザイナーに任せる）。
    /// </summary>
    public sealed class RewardChoiceScreen : MonoBehaviour
    {
        private const string ActionMap = "SlotTower";

        [Serializable]
        public sealed class Card
        {
            public Button button;
            public Image icon;
            public Graphic arrow;
            public TMP_Text amount;
            public TextModeLabel label;
            public GameObject frame;
        }

        [SerializeField] private InputActionAsset inputActions;
        [Tooltip("開いている間はレバーを受け付けない。")]
        [SerializeField] private SlotCabinet slotCabinet;
        [SerializeField] private GameObject panel;
        [SerializeField] private Card[] cards = new Card[3];

        [Tooltip("図柄の色（SlotSymbol の並び: 赤7・青7・緑7・黄7・バー・コイン）。")]
        [SerializeField] private Color[] symbolColors =
        {
            new Color(0.9f, 0.2f, 0.2f), new Color(0.25f, 0.5f, 0.95f), new Color(0.3f, 0.8f, 0.35f),
            new Color(0.95f, 0.85f, 0.2f), new Color(0.75f, 0.75f, 0.8f), new Color(0.98f, 0.8f, 0.2f),
        };

        [Tooltip("職の色（tank・sword・archer・buffer の順、操作バーの札と同じ）。")]
        [SerializeField] private Color[] unitColors =
        {
            new Color(0.45f, 0.55f, 0.75f), new Color(0.85f, 0.3f, 0.25f), new Color(0.35f, 0.75f, 0.35f),
            new Color(0.95f, 0.75f, 0.85f),
        };

        private static readonly string[] UnitIds = { "tank", "sword", "archer", "buffer" };

        private readonly List<RunReward> _choices = new List<RunReward>(3);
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

        /// <summary>報酬を出す。選ばれたら閉じて <paramref name="onChosen"/> を1回呼ぶ。</summary>
        public void Open(IReadOnlyList<RunReward> choices, Action<RunReward> onChosen)
        {
            if (choices == null || choices.Count == 0)
            {
                throw new ArgumentException("報酬がない", nameof(choices));
            }

            _choices.Clear();
            for (var i = 0; i < choices.Count && i < cards.Length; i++)
            {
                _choices.Add(choices[i]);
            }

            _onChosen = onChosen;
            for (var i = 0; i < cards.Length; i++)
            {
                var shown = i < _choices.Count;
                cards[i].button.gameObject.SetActive(shown);
                if (shown)
                {
                    Show(cards[i], _choices[i]);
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

        private void Show(Card card, RunReward reward)
        {
            card.icon.color = IconColor(reward);
            var up = reward.Kind == RunRewardKind.Symbol || reward.Kind == RunRewardKind.Upgrade;
            var down = reward.Kind == RunRewardKind.Cooldown;
            card.arrow.gameObject.SetActive(up || down);
            // 三角は ▶ が基準。90 度で上、-90 度で下。
            card.arrow.rectTransform.localEulerAngles = new Vector3(0f, 0f, down ? -90f : 90f);
            var value = (float)reward.DisplayValue;
            switch (reward.Kind)
            {
                case RunRewardKind.Symbol:
                    card.amount.SetText("+{0}%", value);
                    break;
                case RunRewardKind.Cooldown:
                    card.amount.SetText("-{0}%", value);
                    break;
                case RunRewardKind.Money:
                    card.amount.SetText("+¥{0}", value);
                    break;
                default:
                    card.amount.SetText("+{0}", value);
                    break;
            }

            if (card.label != null)
            {
                card.label.SetFormat(reward.TextId, reward.DisplayValue);
            }
        }

        private Color IconColor(RunReward reward)
        {
            switch (reward.Kind)
            {
                case RunRewardKind.Symbol:
                    return symbolColors[(int)reward.Symbol % symbolColors.Length];
                case RunRewardKind.Coins:
                    return UiStyle.Coin;
                case RunRewardKind.Money:
                    return UiStyle.Yen;
                default:
                    var index = Array.IndexOf(UnitIds, reward.Target);
                    return index >= 0 && index < unitColors.Length ? unitColors[index] : Color.white;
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
