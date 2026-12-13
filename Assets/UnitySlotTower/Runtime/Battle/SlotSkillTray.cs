using UnityEngine;

namespace UnitySlotTower.Battle
{
    /// <summary>
    /// 左上の発動中のスロットスキルの欄（spec 021 FR-002・FR-009）。発動中の部品だけを、発動した順に上から詰めて縦に並べる（変更3 D-09）。
    /// 発動していない部品は濃さ0で「次に入る場所」に置く（揃いの演出がそこへ飛べるように）。
    /// 部品の縦の位置と濃さはこのコードが動かすので、部品の <c>TextModeLayout</c> に Rect を持たせない。
    /// 部品は上端を基準（pivot.y = 1、欄の上端に anchor）に、欄の上端からの anchoredPosition.y（下へ負）で置く。
    /// </summary>
    public sealed class SlotSkillTray : MonoBehaviour
    {
        /// <summary>部品の順（<see cref="OperationBarStatus"/> が使う番号）。</summary>
        public const int Attack = 0;
        public const int Money = 1;
        public const int Stop = 2;
        public const int Poison = 3;
        public const int Speed = 4;
        public const int Count = 5;

        [Tooltip("攻撃力倍率・お金の倍率・停止・毒・攻撃速度（spec 023）の順。それぞれ CanvasGroup を持つ。")]
        [SerializeField] private CanvasGroup[] items = new CanvasGroup[Count];

        [Tooltip("部品の間隔。部品の枠はアイコンより縦に長いので、負にして枠の余白を詰めてよい。")]
        [SerializeField] private float spacing = 12f;

        [Tooltip("出入りの秒数（一時停止中も動く）。")]
        [SerializeField, Min(0.01f)] private float popSeconds = 0.15f;

        [Tooltip("並びが変わったときに縦へ動く速さ（1秒あたりの割合）。")]
        [SerializeField, Min(1f)] private float slideSpeed = 14f;

        private readonly bool[] _active = new bool[Count];
        private readonly float[] _shown = new float[Count];
        private readonly int[] _order = new int[Count];
        private readonly float[] _targetY = new float[Count];
        private int _activeCount;
        private bool _placed;

        /// <summary>発動中として並んでいる数。</summary>
        public int ActiveCount => _activeCount;

        /// <summary>部品が発動中か。</summary>
        public bool IsActive(int index) => _active[index];

        /// <summary>部品がこの欄に並ぶか（お金の倍率は所持金の隣に出すので欄に持たない、spec 021 変更10）。</summary>
        public bool Holds(int index) => Item(index) != null;

        // 古いシーンの配列は短いことがある（spec 023 で攻撃速度を足す前）。
        private CanvasGroup Item(int index) => index < items.Length ? items[index] : null;

        /// <summary>部品の見えている割合（0 で隠れている、1 で出きった）。</summary>
        public float Shown(int index) => _shown[index];

        /// <summary>部品の並びの位置（0 が上端）。発動していない部品は次に入る場所（＝発動中の数）。</summary>
        public int SlotOf(int index)
        {
            for (var i = 0; i < _activeCount; i++)
            {
                if (_order[i] == index)
                {
                    return i;
                }
            }

            return _activeCount;
        }

        /// <summary>部品の発動中・終了を伝える。発動した順に下へ並ぶ。</summary>
        public void SetActive(int index, bool active)
        {
            if (_active[index] == active || !Holds(index))
            {
                return;
            }

            _active[index] = active;
            if (active)
            {
                _order[_activeCount++] = index;
            }
            else
            {
                var at = SlotOf(index);
                for (var i = at; i < _activeCount - 1; i++)
                {
                    _order[i] = _order[i + 1];
                }

                _activeCount--;
            }

            Layout();
        }

        private void Awake()
        {
            for (var i = 0; i < Count; i++)
            {
                if (Item(i) != null)
                {
                    Item(i).alpha = 0f;
                }
            }

            Layout();
            Place(1f);
        }

        // 各部品の行き先の y を決める。発動していない部品は、発動中の部品の下（次に入る場所）。
        private void Layout()
        {
            var y = 0f;
            for (var i = 0; i < _activeCount; i++)
            {
                var index = _order[i];
                _targetY[index] = -y;
                y += Height(index) + spacing;
            }

            for (var i = 0; i < Count; i++)
            {
                if (!_active[i])
                {
                    _targetY[i] = -y;
                }
            }
        }

        private float Height(int index) => Item(index) != null ? ((RectTransform)Item(index).transform).rect.height : 0f;

        private void LateUpdate()
        {
            var dt = Time.unscaledDeltaTime;
            for (var i = 0; i < Count; i++)
            {
                var target = _active[i] ? 1f : 0f;
                _shown[i] = Mathf.MoveTowards(_shown[i], target, dt / popSeconds);
            }

            Place(_placed ? 1f - Mathf.Exp(-slideSpeed * dt) : 1f);
            _placed = true;
        }

        private void Place(float follow)
        {
            for (var i = 0; i < Count; i++)
            {
                var item = Item(i);
                if (item == null)
                {
                    continue;
                }

                var rect = (RectTransform)item.transform;
                var position = rect.anchoredPosition;
                // 隠れている部品はすぐ次の場所へ移す（飛んでくる演出の行き先になる）。
                position.y = _shown[i] <= 0f ? _targetY[i] : Mathf.Lerp(position.y, _targetY[i], follow);
                if (rect.anchoredPosition != position)
                {
                    rect.anchoredPosition = position;
                }

                if (!Mathf.Approximately(item.alpha, _shown[i]))
                {
                    item.alpha = _shown[i];
                }

                // 大きさには触らない（揃いの演出 SlotAlignEffect・CoinFountainEffect が行き先を弾ませるため）。出入りは濃さだけ。
            }
        }
    }
}
