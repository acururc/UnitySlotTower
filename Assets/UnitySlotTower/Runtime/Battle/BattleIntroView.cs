using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnitySlotTower.Core.Battle;
using UnitySlotTower.Core.Run;
using UnitySlotTower.Flow;
using UnitySlotTower.Slot;
using UnitySlotTower.Ui;

namespace UnitySlotTower.Battle
{
    /// <summary>
    /// 戦闘マスの開始の演出（FR-019、plan 17.2、T361）。前半は暗い盤面の中央に帯を出し、帯が閉じてから、
    /// 床の矢印が敵の出口から本拠地へ順に灯って進路を見せる（2026-12-24。帯と重ねない）。進み具合は <see cref="BattleNodeRun.IntroProgress"/>（戦闘の時計）に合わせるので、
    /// 一時停止中は止まる。操作は受け付けない（拒否は <see cref="BattleController.IsInputBlocked"/>）。
    /// </summary>
    public sealed class BattleIntroView : MonoBehaviour
    {
        [SerializeField] private BattleController battle;
        [SerializeField] private BattleFieldView fieldView;
        [SerializeField] private Camera battleCamera;
        [Tooltip("中央の帯の入れ物（透明度で出し入れする）。実行時に盤面の中央へ置き直す。")]
        [SerializeField] private CanvasGroup playGroup;
        [Tooltip("旧表示の印。常に非表示。")]
        [SerializeField] private RectTransform playMark;
        [Header("中央の帯（spec 029 FR-003・FR-004）")]
        [UnityEngine.Serialization.FormerlySerializedAs("swordMark")]
        [SerializeField] private Sprite stageMark;
        [SerializeField] private Sprite crownMark;
        [Tooltip("ボスのステージの大きい印（王冠をかぶった角の頭骨）。")]
        [SerializeField] private Sprite bossMark;
        [Tooltip("左右の端へ消える帯の絵（白）。")]
        [SerializeField] private Sprite bandSprite;
        [Tooltip("ボスのステージで赤くする筐体の光。")]
        [SerializeField] private SlotCabinetLights lights;
        [Tooltip("ステージごとのリザルト（spec 040）。")]
        [SerializeField] private StageSummaryView summary;
        [Tooltip("盤面を覆う暗さ（帯が出ている間）。")]
        [SerializeField, Range(0f, 1f)] private float boardShade = 0.55f;

        [Tooltip("帯を見せるのは演出のこの割合まで。残りで進路を見せる。")]
        [SerializeField, Range(0.1f, 1f)] private float bandPortion = 0.55f;
        [Tooltip("進路の光が出口から本拠地まで走り切るのは演出のこの割合の時点（帯が閉じたときに走り始める）。")]
        [SerializeField, Range(0.1f, 1f)] private float routePortion = 0.96f;
        [Tooltip("暗い背景が消え始めるのは帯の時間のこの割合の時点。")]
        [SerializeField, Range(0.05f, 1f)] private float openPortion = 0.3f;
        [Tooltip("盤面の暗さは、帯の時間のこの割合の少し前（-0.1）までになくす。")]
        [SerializeField, Range(0f, 1f)] private float fadeFrom = 0.75f;

        private static readonly Color BandFill = new Color(0.012f, 0.05f, 0.085f, 0.985f);
        private static readonly Color BossBandFill = new Color(0.1f, 0.008f, 0.014f, 0.985f);
        private static readonly Color BossLight = new Color(1f, 0.12f, 0.08f);
        private const float BandOpenPortion = 0.1f;
        private const float SlidePortion = 0.2f;
        private const float ClosePortion = 0.1f;
        // ボスの印は大きい所から叩きつけ、着いたら帯を揺らす（帯の時間の割合）。
        private const float SlamFrom = 0.06f;
        private const float SlamTo = 0.13f;
        private const float ShakePortion = 0.12f;
        private static readonly Vector2 MarkMin = new Vector2(0.24f, 0.42f);
        private static readonly Vector2 MarkMax = new Vector2(0.49f, 0.9f);
        private static readonly Vector2 BossMarkMin = new Vector2(0.17f, 0.35f);
        private static readonly Vector2 BossMarkMax = new Vector2(0.53f, 0.98f);

        private BattleNodeRun _shownRun;
        private bool _shown;
        private RectTransform _boardOverlay;
        private Image _dark;
        private RectTransform _band;
        private Image _bandFill;
        private Image _bandTop;
        private NeonFrame[] _bandSides;
        private static readonly Color BossNumber = new Color(1f, 0.42f, 0.37f, 1f);
        private Image _bandBottom;
        private Image _nodeIcon;
        private TMP_Text _stageNumber;
        private StageTrack _track;
        private TMP_Text _nodeName;
        // 文字あり版だけの「戦闘終了」と「タップで次へ」。
        private TMP_Text _victoryName;
        private TMP_Text _tapName;

