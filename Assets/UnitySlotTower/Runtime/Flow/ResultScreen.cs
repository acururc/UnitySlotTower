using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.Serialization;
using UnityEngine.UI;
using UnitySlotTower.Battle;
using UnitySlotTower.Core.Battle;
using UnitySlotTower.Core.Ui;
using UnitySlotTower.Slot;

namespace UnitySlotTower.Flow
{
    /// <summary>
    /// Game シーンのリザルト（T402、FR-005、plan 4章）。最終ウェーブを終える（クリア）かライフが0になる（ゲームオーバー）と開き、
    /// 結果の絵、到達したステージの目盛り、所持金、コインを1行ずつ出す（spec 029、spec 032 FR-004）。ボタンは左右に2つで、右は ◀（タイトルへ戻る）。左はゲームオーバーなら
    /// ▶＋旗（負けたステージの始めからやり直す: spec 010）、クリアなら ▶（Game を読み込み直してステージ1から: AC-004）。
    /// マウスはクリック、キーボードは左右で選んで Enter。
    /// </summary>
    public sealed class ResultScreen : MonoBehaviour
    {
        private const string ActionMap = "SlotTower";

        [SerializeField] private InputActionAsset inputActions;
        [SerializeField] private BattleController battle;
        [Tooltip("ステージのやり直しに使う（spec 010）。")]
        [SerializeField] private RunController run;
        [Tooltip("回転中はやり直しを受け付けない（止まった後の効果が新しいステージに入らないように）。")]
        [SerializeField] private SlotCabinet slotCabinet;
        [Tooltip("開いているあいだだけ表示する画面全体（背景で下の操作を遮る）。")]
        [SerializeField] private GameObject panel;
        [SerializeField] private GameObject clearIcon;
        [SerializeField] private GameObject gameOverIcon;
        [Tooltip("到達したステージを示す丸の列（spec 029 FR-006）。")]
        [SerializeField] private StageTrack stageTrack;
        [Tooltip("筐体の光。クリアは金、ゲームオーバーは弱い白にする（spec 029 FR-005）。")]
        [SerializeField] private SlotCabinetLights lights;
        [Tooltip("クリアでトロフィーが止まるときの閃光（spec 029）。")]
        [SerializeField] private Image clearFlash;
        [Tooltip("所持金（T402 の版では所持コインの欄だった。中身は当時から所持金の財布）。")]
        [FormerlySerializedAs("coinsText")]
        [SerializeField] private TMP_Text moneyText;
        [Tooltip("筐体のコイン。")]
        [SerializeField] private TMP_Text slotCoinsText;
        [Tooltip("ゲームオーバーで出す、負けたステージの始めからやり直すボタン（spec 010）。")]
        [SerializeField] private Button stageRetryButton;
        [SerializeField] private GameObject stageRetryFrame;
        [Tooltip("クリアで出す、ステージ1から遊び直すボタン。")]
        [SerializeField] private Button retryButton;
        [SerializeField] private Button titleButton;
        [Tooltip("キーボードで選んでいるボタンの枠（retry, title の順）。")]
        [SerializeField] private GameObject[] selectionFrames = new GameObject[2];

        private InputAction _cursor;
        private InputAction _confirm;
        private Vector2 _lastCursorValue;
        private int _selected;
        private int _openedFrame = -1;
        private bool _showsStageRetry;

        [Tooltip("所持金とコインの行（1行ずつ出す、spec 032 FR-004）。")]
        [SerializeField] private CanvasGroup moneyRow;
        [SerializeField] private CanvasGroup coinsRow;

        // 見せ方（秒）: クリアはトロフィー → 目盛りが左から灯る、ゲームオーバーはすぐ目盛り。そのあと所持金、コインの順に
        // 1行ずつ出して数え上げる。ボタンは初めから押せる。
        private const float TrackFrom = 0.4f;
        private const float TrackTo = 1f;
        private const float CountSeconds = 0.5f;
        private const float RowSeconds = 0.15f;
        private const float PopSeconds = 0.18f;
        private const float FlashFrom = 0.22f;
        private const float FlashSeconds = 0.45f;
        private float _time;
        private int _litStages;
        private long _money;
        private long _coins;
        private float _countFrom;

        private static readonly Color ClearLight = new Color(1f, 0.72f, 0.18f);
        private static readonly Color GameOverLight = new Color(0.55f, 0.6f, 0.7f);

        /// <summary>開いているか。</summary>
        public bool IsOpen => panel.activeSelf;

        public StageTrack Track => stageTrack;

        /// <summary>目盛りと数字を見せている途中か。</summary>
        public bool IsPresenting { get; private set; }

        /// <summary>開いた結果がクリアか（開いていないときは false）。</summary>
        public bool IsClear { get; private set; }

        public Button StageRetryButton => stageRetryButton;
        public Button RetryButton => retryButton;
        public Button TitleButton => titleButton;

        /// <summary>
        /// キーボードで選んでいるボタン。0: 左（ゲームオーバーはやり直し、クリアはステージ1から）、1: タイトル。
        /// </summary>
        public int Selected => _selected;

