using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnitySlotTower.Core.Battle;
using UnitySlotTower.Flow;
using UnitySlotTower.Ui;

namespace UnitySlotTower.Battle
{
    /// <summary>
    /// ステージごとのリザルト（spec 040 FR-001）。お金・コイン・ライフの札3枚で、差し引き（ライフは残り）を大きく、
    /// 内訳（得た・使った・減った）を下の段に出す。上は8ステージの進み具合。盤面の窓のどこを押しても次へ進む。
    /// 出す時機は <see cref="BattleIntroView"/>（<see cref="BattleController.IsShowingVictory"/>）。部品は Setup（Stage Summary (spec 040)）が作る。
    /// </summary>
    public sealed class StageSummaryView : MonoBehaviour
    {
        [Serializable]
        private struct Entry
        {
            [Tooltip("差し引き（大きい数字）、得た、使った。")]
            public TMP_Text net;
            public TMP_Text gained;
            public TMP_Text spent;
        }

        [SerializeField] private GameObject panel;
        [SerializeField] private Button tap;
        [SerializeField] private StageTrack track;
        [SerializeField] private Entry money;
        [SerializeField] private Entry coins;
        [SerializeField] private TMP_Text lifeLeft;
        [SerializeField] private TMP_Text lifeLost;
        [SerializeField] private SegmentBar lifeBar;
        [Tooltip("左から順に出す札。")]
        [SerializeField] private CanvasGroup[] cards = Array.Empty<CanvasGroup>();
        [SerializeField] private CanvasGroup next;

        private static readonly Color Gain = new Color(0.427f, 1f, 0.541f);
        private static readonly Color Loss = new Color(1f, 0.42f, 0.37f);
        private static readonly Color Got = new Color(1f, 0.843f, 0.353f);
        private static readonly Color Zero = new Color(0.518f, 0.58f, 0.671f);
        private const float CardSeconds = 0.2f;
        private const float CardDelay = 0.08f;
        private const float CardDrop = 60f;
        private Vector2[] _places;
        private float _time;

        public bool IsOpen => panel.activeSelf;

        /// <summary>押すと次へ進む、窓全体の見えない板。</summary>
        public Button Tap => tap;

        public StageTrack Track => track;

        /// <summary>出ている数字（お金・コインは 差し引き・得た・使った、ライフは 残り・減った）。テストと確認用。</summary>
        public string Text =>
            $"{money.net.text} {money.gained.text} {money.spent.text} {coins.net.text} {coins.gained.text} {coins.spent.text} {lifeLeft.text} {lifeLost.text}";

        private void Awake()
        {
            _places = new Vector2[cards.Length];
            for (var i = 0; i < cards.Length; i++) _places[i] = ((RectTransform)cards[i].transform).anchoredPosition;
            panel.SetActive(false);
        }

        public void Show(BattleController battle, StageSummary summary)
        {
            Fill(money, "¥", summary.MoneyGained, summary.MoneySpent);
            Fill(coins, "", summary.CoinsGained, summary.CoinsSpent);
            lifeLeft.SetText("{0}", summary.Life);
            lifeLost.SetText("-{0}", summary.LifeLost);
            lifeLost.color = summary.LifeLost > 0 ? Loss : Zero;
            var full = Mathf.Max(1, battle.Config.Life);
            // 1でも残っていれば1本は灯す。
            lifeBar.Show(Mathf.Clamp(Mathf.CeilToInt((float)summary.Life * lifeBar.Count / full), 0, lifeBar.Count));
            _time = 0f;
            panel.SetActive(true);
            track.Show(battle, battle.StageNumber, 0, false);
            track.Pop(battle.StageNumber);
            Present();
        }

        public void Hide() => panel.SetActive(false);

        /// <summary>次へ進めるようになったら矢印を点滅させる。</summary>
        public void SetReady(bool ready) => next.alpha = ready ? 0.55f + 0.45f * Mathf.Cos(Time.unscaledTime * 6f) : 0f;

        private void Update()
        {
            if (!IsOpen) return;
            _time += Mathf.Min(Time.unscaledDeltaTime, 1f / 20f);
            Present();
        }

        // 札は左から順に、上から落ちてくる。
        private void Present()
        {
            for (var i = 0; i < cards.Length; i++)
            {
                var left = 1f - Mathf.Clamp01((_time - i * CardDelay) / CardSeconds);
                cards[i].alpha = 1f - left;
                ((RectTransform)cards[i].transform).anchoredPosition = _places[i] + Vector2.up * (CardDrop * left * left);
            }
        }

        private static void Fill(Entry entry, string unit, int gained, int spent)
        {
            var net = gained - spent;
            entry.net.text = net > 0 ? $"+{unit}{net}" : net < 0 ? $"-{unit}{-net}" : $"{unit}0";
            entry.net.color = net > 0 ? Gain : net < 0 ? Loss : Color.white;
            entry.gained.text = $"+{unit}{gained}";
            entry.gained.color = gained > 0 ? Got : Zero;
            entry.spent.text = $"-{unit}{spent}";
            entry.spent.color = spent > 0 ? Loss : Zero;
        }
    }
}