        public float BackgroundAlpha => _dark.gameObject.activeSelf ? _dark.color.a : 0f;
        public float IconAlpha => _shown ? playGroup.alpha : 0f;
        public bool IsVictoryBandVisible => summary.IsOpen;
        public bool IsNodeNameVisible => _nodeName.isActiveAndEnabled;
        public bool IsVictoryNameVisible => _victoryName.isActiveAndEnabled;

        /// <summary>ステージごとのリザルトの数字（<see cref="StageSummaryView.Text"/>）。テストと確認用。</summary>
        public string SummaryText => summary.Text;

        /// <summary>リザルトのタップ先（盤面の窓を覆うボタン）。</summary>
        public Button VictoryTap => summary.Tap;

        /// <summary>帯のステージの数字と進み具合（spec 029 FR-003）。</summary>
        public string StageNumberText => _stageNumber.text;

        public StageTrack Track => _track;

        /// <summary>いま開始の演出を見せているか。</summary>
        public bool IsShowing => _shown;

        private void Awake()
        {
            BuildPresentation();
            SetPlayVisible(false);
            gameObject.AddComponent<BossEntranceView>().Build(battle, fieldView, battleCamera, lights, _boardOverlay, FitOverlay, bossMark, bandSprite);
        }

        private void LateUpdate()
        {
            if (summary.IsOpen != battle.IsShowingVictory)
            {
                if (battle.IsShowingVictory) summary.Show(battle, battle.Run.Summary);
                else summary.Hide();
            }

            if (battle.IsShowingVictory) summary.SetReady(battle.CanContinueFromVictory);
            _victoryName.gameObject.SetActive(GameSession.TextMode && battle.IsShowingVictory);
            _tapName.gameObject.SetActive(GameSession.TextMode && battle.IsShowingVictory);
            _nodeName.gameObject.SetActive(GameSession.TextMode);
            var run = battle.Run;
            if (run == null || run.Phase != WavePhase.Intro)
            {
                if (_shown)
                {
                    Hide();
                }

                return;
            }

            if (run != _shownRun || !_shown)
            {
                Begin(run);
            }

            var progress = (float)run.IntroProgress;
            fieldView.SweepPaths(Mathf.InverseLerp(bandPortion, routePortion, progress));
            UpdatePlay(Mathf.Clamp01(progress / bandPortion));
        }

        private void Begin(BattleNodeRun run)
        {
            fieldView.ShowAllPaths();
            _shownRun = run;
            _shown = true;
            FitOverlay();
            _dark.gameObject.SetActive(true);
            _nodeName.GetComponent<TextModeLabel>().SetIds(battle.NodeKind switch
            {
                RouteNodeKinds.First => "node_first",
                RouteNodeKinds.Elite => "node_elite",
                RouteNodeKinds.Boss => "node_boss",
                _ => "node_battle",
            });
            SetPlayVisible(true);

            _stageNumber.fontSize = _stageNumber.rectTransform.rect.height * 1.05f;
            _stageNumber.SetText("{0}", battle.StageNumber);
            var boss = IsBoss;
            var accent = boss ? StageTrack.DangerColor : StageTrack.CurrentColor;
            _stageNumber.color = boss ? BossNumber : UiStyle.TextColor;
            _bandFill.color = boss ? BossBandFill : BandFill;
            _bandTop.color = _bandBottom.color = accent;
            foreach (var side in _bandSides) side.color = new Color(accent.r, accent.g, accent.b, boss ? 0.16f : 0.1f);
            _nodeIcon.sprite = boss ? bossMark : stageMark;
            _nodeIcon.rectTransform.anchorMin = boss ? BossMarkMin : MarkMin;
            _nodeIcon.rectTransform.anchorMax = boss ? BossMarkMax : MarkMax;
            _track.Show(battle, battle.StageNumber - 1, battle.StageNumber, boss);
            if (lights != null && boss) lights.SetMood(BossLight, 1f, 0.8f);
            UpdatePlay(0f);
        }

        private bool IsBoss => battle.NodeKind == RouteNodeKinds.Elite || battle.NodeKind == RouteNodeKinds.Boss;

        private void Hide()
        {
            // A fighting step may already have replaced the intro lines with a spawn cue.
            if (fieldView.ShowingAllPaths) fieldView.EndAllPaths();
            _shown = false;
            _shownRun = null;
            SetPlayVisible(false);
            _dark.gameObject.SetActive(false);
            if (lights != null) lights.ClearMood();
        }

