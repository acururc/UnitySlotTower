using UnityEngine;

namespace UnitySlotTower.Battle
{
    /// <summary>
    /// 左上の発動中のスロットスキルの欄（spec 021 FR-002・FR-009）。発動中の部品だけを、発動した順に左から詰めて並べる。
    /// 発動していない部品は濃さ0で「次に入る場所」に置く（揃いの演出がそこへ飛べるように）。
    /// 部品の横の位置と濃さはこのコードが動かすので、部品の <c>TextModeLayout</c> に Rect を持たせない。
    /// 部品は左端を基準（pivot.x = 0）に、欄の左端からの anchoredPosition.x で置く。
    /// </summary>
    public sealed class SlotSkillTray : MonoBehaviour
    {
        /// <summary>部品の順（<see cref="OperationBarStatus"/> が使う番号）。</summary>
        public const int Attack = 0;
        public const int Money = 1;
        public const int Stop = 2;
        public const int Poison = 3;
        public const int Count = 4;

        [Tooltip("攻撃力倍率・お金の倍率・停止・毒の順。それぞれ CanvasGroup を持つ。")]
        [SerializeField] private CanvasGroup[] items = new CanvasGroup[Count];

        [SerializeField, Min(0f)] private float spacing = 12f;

        [Tooltip("出入りの秒数（一時停止中も動く）。")]
        [SerializeField, Min(0.01f)] private float popSeconds = 0.15f;

        [Tooltip("並びが変わったときに横へ動く速さ（1秒あたりの割合）。")]
        [SerializeField, Min(1f)] private float slideSpeed = 14f;

        private readonly bool[] _active = new bool[Count];
        private readonly float[] _shown = new float[Count];
        private readonly int[] _order = new int[Count];
        private readonly float[] _targetX = new float[Count];
        private int _activeCount;
        private bool _placed;

        /// <summary>発動中として並んでいる数。</summary>
        public int ActiveCount => _activeCount;

        /// <summary>部品が発動中か。</summary>
        public bool IsActive(int index) => _active[index];

        /// <summary>部品の見えている割合（0 で隠れている、1 で出きった）。</summary>
        public float Shown(int index) => _shown[index];

        /// <summary>部品の並びの位置（0 が左端）。発動していない部品は次に入る場所（＝発動中の数）。</summary>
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

        /// <summary>部品の発動中・終了を伝える。発動した順に右へ並ぶ。</summary>
        public void SetActive(int index, bool active)
        {
            if (_active[index] == active)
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
                if (items[i] != null)
                {
                    items[i].alpha = 0f;
                }
            }

            Layout();
            Place(1f);
        }

        // 各部品の行き先の x を決める。発動していない部品は、発動中の部品の右隣（次に入る場所）。
        private void Layout()
        {
            var x = 0f;
            for (var i = 0; i < _activeCount; i++)
            {
                var index = _order[i];
                _targetX[index] = x;
                x += Width(index) + spacing;
            }

            for (var i = 0; i < Count; i++)
            {
                if (!_active[i])
                {
                    _targetX[i] = x;
                }
            }
        }

        private float Width(int index) => items[index] != null ? ((RectTransform)items[index].transform).rect.width : 0f;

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
                var item = items[i];
                if (item == null)
                {
                    continue;
                }

                var rect = (RectTransform)item.transform;
                var position = rect.anchoredPosition;
                // 隠れている部品はすぐ次の場所へ移す（飛んでくる演出の行き先になる）。
                position.x = _shown[i] <= 0f ? _targetX[i] : Mathf.Lerp(position.x, _targetX[i], follow);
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
