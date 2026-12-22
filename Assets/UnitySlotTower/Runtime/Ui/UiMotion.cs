using UnityEngine;

namespace UnitySlotTower.Ui
{
    /// <summary>
    /// 画面の印の動き（spec 029）: 出たときに大きさを弾ませて止め、その後は回る・ゆっくり脈打つ。
    /// 実時間で動く（倍速・一時停止に関係しない）。どれも 0 なら動かない。
    /// </summary>
    public sealed class UiMotion : MonoBehaviour
    {
        [Tooltip("出てから止まるまでの秒数と、出た瞬間の大きさ。")]
        [SerializeField] private float popSeconds;
        [SerializeField] private float popFrom = 1f;
        [SerializeField] private float degreesPerSecond;
        [Tooltip("大きさの脈の幅と1周の秒数。")]
        [SerializeField] private float pulseAmount;
        [SerializeField] private float pulseSeconds = 2.4f;

        private float _time;

        public void Configure(float seconds, float from, float spin, float pulse, float pulsePeriod = 2.4f)
        {
            popSeconds = seconds;
            popFrom = from;
            degreesPerSecond = spin;
            pulseAmount = pulse;
            pulseSeconds = pulsePeriod;
        }

        private void OnEnable()
        {
            _time = 0f;
            transform.localRotation = Quaternion.identity;
            Apply();
        }

        private void Update()
        {
            // 重いフレームの後に動きが飛ばないよう、1フレームに進める時間を抑える。
            var delta = Mathf.Min(Time.unscaledDeltaTime, 1f / 20f);
            _time += delta;
            if (degreesPerSecond != 0f) transform.Rotate(0f, 0f, degreesPerSecond * delta);
            Apply();
        }

        private void Apply()
        {
            var scale = popSeconds > 0f ? Mathf.LerpUnclamped(popFrom, 1f, EaseOutBack(Mathf.Clamp01(_time / popSeconds))) : 1f;
            var since = _time - popSeconds;
            if (pulseAmount > 0f && since > 0f) scale += pulseAmount * Mathf.Sin(since / Mathf.Max(0.1f, pulseSeconds) * Mathf.PI * 2f);
            transform.localScale = new Vector3(scale, scale, 1f);
        }

        // 行き過ぎて戻る。
        private static float EaseOutBack(float t)
        {
            const float back = 1.70158f;
            var u = t - 1f;
            return 1f + (back + 1f) * u * u * u + back * u * u;
        }
    }
}
