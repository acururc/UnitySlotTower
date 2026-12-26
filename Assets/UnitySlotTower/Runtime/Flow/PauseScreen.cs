using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnitySlotTower.Battle;

namespace UnitySlotTower.Flow
{
    /// <summary>
    /// 一時停止中の画面（spec 026）。暗幕と板を、一時停止中でヘルプも「タイトルへ」の確認も開いていないときだけ出す。
    /// 板には再開ボタンと、子として移したヘルプ・ホームのボタンと音量がある（それぞれの出し分けは元のスクリプト）。
    /// キーボードは上下左右で選び Enter で押す（再開 → 下の段にヘルプ・やり直し・ホーム）。音量はマウスだけ。
    /// </summary>
    public sealed class PauseScreen : MonoBehaviour
    {
        private const string ActionMap = "SlotTower";

        [SerializeField] private InputActionAsset inputActions;
        [SerializeField] private BattleController battle;
        [SerializeField] private HelpScreen help;
        [SerializeField] private QuitToTitle quit;
        [SerializeField] private RunController run;
        [SerializeField] private GameObject panel;
        [SerializeField] private Button resumeButton;
        [Tooltip("いまのステージを始めからやり直す。")]
        [SerializeField] private Button retryButton;
        [Tooltip("キーボードで選んでいるボタンの明るく光る枠（再開・ヘルプ・やり直し・ホームの順）。")]
        [SerializeField] private GameObject[] frames = new GameObject[4];

        private InputAction _cursor;
        private InputAction _confirm;
        private Vector2 _lastCursorValue;
        private int _shownFrame = -1;

        /// <summary>板が出ているか。</summary>
        public bool IsShown => panel != null && panel.activeSelf;

        public Button ResumeButton => resumeButton;

        public Button RetryButton => retryButton;

        /// <summary>キーボードで選んでいるボタン（0 再開・1 ヘルプ・2 やり直し・3 ホーム）。</summary>
        public int Selected { get; private set; }

        private void Awake()
        {
            var map = inputActions.FindActionMap(ActionMap, true);
            _cursor = map.FindAction("Cursor", true);
            _confirm = map.FindAction("Confirm", true);
            panel.SetActive(false);
        }

        private void OnEnable()
        {
            resumeButton.onClick.AddListener(Resume);
            retryButton.onClick.AddListener(Retry);
            _cursor.performed += OnCursorAction;
            _cursor.canceled += OnCursorAction;
            _confirm.performed += OnConfirmAction;
            _cursor.actionMap.Enable();
        }

        private void OnDisable()
        {
            resumeButton.onClick.RemoveListener(Resume);
            retryButton.onClick.RemoveListener(Retry);
            _cursor.performed -= OnCursorAction;
            _cursor.canceled -= OnCursorAction;
            _confirm.performed -= OnConfirmAction;
        }

        private void Update()
        {
            var show = battle.IsPaused && (help == null || !help.IsOpen) && (quit == null || !quit.IsConfirmOpen);
            if (panel.activeSelf == show) return;

            panel.SetActive(show);
            if (show)
            {
                _shownFrame = Time.frameCount;
                Select(0);
            }
        }

        private void Resume()
        {
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            battle.SetPaused(false);
        }

        private void Retry()
        {
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            run.RestartFromPause();
        }

        private void Select(int index)
        {
            Selected = Mathf.Clamp(index, 0, 3);
            for (var i = 0; i < frames.Length; i++)
            {
                if (frames[i] != null) frames[i].SetActive(i == Selected);
            }
        }

        private Button ButtonAt(int index) => index switch
        {
            0 => resumeButton,
            1 => help != null ? help.OpenButton : null,
            2 => retryButton,
            _ => quit != null ? quit.HomeButton : null,
        };

        private void OnCursorAction(InputAction.CallbackContext context)
        {
            // 押し続けで繰り返さず、新しく押された向きだけ1回動かす。
            var value = context.ReadValue<Vector2>();
            var dx = value.x != 0f && _lastCursorValue.x == 0f ? (int)Mathf.Sign(value.x) : 0;
            var dy = value.y != 0f && _lastCursorValue.y == 0f ? (int)Mathf.Sign(value.y) : 0;
            _lastCursorValue = value;
            if (!IsShown) return;

            if (dy < 0 && Selected == 0) Select(1);
            else if (dy > 0 && Selected != 0) Select(0);
            else if (dx != 0 && Selected != 0) Select(Mathf.Clamp(Selected + dx, 1, 3));
        }

        // 板が出たフレームの Enter では押さない。
        private void OnConfirmAction(InputAction.CallbackContext context)
        {
            if (!IsShown || Time.frameCount == _shownFrame) return;

            var button = ButtonAt(Selected);
            if (button != null && button.isActiveAndEnabled) button.onClick.Invoke();
        }
    }
}