        // progress は帯の時間の中の割合。1 で帯は閉じ切っている。
        private void UpdatePlay(float progress)
        {
            // 盤面は初めから暗く透けて見える。明るくなり切ってから帯を消す。全体の時計は intro_seconds のまま。
            var color = UiStyle.ScreenFill;
            color.a = boardShade * (1f - Mathf.InverseLerp(openPortion, fadeFrom - 0.1f, progress));
            // 帯は縦に開き、印は左から、数字は右から滑り込む。終わりは帯ごと縦に閉じる（薄くすると盤面と混ざって濁る）。
            var closing = Mathf.Clamp01((progress - (1f - ClosePortion)) / ClosePortion);
            _band.localScale = new Vector3(1f, progress < 0.5f ? EaseOut(progress / BandOpenPortion) : 1f - closing * closing, 1f);
            var slide = (1f - EaseOut(progress / SlidePortion)) * _band.rect.width * 0.3f;
            if (IsBoss)
            {
                var fall = Mathf.InverseLerp(SlamFrom, SlamTo, progress);
                _nodeIcon.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.9f, 1f, fall * fall);
                _nodeIcon.color = new Color(1f, 1f, 1f, Mathf.Clamp01(fall * 3f));
                _nodeIcon.rectTransform.anchoredPosition = Vector2.zero;
                var shake = fall < 1f ? 0f : 1f - Mathf.Clamp01((progress - SlamTo) / ShakePortion);
                _band.anchoredPosition = new Vector2(Mathf.Sin(progress * 190f), Mathf.Cos(progress * 240f)) * (shake * shake * 12f);
            }
            else
            {
                _nodeIcon.rectTransform.localScale = Vector3.one;
                _nodeIcon.color = Color.white;
                _nodeIcon.rectTransform.anchoredPosition = new Vector2(-slide, 0f);
                _band.anchoredPosition = Vector2.zero;
            }

            _stageNumber.rectTransform.anchoredPosition = new Vector2(slide, 0f);
            _dark.color = color;
            playGroup.alpha = progress < 1f ? 1f : 0f;
        }

        private static float EaseOut(float t)
        {
            var u = 1f - Mathf.Clamp01(t);
            return 1f - u * u * u;
        }

        private void BuildPresentation()
        {
            playMark.gameObject.SetActive(false);
            var host = (RectTransform)playGroup.transform.parent;
            _boardOverlay = RouteNodeIcons.CreateRect("Board Presentation", host, Vector2.zero, Vector2.one);
            _boardOverlay.SetSiblingIndex(playGroup.transform.GetSiblingIndex());
            _dark = RouteNodeIcons.CreateImage("Intro Background", _boardOverlay, Vector2.zero, Vector2.one, UiStyle.ScreenFill, null);
            _dark.gameObject.SetActive(false);
            var fontSource = GetComponentInParent<Canvas>().GetComponentInChildren<TMP_Text>(true);
            var captionSource = GetComponentInParent<Canvas>().GetComponentInChildren<TextModeLabel>(true);
            var font = captionSource != null && captionSource.Text != null ? captionSource.Text.font
                : fontSource != null ? fontSource.font : TMP_Settings.defaultFontAsset;
            _nodeName = Label("Node Name", (RectTransform)playGroup.transform, font,
                new Vector2(0f, 1f), new Vector2(1f, 1.25f), captionSource, "node_battle");
            // 同じ場所にあった T352 の「戦闘開始」はマスの名前に置き換えたので出さない（T389）。
            foreach (var startLabel in GetComponentsInChildren<TextModeLabel>(true))
            {
                if (startLabel.Id == "battle_start") startLabel.SetIds();
            }

            BuildBand(NumberFont(font));

            // 盤面の窓のどこを押しても次へ進む（2026-12-09）。
            summary.Tap.onClick.AddListener(() => battle.ContinueFromVictory());
            var captions = (RectTransform)summary.transform;
            _victoryName = Label("Victory Name", captions, font, new Vector2(0.2f, 0.86f), new Vector2(0.8f, 0.9f), captionSource, "battle_end");
            _tapName = Label("Next Name", captions, font, new Vector2(0.2f, 0.41f), new Vector2(0.8f, 0.44f), captionSource, "battle_tap_next");
            _tapName.fontSize = 30f;
        }

        // HUD の数字のフォント（ライフの数字から写す）。
        private static TMP_FontAsset NumberFont(TMP_FontAsset fallback)
        {
            foreach (var text in FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (text.name == "Life" && text.transform.parent != null && text.transform.parent.Find("Life Icon") != null) return text.font;
            }

            return fallback;
        }