        private void Awake()
        {
            var map = inputActions.FindActionMap(ActionMap, true);
            _cursor = map.FindAction("Cursor", true);
            _confirm = map.FindAction("Confirm", true);
            if (stageRetryButton != null) stageRetryButton.onClick.AddListener(RetryStage);
            retryButton.onClick.AddListener(Retry);
            titleButton.onClick.AddListener(BackToTitle);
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

        private void Update()
        {
            if (IsPresenting) Present();
            var current = battle.Run;
            if (IsOpen || current == null || !battle.IsFinished)
            {
                return;
            }

            Open(current);
        }

        private void Open(BattleNodeRun current) => Show(current, current.IsRunCleared);

        private void Show(BattleNodeRun current, bool cleared)
        {
            IsClear = cleared;
            clearIcon.SetActive(IsClear);
            gameOverIcon.SetActive(!IsClear);
            // 到達したステージ・所持金・コイン（T350d、spec 002 FR-101）。
            var state = current.State;
            _money = state.Money.Coins;
            _coins = state.Coins.Coins;
            _countFrom = IsClear ? TrackTo : 0.35f;
            LayOutButtons(!IsClear && stageRetryButton != null && run != null);
            _openedFrame = Time.frameCount;
            Select(0);
            panel.SetActive(true);
            var stage = battle.StageNumber;
            stageTrack.Show(battle, IsClear ? 0 : stage - 1, IsClear ? 0 : stage, !IsClear);
            IsPresenting = true;
            _time = 0f;
            _litStages = 0;
            Present();
            if (lights == null) return;
            if (IsClear) lights.SetMood(ClearLight, 1f, 1f);
            else lights.SetMood(GameOverLight, 0.35f, 0f);
        }

        private void Present()
        {
            _time += Mathf.Min(Time.unscaledDeltaTime, 1f / 20f);
            if (IsClear) PresentClear();
            Count(moneyText, moneyRow, NumericText.YenFormat, _money, _countFrom);
            Count(slotCoinsText, coinsRow, "{0}", _coins, _countFrom + CountSeconds);
            if (_time >= _countFrom + CountSeconds * 2f + PopSeconds) IsPresenting = false;
        }

        private void PresentClear()
        {
            var flash = Mathf.Clamp01((_time - FlashFrom) / FlashSeconds);
            var color = clearFlash.color;
            color.a = _time < FlashFrom ? 0f : (1f - flash) * (1f - flash);
            clearFlash.color = color;

            var count = battle.StageCount;
            var lit = Mathf.Clamp(Mathf.FloorToInt((_time - TrackFrom) / (TrackTo - TrackFrom) * (count - 1)) + 1, 0, count);
            if (_time < TrackFrom) lit = 0;
            if (lit != _litStages)
            {
                stageTrack.Show(battle, lit, 0, false);
                for (var number = _litStages + 1; number <= lit; number++) stageTrack.Pop(number);
                _litStages = lit;
            }

        }

        // from 秒から行を左から滑らせて出し、数え上げる。数え終わったら数字を一度弾ませる。
        private void Count(TMP_Text label, CanvasGroup row, string format, long value, float from)
        {
            var shown = Mathf.Clamp01((_time - from) / RowSeconds);
            if (row != null)
            {
                row.alpha = shown;
                ((RectTransform)row.transform).anchoredPosition = new Vector2((1f - shown) * (1f - shown) * -80f, 0f);
            }

            var counted = Mathf.Clamp01((_time - from) / CountSeconds);
            label.SetText(format, Mathf.Floor(value * (1f - (1f - counted) * (1f - counted))));
            var pop = Mathf.Clamp01((_time - from - CountSeconds) / PopSeconds);
            label.rectTransform.localScale = Vector3.one * (counted < 1f ? 1f : Mathf.Lerp(1.12f, 1f, pop));
        }

        // 左のボタン: ゲームオーバーはやり直し、クリアはステージ1から（spec 010 FR-202・FR-204）。2つは同じ位置にある。
        private void LayOutButtons(bool showStageRetry)
        {
            _showsStageRetry = showStageRetry;
            if (stageRetryButton != null) stageRetryButton.gameObject.SetActive(showStageRetry);
            retryButton.gameObject.SetActive(!showStageRetry);
        }

        /// <summary>
        /// 負けたステージの始めからやり直す（spec 010 FR-201）。スロットの回転中は何もしない。
        /// ゲームオーバーのリザルトが開いているときだけ受け付ける。
        /// </summary>
        public void RetryStage()
        {
            if (!IsOpen || !_showsStageRetry || (slotCabinet != null && slotCabinet.IsSpinning))
            {
                return;
            }

            panel.SetActive(false);
            if (lights != null) lights.ClearMood();
            run.RetryStage();
        }

        /// <summary>Game シーンを読み込み直して、ステージ1から始め直す。</summary>
        public void Retry() => SceneManager.LoadScene(GameSession.GameScene);

        public void BackToTitle() => SceneManager.LoadScene(GameSession.TitleScene);

        private void Select(int index)
        {
            _selected = index;
            if (stageRetryFrame != null) stageRetryFrame.SetActive(index == 0);
            for (var i = 0; i < selectionFrames.Length; i++)
            {
                selectionFrames[i].SetActive(i == index);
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
                Select(Mathf.Clamp(_selected + dx, 0, 1));
            }
        }

        // 開いたフレームの Enter（戦闘側の操作の続き）では決めない。
        private void OnConfirmAction(InputAction.CallbackContext context)
        {
            if (!IsOpen || Time.frameCount == _openedFrame)
            {
                return;
            }

            if (_selected == 1)
            {
                BackToTitle();
            }
            else if (_showsStageRetry)
            {
                RetryStage();
            }
            else
            {
                Retry();
            }
        }
    }
}
