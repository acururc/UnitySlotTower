using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace UnitySlotTower.Flow
{
    /// <summary>
    /// タイトルのクレジット画面（spec 036）。「i」で開き、× か UI の Cancel（Esc）で閉じる。
    /// 開いている間は暗幕がクリックを受け、選択は × だけにあるので、後ろの ▶・音量・隠しボタンは動かない。
    /// </summary>
    public sealed class CreditsScreen : MonoBehaviour
    {
        [SerializeField] private Button openButton;
        [SerializeField] private Button closeButton;
        [SerializeField] private GameObject panel;
        [Tooltip("キーボードで選んでいるときの明るい縁（「i」と ×）。")]
        [SerializeField] private GameObject openFrame;
        [SerializeField] private GameObject closeFrame;

        private InputAction _cancel;

        public Button OpenButton => openButton;

        public Button CloseButton => closeButton;

        public GameObject Panel => panel;

        public bool IsOpen => panel.activeSelf;

        private void Awake() => panel.SetActive(false);

        private void OnEnable()
        {
            openButton.onClick.AddListener(Open);
            closeButton.onClick.AddListener(Close);
        }

        private void Start()
        {
            var eventSystem = EventSystem.current;
            if (eventSystem == null || !eventSystem.TryGetComponent<InputSystemUIInputModule>(out var module) || module.cancel == null) return;

            _cancel = module.cancel.action;
            _cancel.performed += OnCancel;
        }

        private void OnDisable()
        {
            openButton.onClick.RemoveListener(Open);
            closeButton.onClick.RemoveListener(Close);
        }

        private void OnDestroy()
        {
            if (_cancel != null) _cancel.performed -= OnCancel;
        }

        private void Update()
        {
            var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            Show(openFrame, selected == openButton.gameObject);
            Show(closeFrame, selected == closeButton.gameObject);
        }

        private void Open()
        {
            panel.SetActive(true);
            openButton.gameObject.SetActive(false); // 板の端から半分のぞくので隠す
            Select(closeButton);
        }

        private void Close()
        {
            if (!IsOpen) return;

            panel.SetActive(false);
            openButton.gameObject.SetActive(true);
            Select(openButton);
        }

        private void OnCancel(InputAction.CallbackContext context) => Close();

        private static void Select(Button button)
        {
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(button.gameObject);
        }

        private static void Show(GameObject frame, bool show)
        {
            if (frame.activeSelf != show) frame.SetActive(show);
        }
    }
}