        // 帯の端の斜めの面（spec 032 FR-004）。lean は面の幅に対する割合。
        private NeonFrame BandSide(string name, float left, float right, Vector4 lean)
        {
            var rect = RouteNodeIcons.CreateRect(name, _band, new Vector2(left, 0.015f), new Vector2(right, 0.985f));
            var side = rect.gameObject.AddComponent<NeonFrame>();
            side.raycastTarget = false;
            side.Shape(UiPanel.Corners.None, lean * rect.rect.width);
            side.Configure(0f, 0f, Color.clear, 0f, 0f, 0f, 0f);
            return side;
        }

        // 中央の帯: 印とステージの数字、その下に進み具合の目盛り（spec 029 FR-003、spec 032 FR-004）。
        private void BuildBand(TMP_FontAsset numberFont)
        {
            var group = (RectTransform)playGroup.transform;
            group.SetParent(_boardOverlay, false);
            group.anchorMin = new Vector2(0f, 0.27f);
            group.anchorMax = new Vector2(1f, 0.77f);
            group.pivot = new Vector2(0.5f, 0.5f);
            group.offsetMin = group.offsetMax = Vector2.zero;
            _band = RouteNodeIcons.CreateRect("Stage Band", group, Vector2.zero, Vector2.one);
            _bandFill = RouteNodeIcons.CreateImage("Fill", _band, Vector2.zero, Vector2.one, BandFill, bandSprite);
            _bandTop = RouteNodeIcons.CreateImage("Line Top", _band, new Vector2(0f, 0.985f), Vector2.one, Color.white, bandSprite);
            _bandBottom = RouteNodeIcons.CreateImage("Line Bottom", _band, Vector2.zero, new Vector2(1f, 0.015f), Color.white, bandSprite);
            _bandSides = new[] { BandSide("Side Left", 0f, 0.216f, new Vector4(0f, 0f, 0.63f, 0f)), BandSide("Side Right", 0.784f, 1f, new Vector4(0.63f, 0f, 0f, 0f)) };
            _nodeIcon = RouteNodeIcons.CreateImage("Stage Mark", _band, MarkMin, MarkMax, Color.white, stageMark);
            _nodeIcon.preserveAspect = true;
            _stageNumber = Number("Stage Number", _band, numberFont, new Vector2(0.53f, 0.36f), new Vector2(0.76f, 0.96f));
            _stageNumber.enableAutoSizing = false; // 大きさは出すたびに帯の高さから決める
            _stageNumber.fontStyle = FontStyles.Normal; // 字そのものが太い斜体
            var track = RouteNodeIcons.CreateRect("Stage Track", _band, new Vector2(0.189f, 0.095f), new Vector2(0.811f, 0.265f));
            _track = track.gameObject.AddComponent<StageTrack>();
            _track.Configure(crownMark);
        }

        private static TMP_Text Number(string name, RectTransform parent, TMP_FontAsset font, Vector2 min, Vector2 max)
        {
            var label = RouteNodeIcons.CreateRect(name, parent, min, max).gameObject.AddComponent<TextMeshProUGUI>();
            label.font = font;
            label.enableAutoSizing = true;
            label.fontSizeMin = 24f;
            label.fontSizeMax = 64f;
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.raycastTarget = false;
            return label;
        }

        private static TMP_Text Label(string name, RectTransform parent, TMP_FontAsset font, Vector2 min, Vector2 max, TextModeLabel source, string id)
        {
            var label = RouteNodeIcons.CreateRect(name, parent, min, max).gameObject.AddComponent<TextMeshProUGUI>();
            label.font = font;
            label.fontSize = 46f;
            label.alignment = TextAlignmentOptions.Center;
            label.color = UiStyle.TextColor;
            label.raycastTarget = false;
            var caption = label.gameObject.AddComponent<TextModeLabel>();
            caption.CopyTableFrom(source);
            caption.SetIds(id);
            return label;
        }

        private void FitOverlay()
        {
            var parent = (RectTransform)_boardOverlay.parent;
            var pixels = battleCamera.pixelRect;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, pixels.min, null, out var min);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, pixels.max, null, out var max);
            _boardOverlay.anchorMin = _boardOverlay.anchorMax = parent.pivot;
            _boardOverlay.anchoredPosition = (min + max) * 0.5f;
            _boardOverlay.sizeDelta = max - min;
        }

        private void SetPlayVisible(bool visible)
        {
            playGroup.alpha = visible ? 1f : 0f;
            playGroup.blocksRaycasts = false;
            playGroup.interactable = false;
            if (playGroup.gameObject.activeSelf != visible)
            {
                playGroup.gameObject.SetActive(visible);
            }
        }
    }
}
