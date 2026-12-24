using UnityEngine;
using UnityEngine.UI;
using UnitySlotTower.Battle;
using UnitySlotTower.Ui;

namespace UnitySlotTower.Flow
{
    /// <summary>
    /// ステージの進み具合を斜めの目盛りの列で示す（spec 029 FR-003・FR-006、形は spec 032 FR-004）。終えたステージは金、
    /// いまのステージは水色（ボス・負けたステージは赤）、まだのステージは暗い目盛り。ボスのステージは高い目盛りに王冠。
    /// </summary>
    public sealed class StageTrack : MonoBehaviour
    {
        public static readonly Color ClearedColor = new Color(1f, 0.79f, 0.21f);
        public static readonly Color CurrentColor = new Color(0.373f, 0.816f, 1f);
        public static readonly Color DangerColor = new Color(0.9f, 0.2f, 0.18f);
        private static readonly Color EmptyFill = new Color(0.04f, 0.055f, 0.08f, 1f);
        private static readonly Color EmptyLine = new Color(0.36f, 0.4f, 0.47f, 1f);
        private static readonly Color DarkMark = new Color(0.2f, 0.11f, 0.01f, 1f);

        [SerializeField] private Sprite crown;

        private const float SmallHeight = 0.62f;
        private const float BossHeight = 0.9f;
        private const float SegmentWidth = 0.86f;
        private const float SegmentLean = 0.24f;
        private static readonly Color ClearedShade = new Color(0.9f, 0.68f, 0.25f, 1f);

        private NeonFrame[] _dots = System.Array.Empty<NeonFrame>();
        private Image[] _crowns;

        public int Count => _dots.Length;
        public int Cleared { get; private set; }

        /// <summary>いまの（負けた）ステージの番号。ないときは 0。</summary>
        public int Current { get; private set; }

        public bool IsDanger { get; private set; }

        /// <summary>ステージ number（1〜）の目盛りの色。</summary>
        public Color DotColor(int number) => _dots[number - 1].color;

        public void Configure(Sprite crownSprite) => crown = crownSprite;

        /// <summary>1〜cleared を終えた印、current をいまの印にする（ないときは 0）。danger ならいまの丸を赤にする。</summary>
        public void Show(BattleController battle, int cleared, int current, bool danger)
        {
            if (Count != battle.StageCount) Build(battle);
            Cleared = cleared;
            Current = current;
            IsDanger = danger;
            var height = ((RectTransform)transform).rect.height;
            var nowColor = danger ? DangerColor : CurrentColor;
            for (var i = 0; i < Count; i++)
            {
                var number = i + 1;
                var done = number <= cleared;
                var now = number == current;
                _dots[i].color = done ? ClearedColor : now ? nowColor : EmptyFill;
                var line = done ? new Color(1f, 0.93f, 0.62f) : now ? Color.Lerp(nowColor, Color.white, 0.35f) : EmptyLine;
                _dots[i].Shade(done ? ClearedShade : Color.white, done || now ? 0.35f : 0f);
                _dots[i].Configure(0f, height * 0.045f, line, now ? height * 0.32f : 0f, now ? 0.7f : 0f, 0f, 0f);
                if (_crowns[i] != null) _crowns[i].color = done ? DarkMark : now ? Color.white : EmptyLine;
            }
        }

        /// <summary>ステージ number の目盛りを弾ませる（1つずつ灯すとき）。</summary>
        public void Pop(int number)
        {
            var dot = _dots[number - 1].gameObject;
            if (!dot.TryGetComponent<UiMotion>(out var motion)) motion = dot.AddComponent<UiMotion>();
            motion.enabled = false;
            motion.Configure(0.25f, 1.7f, 0f, 0f);
            motion.enabled = true;
        }

        private void Build(BattleController battle)
        {
            foreach (Transform child in transform) Destroy(child.gameObject);
            var count = battle.StageCount;
            var root = (RectTransform)transform;
            var height = root.rect.height;
            _dots = new NeonFrame[count];
            _crowns = new Image[count];
            var width = root.rect.width / count;
            for (var i = 0; i < count; i++)
            {
                var boss = battle.IsBossStage(i + 1);
                var tall = height * (boss ? BossHeight : SmallHeight);
                var at = new Vector2((i + 0.5f) / count, 0.5f);
                var rect = RouteNodeIcons.CreateRect($"Stage {i + 1}", root, at, at);
                rect.sizeDelta = new Vector2(width * SegmentWidth + tall * SegmentLean, tall);
                _dots[i] = rect.gameObject.AddComponent<NeonFrame>();
                _dots[i].raycastTarget = false;
                _dots[i].Slant(tall * SegmentLean);
                if (!boss || crown == null) continue;
                _crowns[i] = RouteNodeIcons.CreateImage("Crown", rect, new Vector2(0f, 0.17f), new Vector2(1f, 0.83f), Color.white, crown);
                _crowns[i].preserveAspect = true;
            }
        }
    }
}
