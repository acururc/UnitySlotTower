using UnityEngine;
using UnityEngine.InputSystem;
using UnitySlotTower.Core.Battle;

namespace UnitySlotTower.Battle
{
    /// <summary>
    /// 開閉式の札の列（spec 021 FR-004〜FR-006）。この部品（RectMask2D つき）の中で、札の列（Operation Bar）とその上のつまみ（所持金つき）を
    /// 縦に動かす。閉じると札の列は枠の下へ隠れ、つまみだけが戦闘の領域の下端に残る。
    /// ポインターがつまみ（開いているときは札の列）とその上の余白に入ると開き、外に <see cref="closeDelay"/> 秒いると閉じる。
    /// 味方を置く場所・向きを選んでいる間は、ポインターが札の列の外ならすぐ閉じる（置き場所を隠さない）。動きは一時停止中も進む。
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class CardDrawer : MonoBehaviour
    {
        [SerializeField] private BattleController battle;

        [Tooltip("札の列（Operation Bar）。閉じると下へ隠れる。")]
        [SerializeField] private RectTransform cards;

        [Tooltip("つまみ（所持金つき）。札の列の上の端に付いて一緒に動く。")]
        [SerializeField] private RectTransform tab;

        [Tooltip("つまみ・札の列の上に足す、開く範囲の余白（基準解像度の px）。")]
        [SerializeField, Min(0f)] private float hoverMargin = 40f;

        [Tooltip("範囲の外に出てから閉じるまでの秒数。")]
        [SerializeField, Min(0f)] private float closeDelay = 0.25f;

        [Tooltip("開閉にかかる秒数。")]
        [SerializeField, Min(0.01f)] private float slideSeconds = 0.18f;

        private RectTransform _rect;
        private Canvas _canvas;
        private Vector2 _cardsOpen;
        private Vector2 _tabOpen;
        private float _open;
        private float _outside;
        private bool _target;
        private Vector2? _testPointer;
        private readonly Vector3[] _corners = new Vector3[4];

        /// <summary>開いた割合（0 で閉じきり、1 で開ききり）。</summary>
        public float OpenAmount => _open;

        /// <summary>開こうとしているか（動きの途中も含む）。</summary>
        public bool IsOpening => _target;

        /// <summary>開ききっているか。</summary>
        public bool IsOpen => _open >= 1f;

        /// <summary>閉じたときに札の列が下へ動く距離（札の列の高さ）。</summary>
        private float Travel => cards.rect.height;

        /// <summary>テストから、ポインターの位置（スクリーン座標）を差し替える。null で実機のポインターに戻す。</summary>
        public void SetPointerForTest(Vector2? screenPosition) => _testPointer = screenPosition;

        /// <summary>動きを飛ばして、すぐ開く・閉じる（ステージの始め・テスト用）。</summary>
        public void Snap(bool open)
        {
            _target = open;
            _open = open ? 1f : 0f;
            _outside = 0f;
            Place();
        }

        private void Awake()
        {
            _rect = (RectTransform)transform;
            _canvas = GetComponentInParent<Canvas>();
            _cardsOpen = cards.anchoredPosition;
            _tabOpen = tab.anchoredPosition;
            Snap(false);
        }

        private void OnDisable()
        {
            // 位置を開いた状態に戻しておく（Editor で止めたときにシーンの値と食い違わないように）。
            cards.anchoredPosition = _cardsOpen;
            tab.anchoredPosition = _tabOpen;
        }

        private void OnEnable() => Snap(false);

        private void Update()
        {
            var dt = Time.unscaledDeltaTime;
            var pointer = _testPointer ?? (Pointer.current != null ? Pointer.current.position.ReadValue() : (Vector2?)null);
            var inside = pointer.HasValue && InZone(pointer.Value, _open > 0f);
            var placing = battle != null && battle.Deployment != null && battle.Deployment.Phase != DeployPhase.Idle;

            if (inside)
            {
                _outside = 0f;
                _target = true;
            }
            else if (placing && pointer.HasValue)
            {
                // 置き場所を選んでいる: 札の列の外へ出たらすぐ閉じる（FR-006）。
                _outside = closeDelay;
                _target = false;
            }
            else
            {
                _outside += dt;
                if (_outside >= closeDelay)
                {
                    _target = false;
                }
            }

            var next = Mathf.MoveTowards(_open, _target ? 1f : 0f, dt / slideSeconds);
            if (!Mathf.Approximately(next, _open))
            {
                _open = next;
                Place();
            }
        }

        // 札の列とつまみを、開いた割合に合わせて縦に動かす（なめらかに出入りするよう緩める）。
        private void Place()
        {
            var t = _open * _open * (3f - 2f * _open);
            var offset = new Vector2(0f, -(1f - t) * Travel);
            cards.anchoredPosition = _cardsOpen + offset;
            tab.anchoredPosition = _tabOpen + offset;
        }

        // 開く範囲: 横はこの部品の幅、縦はこの部品の下端から、つまみの上端（開いているときは札の列も含めた上端）＋余白まで。
        private bool InZone(Vector2 screen, bool includeCards)
        {
            var camera = _canvas != null && _canvas.renderMode != RenderMode.ScreenSpaceOverlay ? _canvas.worldCamera : null;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_rect, screen, camera, out var local))
            {
                return false;
            }

            var rect = _rect.rect;
            if (local.x < rect.xMin || local.x > rect.xMax || local.y < rect.yMin)
            {
                return false;
            }

            var top = TopOf(tab) + hoverMargin;
            if (!includeCards)
            {
                // 閉じているときの、つまみの上端（つまみの今の位置で測る）。
                return local.y <= top;
            }

            return local.y <= Mathf.Max(top, TopOf(cards) + hoverMargin);
        }

        // 子の上端（この部品のローカル座標）。
        private float TopOf(RectTransform child)
        {
            child.GetWorldCorners(_corners);
            return _rect.InverseTransformPoint(_corners[1]).y;
        }
    }
}
