using UnityEngine;
using UnityEngine.UI;

namespace UnitySlotTower.Battle
{
    /// <summary>
    /// 開閉式の札の列（spec 021 FR-004〜FR-006・D-08）。この部品（RectMask2D つき）の中で、札の列（Operation Bar）とその上のつまみ（所持金つき）を
    /// 縦に動かす。閉じると札の列は枠の下へ隠れ、つまみだけが戦闘の領域の下端に残る。ステージの始めは開いている（変更3 D-10）。
    /// 開閉はつまみのクリックだけ（近づけても、配置中に盤面へ出ても自動では動かない）。矢印は動く向き（閉じているとき上、開いているとき下）を指す。
    /// つまみは UI のレイキャストを受けるので、クリックは盤面の押下にならない（UnitPlacementInput が UI の上を除く）。動きは一時停止中も進む。
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class CardDrawer : MonoBehaviour
    {
        [Tooltip("札の列（Operation Bar）。閉じると下へ隠れる。")]
        [SerializeField] private RectTransform cards;

        [Tooltip("つまみ（所持金つき）。札の列の上の端に付いて一緒に動く。")]
        [SerializeField] private RectTransform tab;

        [Tooltip("つまみのボタン。押すと開閉する。")]
        [SerializeField] private Button tabButton;

        [Tooltip("つまみの矢印。閉じているとき上、開いているとき下を指す。")]
        [SerializeField] private TriangleGraphic arrow;

        [Tooltip("開閉にかかる秒数。")]
        [SerializeField, Min(0.01f)] private float slideSeconds = 0.18f;

        [Tooltip("ステージの始めに開いておくか（spec 021 変更3 D-10）。")]
        [SerializeField] private bool startOpen = true;

        [Tooltip("新しいステージに入るたびに startOpen の状態へ戻す。")]
        [SerializeField] private BattleController battle;

        private Vector2 _cardsOpen;
        private Vector2 _tabOpen;
        private float _open;
        private bool _target;

        /// <summary>開いた割合（0 で閉じきり、1 で開ききり）。</summary>
        public float OpenAmount => _open;

        /// <summary>開こうとしているか（動きの途中も含む）。</summary>
        public bool IsOpening => _target;

        /// <summary>開ききっているか。</summary>
        public bool IsOpen => _open >= 1f;

        /// <summary>札の列とつまみ（黄金の縁が避けて回り込む、spec 021 変更8）。</summary>
        public RectTransform CardsRect => cards;
        public RectTransform TabRect => tab;

        /// <summary>つまみのボタン（テスト用）。</summary>
        public Button TabButton => tabButton;

        /// <summary>閉じたときに札の列が下へ動く距離（札の列の高さ）。</summary>
        private float Travel => cards.rect.height;

        /// <summary>開いていれば閉じ、閉じていれば開く（つまみのクリック）。</summary>
        public void Toggle()
        {
            _target = !_target;
            PointArrow();
        }

        /// <summary>動きを飛ばして、すぐ開く・閉じる（ステージの始め・テスト用）。</summary>
        public void Snap(bool open)
        {
            _target = open;
            _open = open ? 1f : 0f;
            PointArrow();
            Place();
        }

        private void Awake()
        {
            _cardsOpen = cards.anchoredPosition;
            _tabOpen = tab.anchoredPosition;
        }

        private void OnEnable()
        {
            if (tabButton != null)
            {
                tabButton.onClick.AddListener(Toggle);
            }

            if (battle != null)
            {
                battle.NodeBegan += OnNodeBegan;
            }

            Snap(startOpen);
        }

        private void OnDisable()
        {
            if (tabButton != null)
            {
                tabButton.onClick.RemoveListener(Toggle);
            }

            if (battle != null)
            {
                battle.NodeBegan -= OnNodeBegan;
            }

            // 位置を開いた状態に戻しておく（Editor で止めたときにシーンの値と食い違わないように）。
            cards.anchoredPosition = _cardsOpen;
            tab.anchoredPosition = _tabOpen;
        }

        private void OnNodeBegan() => Snap(startOpen);

        private void Update()
        {
            var next = Mathf.MoveTowards(_open, _target ? 1f : 0f, Time.unscaledDeltaTime / slideSeconds);
            if (!Mathf.Approximately(next, _open))
            {
                _open = next;
                Place();
            }
        }

        private void PointArrow()
        {
            if (arrow != null)
            {
                arrow.Pointing = _target ? TriangleGraphic.Direction.Down : TriangleGraphic.Direction.Up;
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
    }
}
