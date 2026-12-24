using System.Collections.Generic;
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
    /// 戦闘マスの開始の演出（FR-019、plan 17.2、T361）。演出のあいだ、敵の出口から各経路を光の粒が走り、
    /// 暗い背景から盤面を見せた後、中央のマスの種類の絵が消える。進み具合は <see cref="BattleNodeRun.IntroProgress"/>（戦闘の時計）に合わせるので、
    /// 一時停止中は止まる。操作は受け付けない（拒否は <see cref="BattleController.IsInputBlocked"/>）。
    /// </summary>
    public sealed class BattleIntroView : MonoBehaviour
    {
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        [SerializeField] private BattleController battle;
        [SerializeField] private BattleFieldView fieldView;
        [SerializeField] private Camera battleCamera;
        [SerializeField] private Material primitiveMaterial;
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
        [Tooltip("盤面を覆う暗さ（帯が出ている間）。")]
        [SerializeField, Range(0f, 1f)] private float boardShade = 0.55f;

        [Tooltip("経路の線（黄・水色）に紛れないよう白に近い色。")]
        [SerializeField] private Color groundLightColor = new Color(1f, 1f, 0.85f);
        [SerializeField] private Color airLightColor = new Color(0.85f, 1f, 1f);
        [Tooltip("1経路あたりの光の粒の数（先頭が一番大きい）。")]
        [SerializeField, Min(1)] private int lightsPerPath = 5;
        [Tooltip("粒の間隔（経路の長さに対する割合）。")]
        [SerializeField, Range(0f, 0.2f)] private float lightSpacing = 0.05f;
        [SerializeField] private float lightSize = 0.7f;
        [Tooltip("光が経路の端まで走り切るのは演出のこの割合の時点。")]
        [SerializeField, Range(0.1f, 1f)] private float runPortion = 0.85f;
        [Tooltip("暗い背景が消え始めるのは演出のこの割合の時点。")]
        [SerializeField, Range(0.05f, 1f)] private float openPortion = 0.3f;
        [Tooltip("盤面の暗さは、演出のこの割合の少し前（-0.1）までになくす。")]
        [SerializeField, Range(0f, 1f)] private float fadeFrom = 0.75f;
        [SerializeField] private float groundLightHeight = 0.25f;

        private static readonly Color BandFill = new Color(0.012f, 0.05f, 0.085f, 0.985f);
        private static readonly Color BossBandFill = new Color(0.1f, 0.008f, 0.014f, 0.985f);
        private static readonly Color BossLight = new Color(1f, 0.12f, 0.08f);
        private const float BandOpenPortion = 0.1f;
        private const float SlidePortion = 0.2f;
        private const float ClosePortion = 0.1f;
        // ボスの印は大きい所から叩きつけ、着いたら帯を揺らす（演出の割合）。
        private const float SlamFrom = 0.06f;
        private const float SlamTo = 0.13f;
        private const float ShakePortion = 0.12f;
        private static readonly Vector2 MarkMin = new Vector2(0.24f, 0.42f);
        private static readonly Vector2 MarkMax = new Vector2(0.49f, 0.9f);
        private static readonly Vector2 BossMarkMin = new Vector2(0.17f, 0.35f);
        private static readonly Vector2 BossMarkMax = new Vector2(0.53f, 0.98f);

        private readonly List<Transform> _lights = new List<Transform>();
        private readonly List<Renderer> _renderers = new List<Renderer>();
        private MaterialPropertyBlock _block;
        private Transform _root;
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
        private RectTransform _victory;
        private TMP_Text _victoryName;
        private Image _victoryTap;
        private RectTransform _summary;
        private RectTransform _coinColumn;
        private RectTransform _moneyColumn;
        private RectTransform _lifeColumn;
        private TMP_Text _coinsSpent;
        private TMP_Text _coinsGained;
        private TMP_Text _moneySpent;
        private TMP_Text _moneyGained;
        private TMP_Text _lifeLost;
        private TMP_Text _lifeLeft;
        private CanvasGroup _tapHint;
        private TMP_Text _tapName;
        private bool _summaryIcons;

        public float BackgroundAlpha => _dark.gameObject.activeSelf ? _dark.color.a : 0f;
        public float IconAlpha => _shown ? playGroup.alpha : 0f;
        public bool IsVictoryBandVisible => _victory.gameObject.activeSelf;
        public bool IsNodeNameVisible => _nodeName.isActiveAndEnabled;
        public bool IsVictoryNameVisible => _victoryName.isActiveAndEnabled;

        /// <summary>簡易リザルトの数字（コイン −使った・+得た、所持金 −・+、ライフ −減った・残り）。テストと確認用。</summary>
        public string SummaryText => $"{_coinsSpent.text} {_coinsGained.text} {_moneySpent.text} {_moneyGained.text} {_lifeLost.text} {_lifeLeft.text}";

        /// <summary>簡易リザルトのタップ先（盤面を覆う見えないボタン）。</summary>
        public Button VictoryTap => _victoryTap.GetComponent<Button>();

        /// <summary>帯のステージの数字と進み具合（spec 029 FR-003）。</summary>
        public string StageNumberText => _stageNumber.text;

        public StageTrack Track => _track;

        /// <summary>いま開始の演出を見せているか。</summary>
        public bool IsShowing => _shown;

        private void Awake()
        {
            _block = new MaterialPropertyBlock();
            _root = new GameObject("Intro Lights").transform;
            _root.SetParent(fieldView.transform, false);
            BuildPresentation();
            SetPlayVisible(false);
        }

        private void LateUpdate()
        {
            if (_victory.gameObject.activeSelf != battle.IsShowingVictory)
            {
                FitOverlay();
                if (battle.IsShowingVictory) ShowSummary();
                _victory.gameObject.SetActive(battle.IsShowingVictory);
                _victoryTap.gameObject.SetActive(battle.IsShowingVictory);
            }

            if (battle.IsShowingVictory) UpdateTapHint();
            _victoryName.gameObject.SetActive(GameSession.TextMode);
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
            UpdateLights(run.Map, progress);
            UpdatePlay(progress);
        }

        private void Begin(BattleNodeRun run)
        {
            fieldView.ShowAllPaths();
            _shownRun = run;
            _shown = true;
            EnsureLights(run.Map.Paths.Count * lightsPerPath);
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
            for (var i = 0; i < _lights.Count; i++)
            {
                _lights[i].gameObject.SetActive(false);
            }

            SetPlayVisible(false);
            _dark.gameObject.SetActive(false);
            if (lights != null) lights.ClearMood();
        }

        private void UpdateLights(BattleMap map, float progress)
        {
            var run = progress / runPortion;
            var index = 0;
            for (var p = 0; p < map.Paths.Count; p++)
            {
                var path = map.Paths[p];
                var color = path.IsAir ? airLightColor : groundLightColor;
                for (var k = 0; k < lightsPerPath; k++, index++)
                {
                    var light = _lights[index];
                    var along = run - k * lightSpacing;
                    if (along < 0f || along > 1f)
                    {
                        light.gameObject.SetActive(false);
                        continue;
                    }

                    light.gameObject.SetActive(true);
                    light.position = Along(path, along);
                    light.localScale = Vector3.one * (lightSize * (1f - k / (float)(lightsPerPath + 1)));
                    _block.SetColor(BaseColor, color);
                    _renderers[index].SetPropertyBlock(_block);
                }
            }
        }

        // 経路の先頭（出現口）を 0、最後（ゴール）を 1 とした位置のワールド座標。
        private Vector3 Along(MapPath path, float t)
        {
            var cells = path.Cells;
            var position = t * (cells.Count - 1);
            var a = Mathf.Clamp(Mathf.FloorToInt(position), 0, cells.Count - 1);
            var b = Mathf.Min(a + 1, cells.Count - 1);
            var f = position - a;
            var x = Mathf.Lerp(cells[a].X, cells[b].X, f);
            var y = Mathf.Lerp(cells[a].Y, cells[b].Y, f);
            var world = fieldView.PositionToWorld(x, y, path.IsAir);
            return path.IsAir ? world : world + fieldView.transform.up * groundLightHeight;
        }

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
            playGroup.alpha = 1f;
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

            // 盤面のどこをタップしても次へ進む（2026-12-09）。見えない板を帯の下に敷く。
            _victoryTap = RouteNodeIcons.CreateImage("Victory Tap", _boardOverlay, Vector2.zero, Vector2.one, Color.clear, null);
            _victoryTap.raycastTarget = true;
            _victoryTap.gameObject.AddComponent<Button>().onClick.AddListener(() => battle.ContinueFromVictory());
            _victoryTap.gameObject.SetActive(false);

            _victory = RouteNodeIcons.CreateRect("Victory Band", _boardOverlay, new Vector2(0f, 0.24f), new Vector2(1f, 0.76f));
            var panel = _victory.gameObject.AddComponent<UiPanel>();
            panel.color = UiStyle.BandFill;
            panel.SetBorder(UiStyle.Ready);
            panel.raycastTarget = false;
            var iconArea = RouteNodeIcons.CreateRect("Victory Art", _victory, new Vector2(0.4f, 0.7f), new Vector2(0.6f, 0.97f));
            var icon = RouteNodeIcons.CreateRect("Victory Icon", iconArea, Vector2.zero, Vector2.one);
            var fit = icon.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = 1f;
            RouteNodeIcons.Create(icon, RouteNodeKinds.Boss, null, null).color = UiStyle.Ready;
            _victoryName = Label("Victory Name", _victory, font, new Vector2(0.2f, 0.6f), new Vector2(0.8f, 0.71f), captionSource, "battle_end");

            // 簡易リザルト（コイン・所持金・ライフの3列）。アイコンは最初に出すときに HUD から写す（ShowSummary）。
            _summary = RouteNodeIcons.CreateRect("Victory Summary", _victory, new Vector2(0.02f, 0.15f), new Vector2(0.98f, 0.6f));
            // 数字は HUD の数字と同じフォント（ライフの数字から写す。文字の版のフォントは使わない）。
            var numberFont = NumberFont(font);

            _coinColumn = SummaryColumn("Coins", 0, font, numberFont, captionSource, "coins", out _coinsSpent, out _coinsGained);
            _moneyColumn = SummaryColumn("Money", 1, font, numberFont, captionSource, "money", out _moneySpent, out _moneyGained);
            _lifeColumn = SummaryColumn("Life", 2, font, numberFont, captionSource, "life", out _lifeLost, out _lifeLeft);

            // 次へ: 閉じられるようになったら点滅する下向きの矢印（文字あり版は「タップで次へ」も）。
            var hint = RouteNodeIcons.CreateRect("Victory Next", _victory, new Vector2(0.3f, 0.01f), new Vector2(0.7f, 0.14f));
            _tapHint = hint.gameObject.AddComponent<CanvasGroup>();
            _tapHint.blocksRaycasts = false;
            var arrow = RouteNodeIcons.CreateRect("Arrow", hint, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            arrow.sizeDelta = new Vector2(64f, 32f);
            for (var side = -1; side <= 1; side += 2)
            {
                var bar = RouteNodeIcons.CreateImage(side < 0 ? "Left" : "Right", arrow, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), UiStyle.Ready, null);
                bar.raycastTarget = false;
                bar.rectTransform.sizeDelta = new Vector2(40f, 9f);
                bar.rectTransform.anchoredPosition = new Vector2(side * 13f, 0f);
                bar.rectTransform.localRotation = Quaternion.Euler(0f, 0f, side * 35f);
            }

            _tapName = Label("Next Name", hint, font, Vector2.zero, Vector2.one, captionSource, "battle_tap_next");
            _tapName.fontSize = 30f;
            _victory.gameObject.SetActive(false);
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

        private RectTransform SummaryColumn(string name, int index, TMP_FontAsset font, TMP_FontAsset numberFont, TextModeLabel captionSource, string captionId,
            out TMP_Text top, out TMP_Text bottom)
        {
            var left = index / 3f;
            var column = RouteNodeIcons.CreateRect(name, _summary, new Vector2(left + 0.01f, 0f), new Vector2(left + 1f / 3f - 0.01f, 1f));
            top = Number(name + " Top", column, numberFont, new Vector2(0.36f, 0.5f), new Vector2(1f, 1f));
            bottom = Number(name + " Bottom", column, numberFont, new Vector2(0.36f, 0f), new Vector2(1f, 0.5f));
            var caption = Label(name + " Name", column, font, new Vector2(-0.05f, -0.05f), new Vector2(0.36f, 0.25f), captionSource, captionId);
            caption.fontSize = 24f;
            return column;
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

        // 勝利の帯を出すとき: このステージの出入りを入れる。アイコンは HUD のもの（ライフ・所持金・コイン）を写す。
        private void ShowSummary()
        {
            if (!_summaryIcons)
            {
                _summaryIcons = true;
                CopyIcon(FindHudIcon("Coin Icon", "Fixed Spins Icon", null), _coinColumn);
                CopyIcon(FindHudIcon("Coin Icon", null, MoneyIconArt.BillName), _moneyColumn);
                CopyIcon(FindHudIcon("Life Icon", null, null), _lifeColumn);
            }

            var summary = battle.Run.Summary;
            SetSummaryNumber(_coinsSpent, "-{0}", summary.CoinsSpent, UiStyle.Danger);
            SetSummaryNumber(_coinsGained, "+{0}", summary.CoinsGained, UiStyle.Coin);
            SetSummaryNumber(_moneySpent, "-¥{0}", summary.MoneySpent, UiStyle.Danger);
            SetSummaryNumber(_moneyGained, "+¥{0}", summary.MoneyGained, UiStyle.Yen);
            SetSummaryNumber(_lifeLost, "-{0}", summary.LifeLost, UiStyle.Danger);
            SetSummaryNumber(_lifeLeft, "{0}", summary.Life, UiStyle.TextColor);
            _tapHint.alpha = 0f;
        }

        private static void SetSummaryNumber(TMP_Text text, string format, int value, Color color)
        {
            text.SetText(format, value);
            text.color = value == 0 && format[0] != '{' ? UiStyle.DisabledTint : color;
        }

        private void UpdateTapHint()
        {
            _tapHint.alpha = battle.CanContinueFromVictory ? 0.55f + 0.45f * Mathf.Cos(Time.unscaledTime * 6f) : 0f;
            _tapName.gameObject.SetActive(GameSession.TextMode);
        }

        // 画面に出ている HUD のアイコン（sibling: 隣にあるはずの物、child: 子にあるはずの物）。スロットのコインは固定回転の隣、所持金はお札の子を持つ。
        private RectTransform FindHudIcon(string iconName, string sibling, string child)
        {
            // 最初の勝利で1回だけ探す（スロット側は別のキャンバスのこともある）。
            foreach (var rect in FindObjectsByType<RectTransform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (rect.name != iconName || rect.IsChildOf(_boardOverlay)) continue;
                var parent = rect.parent;
                // お札の絵は HUD では隠してある（spec 032）ので、子で探すときは表示を問わない。
                if (child == null && !rect.gameObject.activeInHierarchy) continue;
                if (sibling != null && (parent == null || parent.Find(sibling) == null)) continue;
                if (child == null || rect.Find(child) != null) return rect;
            }

            return null;
        }

        private static void CopyIcon(RectTransform source, RectTransform column)
        {
            if (source == null) return;
            var copy = (RectTransform)Instantiate(source.gameObject, column, false).transform;
            copy.name = "Icon";
            copy.gameObject.SetActive(true);
            copy.anchorMin = new Vector2(0f, 0.25f);
            copy.anchorMax = new Vector2(0.33f, 1f);
            copy.offsetMin = copy.offsetMax = Vector2.zero;
            copy.localScale = Vector3.one;
            copy.SetAsFirstSibling();
            // 文字あり版の名前（HUD の欄の名前）は写さない。名前は列の下に別に出す。
            foreach (var text in copy.GetComponentsInChildren<TMP_Text>(true))
            {
                text.gameObject.SetActive(false);
                Destroy(text.gameObject);
            }

            foreach (var graphic in copy.GetComponentsInChildren<Graphic>(true)) graphic.raycastTarget = false;
            foreach (var image in copy.GetComponentsInChildren<Image>(true)) image.preserveAspect = true;
            foreach (var behaviour in copy.GetComponentsInChildren<MonoBehaviour>(true))
                if (behaviour is not Graphic && behaviour is not LayoutElement && behaviour is not AspectRatioFitter) Destroy(behaviour);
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

        private void EnsureLights(int count)
        {
            while (_lights.Count < count)
            {
                var light = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                light.name = "Intro Light";
                // 配置の当たり判定（マスの選択）を邪魔しない。
                Destroy(light.GetComponent<Collider>());
                light.transform.SetParent(_root, false);
                var lightRenderer = light.GetComponent<Renderer>();
                if (primitiveMaterial != null)
                {
                    lightRenderer.sharedMaterial = primitiveMaterial;
                }

                lightRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                light.SetActive(false);
                _lights.Add(light.transform);
                _renderers.Add(lightRenderer);
            }
        }
    }
}
