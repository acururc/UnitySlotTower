using System;
using UnityEngine;
using UnitySlotTower.Core.Battle;
using UnitySlotTower.Core.Data;
using UnitySlotTower.Core.Economy;
using UnitySlotTower.Core.Run;
using UnitySlotTower.Core.Simulation;
using UnitySlotTower.Core.Slot;
using UnitySlotTower.Slot;

namespace UnitySlotTower.Battle
{
    /// <summary>
    /// 戦闘マスの進行（<see cref="BattleNodeRun"/>）を組み立てて実時間で進める。スロット操作中も止まらない（FR-011）。
    /// 戦闘マスに入ると開始の演出（FR-019）の後すぐ戦闘が始まる。演出中は操作とスロットを受け付けない。
    /// ゲーム1回分の状態は RunController が持ち、ステージを始めるたびに <see cref="BeginStage"/> を呼ぶ（spec 002 FR-101）。
    /// ステージが始まるとフィールドの表示をそのマップに差し替える。
    /// </summary>
    [DefaultExecutionOrder(-10)]
    public sealed class BattleController : MonoBehaviour
    {
        [Header("Tables")]
        [SerializeField] private TextAsset gameConfigTable;
        [SerializeField] private TextAsset unitsTable;
        [SerializeField] private TextAsset unitRangesTable;
        [SerializeField] private TextAsset unitUpgradesTable;
        [SerializeField] private TextAsset enemiesTable;
        [SerializeField] private TextAsset wavesTable;
        [SerializeField] private TextAsset stagesTable;
        [SerializeField] private TextAsset stageWavesTable;
        [Tooltip("ステージクリアの報酬の候補（spec 019、run_rewards.csv）。")]
        [SerializeField] private TextAsset runRewardsTable;

        [SerializeField] private BattleFieldView fieldView;
        [Tooltip("揃った図柄を受け取るスロット筐体。")]
        [SerializeField] private SlotCabinet slotCabinet;
        [Tooltip("赤7の息吹が爆発したときに戦闘だけを止める実時間の秒数（ヒットストップ、spec 003 D-05）。")]
        [SerializeField, Min(0f)] private float hitStopSeconds = 0.1f;
        [Tooltip("白7で盤面が凍りついたときに戦闘だけを止める実時間の秒数（ヒットストップ、spec 004 D-06）。")]
        [SerializeField, Min(0f)] private float blueHitStopSeconds = 0.1f;

        private SimulationClock _clock;
        private float _hitStopLeft;
        private EnemyTable _enemies;
        private CsvTable _waves;
        private CsvTable _stageWaves;
        private StageTable _stages;
        private IRandom _random;
        private bool _completionReported;
        private bool _slotLocked;
        private float _appliedTimeScale = 1f;
        private bool _destroying;
        private bool _showingVictory;
        private float _victoryElapsed;

        /// <summary>勝利の帯（簡易リザルトつき）を出している。タップ（<see cref="ContinueFromVictory"/>）で次へ進む（2026-12-09）。</summary>
        public bool IsShowingVictory => _showingVictory;

        /// <summary>勝利の帯を閉じられる（出てから <see cref="BattlePresentationTiming.VictoryBand"/> 秒たった）。</summary>
        public bool CanContinueFromVictory => _showingVictory && _victoryElapsed >= BattlePresentationTiming.VictoryBand;

        /// <summary>
        /// テスト用: 勝利の帯をタップを待たずに <see cref="BattlePresentationTiming.VictoryBand"/> 秒で閉じる。PlayMode テストは既定で true。
        /// Play のたびに false へ戻す（ドメインの再読み込みを切っているため）。
        /// </summary>
        public static bool AutoContinueVictory { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetAutoContinueVictory() => AutoContinueVictory = false;

        /// <summary>勝利の帯を閉じて次へ進む（タップ）。閉じられる前は何もせず false。</summary>
        public bool ContinueFromVictory()
        {
            if (!CanContinueFromVictory)
            {
                return false;
            }

            _showingVictory = false;
            _completionReported = true;
            ApplyTimeScale();
            if (!Run.IsRunCleared) NodeCompleted?.Invoke();
            return true;
        }

        private void ShowVictory()
        {
            _showingVictory = true;
            _victoryElapsed = 0f;
        }

        /// <summary>ヒットストップ中（戦闘の時間が進まない、spec 003 D-05）。</summary>
        public bool IsHitStopping => _hitStopLeft > 0f;

        private float _alignTailLeft;

        /// <summary>
        /// 揃いのターン中（spec 017 FR-001）: 揃ってから、リールの段・盤面の段を通知し終え、効果が入りきって余韻が過ぎるまで。
        /// この間は戦闘を止め（出目の効果の待ちだけ進む）、レバーと BET を受け付けない。
        /// </summary>
        public bool IsAlignTurn { get; private set; }

        /// <summary>赤7のダメージが入った（息吹の爆発、spec 003 FR-001）。戦闘のステップの中から呼ばれる。</summary>
        public event Action RedStruck;

        /// <summary>白7で盤面が凍りついた（停止の始まり、spec 004 FR-003）。戦闘のステップかレバーの結果の中から呼ばれる。</summary>
        public event Action WhiteFroze;

        /// <summary>緑7の回復が入った（光の柱、spec 005 FR-001）。戦闘のステップかレバーの結果の中から呼ばれる。ヒットストップはしない（FR-003）。</summary>
        public event Action GreenHealed;

        /// <summary>黄7の毒の沼が弾けた（毒の始まり、spec 006 FR-003）。戦闘のステップかレバーの結果の中から呼ばれる。ヒットストップはしない（FR-002）。</summary>
        public event Action YellowBurst;

        /// <summary>毒のダメージが入った（spec 006 FR-004）。戦闘のステップの中から呼ばれる。</summary>
        public event Action PoisonTicked;

        /// <summary>バーの闘気が爆発した（攻撃力アップの始まり、spec 007 FR-003）。戦闘のステップかレバーの結果の中から呼ばれる。ヒットストップはしない（FR-002）。</summary>
        public event Action BarBurst;

        /// <summary>青7の攻撃速度アップが始まった（spec 023 FR-004）。戦闘のステップかレバーの結果の中から呼ばれる。ヒットストップはしない。</summary>
        public event Action BlueSped;

        /// <summary>味方が攻撃した（spec 007 FR-004、闘気の火花）。戦闘のステップの中から呼ばれる。</summary>
        public event Action<BattleUnit, BattleEnemy> UnitAttacked;

        /// <summary>コインの所持金の倍率が1段上がった（金貨が吸い込まれた、spec 009 FR-003）。戦闘のステップかレバーの結果の中から呼ばれる。</summary>
        public event Action CoinGained;

        /// <summary>敵を倒した（spec 009 FR-005、倒した敵からお札とコインが飛ぶ）。落とした所持金（倍率込み）とスロットコインも渡す。戦闘のステップかレバーの結果の中から呼ばれる。</summary>
        public event Action<BattleEnemy, int, int> EnemyDefeated;
        public string NodeKind { get; private set; }
        public float BaseFlashUntil { get; private set; }

        /// <summary>本拠地に入られたときの画面の縁の赤い光（FR-078）。Initialize で作る。</summary>
        public ScreenEdgeFlash EdgeFlash { get; private set; }

        /// <summary><see cref="Initialize"/> で読んだゲーム設定（RunState を作るのに使う）。</summary>
        public GameConfig Config { get; private set; }

        /// <summary><see cref="Initialize"/> で読んだ強化表（RunState を作るのに使う）。</summary>
        public UnitUpgradeTable UpgradeTable { get; private set; }

        /// <summary><see cref="Initialize"/> で読んだ報酬の候補（spec 019、RunState を作るのに使う）。</summary>
        public RunRewardTable RewardTable { get; private set; }

        public UnitTable Units { get; private set; }

        /// <summary>味方の攻撃範囲（一時停止中の説明の範囲図にも使う: T404）。</summary>
        public UnitRanges Ranges { get; private set; }

        /// <summary>いまの戦闘マス。戦闘マスが変わると別のものになる。最初の戦闘マスに入るまで null。</summary>
        public BattleNodeRun Run { get; private set; }

        /// <summary>いまのステージの番号（1 から）。</summary>
        public int StageNumber { get; private set; }

        /// <summary>ステージの数（stages.csv の行数）。<see cref="Initialize"/> で読む。</summary>
        public int StageCount => _stages?.Count ?? 0;

        /// <summary>ステージ number（1〜）にボスがいるか。</summary>
        public bool IsBossStage(int number) => _stages != null && _stages.Stages[number - 1].BossId != null;

        /// <summary>このシーン（1回のプレイ）で入った戦闘マスの数。いまの戦闘マスが何番目か（説明の撤退の題目に使う）。</summary>
        public int NodeCount { get; private set; }

        /// <summary>新しい戦闘マスに入った（開始の演出が始まる）。</summary>
        public event Action NodeBegan;

        /// <summary>いまのステージが最後以外で終わり、勝利の帯が消えた（RunController が次のステージへ進める）。1ステージにつき1回。</summary>
        public event Action NodeCompleted;

        public CoinWallet Wallet => Run?.Wallet;
        public UnitSummoner Summoner => Run?.Summoner;
        public UnitUpgrades Upgrades => Run?.Upgrades;
        public Battlefield Field => Run?.Field;
        public UnitDeployment Deployment => Run?.Deployment;

        /// <summary>表を読んでいるか。</summary>
        public bool IsInitialized { get; private set; }

        /// <summary>
        /// 戦闘の表を読む（RunController の Start から呼ぶ。2回目以降は何もしない）。マップは BattleFieldView の Awake、
        /// スロットの規則は SlotCabinet の Awake で作られている。読めなければ例外。
        /// </summary>
        public void Initialize()
        {
            if (IsInitialized)
            {
                return;
            }

            if (fieldView == null || fieldView.Map == null)
            {
                throw new InvalidOperationException("戦闘フィールドのマップがない");
            }

            if (slotCabinet == null)
            {
                throw new InvalidOperationException("スロット筐体がない");
            }

            Config = GameConfig.Load(Parse(GameConfig.FileName, gameConfigTable));
            Units = UnitTable.Load(Parse(UnitTable.FileName, unitsTable));
            Ranges = UnitRanges.Load(Parse(UnitRanges.FileName, unitRangesTable), Units);
            UpgradeTable = UnitUpgradeTable.Load(Parse(UnitUpgradeTable.FileName, unitUpgradesTable), Units);
            _enemies = EnemyTable.Load(Parse(EnemyTable.FileName, enemiesTable));
            _waves = Parse(WaveSchedule.FileName, wavesTable);
            _stages = StageTable.Load(Parse(StageTable.FileName, stagesTable));
            _stageWaves = Parse(WaveSchedule.StageWavesFileName, stageWavesTable);
            RewardTable = RunRewardTable.Load(Parse(RunRewardTable.FileName, runRewardsTable), Units);
            _random = new SeededRandom((ulong)DateTime.UtcNow.Ticks);
            _clock = new SimulationClock { IsPaused = IsPaused };
            slotCabinet.Aligned += OnSlotAligned;
            slotCabinet.Settled += OnSlotSettled;
            slotCabinet.OutcomeFilter = CanRoll;
            EdgeFlash = ScreenEdgeFlash.Create();
            IsInitialized = true;
        }

        /// <summary>一時停止中か（FR-012）。時間が止まり、配置・撤退・強化・スロットの操作を受け付けない。</summary>
        public bool IsPaused { get; private set; }


        /// <summary>登場の演出中のボス（spec 034 FR-001）。演出中でなければ null。戦闘は止まるが、スロットと配置は動く。</summary>
        public BattleEnemy EnteringBoss { get; private set; }

        /// <summary>ボスの登場の演出が始まってからの実時間（一時停止中は進まない）。</summary>
        public float BossEntranceTime { get; private set; }

        private bool _bossEntered;

        /// <summary>クリア（ボスマスを終えた）かゲームオーバーで、ゲームが終わったか（リザルトを出す: T402）。</summary>
        public bool IsFinished => Run != null && !IsShowingVictory &&
            (Run.Phase == WavePhase.GameOver || (Run.IsRunCleared && _completionReported));

        /// <summary>
        /// 戦闘側の操作（配置・撤退・強化）を受け付けないか。一時停止中・ゲーム終了後・開始の演出中（AC-016）・
        /// ステージの終了後（勝利の帯から次のステージまで）。
        /// </summary>
        public bool IsInputBlocked => IsPaused || IsShowingVictory || IsFinished || IsInIntro || (Run != null && Run.Phase == WavePhase.Completed);

        /// <summary>開始の演出中（FR-019）。時間は進まず、操作とスロットを受け付けない。</summary>
        public bool IsInIntro => Run != null && Run.Phase == WavePhase.Intro;

        /// <summary>一時停止を切り替える。スロットのリールやウェイトも止めるため Time.timeScale を 0 にする。ゲーム終了後は何もしない。</summary>
        public void SetPaused(bool paused)
        {
            if (IsFinished || IsShowingVictory)
            {
                return;
            }

            IsPaused = paused;
            if (_clock != null)
            {
                _clock.IsPaused = paused;
            }

            ApplyTimeScale();
            UpdateSlotLock();
        }

        public void TogglePause() => SetPaused(!IsPaused);

        /// <summary>倍速の最大（D-84: 1・2・3倍）。</summary>
        public const int MaxBattleSpeed = 3;

        /// <summary>
        /// 戦闘の速さ（FR-011、D-84）。1 から <see cref="MaxBattleSpeed"/>。戦闘マスに入るたびに 1 に戻る（D-96）。
        /// </summary>
        public int BattleSpeed { get; private set; } = 1;

        /// <summary>倍速のボタン: 1→2→3→1倍と変える。一時停止中・ゲーム終了後は受け付けない。</summary>
        public void CycleBattleSpeed()
        {
            if (IsPaused || IsFinished || IsShowingVictory)
            {
                return;
            }

            BattleSpeed = BattleSpeed % MaxBattleSpeed + 1;
            ApplyTimeScale();
        }

        /// <summary>
        /// 戦闘中に札を選んでから配置を終えるかやめるまで（FR-074、D-99）。このあいだ時間は倍速に関係なく
        /// <see cref="GameConfig.PlacementTimeScale"/> で進む。
        /// </summary>
        public bool IsPlacing => Run != null && Run.Phase == WavePhase.Fighting && Run.Deployment.Phase != DeployPhase.Idle;

        // Time.timeScale を書くのはここだけ（plan 17.5・18.1・18.7）。一時停止中・勝利の帯は 0、配置中は placement_time_scale、戦闘中は倍率、
        // それ以外（開始の演出・ルートなど）は 1。
        // 決まる値が変わったときだけ書く（テストが早送りに使う timeScale を毎フレーム上書きしない）。
        private void ApplyTimeScale()
        {
            var scale = _destroying ? 1f : IsPaused || IsShowingVictory ? 0f
                : IsPlacing ? (float)Config.PlacementTimeScale
                : Run != null && Run.Phase == WavePhase.Fighting ? BattleSpeed
                : 1f;
            if (scale != _appliedTimeScale)
            {
                _appliedTimeScale = scale;
                Time.timeScale = scale;
            }
        }

        private void UpdateSlotLock()
        {
            // Completed のルート選びではリールの停止入力が必要。
            _slotLocked = IsSlotInputBlocked;
            if (slotCabinet != null)
            {
                slotCabinet.InputLocked = _slotLocked;
            }
        }

        // ステージ1の見せ場が始まる（群れが出そろって止まる）までは回せない（spec 015 FR-009）。
        // 揃いのターン中も回せない（spec 017 FR-002）。
        private bool IsSlotInputBlocked => IsPaused || IsFinished || IsInIntro || IsShowingVictory || IsBeforeShowcase || IsAlignTurn;

        private bool IsBeforeShowcase => Field != null && Field.HasShowcase && !Field.ShowcaseStarted;

        private void OnDestroy()
        {
            // シーンを離れても時間が止まったまま・速いままにならないようにする。
            _destroying = true;
            ApplyTimeScale();
            if (Field != null)
            {
                Field.BaseReached -= OnBaseReached;
                Field.RedStruck -= OnRedStruck;
                Field.WhiteFroze -= OnWhiteFroze;
                Field.GreenHealed -= OnGreenHealed;
                Field.YellowBurst -= OnYellowBurst;
                Field.PoisonTicked -= OnPoisonTicked;
                Field.BarBurst -= OnBarBurst;
                Field.BlueSped -= OnBlueSped;
                Field.UnitAttacked -= OnUnitAttacked;
                Field.CoinGained -= OnCoinGained;
                Field.ShowcaseHeld -= OnShowcaseHeld;
                Field.EnemyDefeated -= OnEnemyDefeated;
                Field.CollapseStarted -= OnCollapseStarted;
                Field.MapCollapsed -= OnMapCollapsed;
            }

            if (EdgeFlash != null) Destroy(EdgeFlash.gameObject);

            if (IsInitialized && slotCabinet != null)
            {
                slotCabinet.Aligned -= OnSlotAligned;
                slotCabinet.Settled -= OnSlotSettled;
                slotCabinet.OutcomeFilter = null;
                slotCabinet.LeverPulled -= OnShowcaseLever;
            }
        }

        private bool CanRoll(SlotSymbol symbol) => Run == null || Run.Field.Effects == null || Run.Field.Effects.CanRoll(symbol);

        /// <summary>
        /// <see cref="RunState.StageIndex"/> のステージを始める（spec 002 FR-101）。開始の演出に入り、フィールドの表示をそのマップに差し替える。
        /// </summary>
        public void BeginStage(RunState state)
        {
            if (!IsInitialized)
            {
                throw new InvalidOperationException("表を読む前にステージを始めた");
            }

            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            var stage = _stages.Get(state.StageIndex);
            var isFinal = stage.Number == _stages.Count;
            var map = fieldView.LoadMap(stage.MapId);
            var collapsed = stage.CollapseMapId != null ? fieldView.LoadMap(stage.CollapseMapId) : null;
            // 出現のパターンはステージごとに1回だけ選び、やり直しでも同じ（spec 019 FR-305・FR-307）。
            var pattern = state.ChoosePattern(WaveSchedule.PatternCount(_waves, stage.Number));
            var schedule = WaveSchedule.Load(_waves, stage.Number, map, _enemies, _stageWaves, pattern);
            if (Field != null)
            {
                Field.BaseReached -= OnBaseReached;
                Field.RedStruck -= OnRedStruck;
                Field.WhiteFroze -= OnWhiteFroze;
                Field.GreenHealed -= OnGreenHealed;
                Field.YellowBurst -= OnYellowBurst;
                Field.PoisonTicked -= OnPoisonTicked;
                Field.BarBurst -= OnBarBurst;
                Field.BlueSped -= OnBlueSped;
                Field.UnitAttacked -= OnUnitAttacked;
                Field.CoinGained -= OnCoinGained;
                Field.ShowcaseHeld -= OnShowcaseHeld;
                Field.EnemyDefeated -= OnEnemyDefeated;
                Field.CollapseStarted -= OnCollapseStarted;
                Field.MapCollapsed -= OnMapCollapsed;
            }

            _hitStopLeft = 0f;
            EnteringBoss = null;
            _bossEntered = false;
            IsAlignTurn = false;
            NodeKind = IntroKind(stage, isFinal);
            StageNumber = stage.Number;
            Run = new BattleNodeRun(Config, Units, Ranges, state, stage, isFinal, map,
                new WaveProgress(schedule, stage.Mode, Config.WaveGapSeconds), _random, collapsed);
            NodeCount++;
            Field.BaseReached += OnBaseReached;
            Field.RedStruck += OnRedStruck;
            Field.WhiteFroze += OnWhiteFroze;
            Field.GreenHealed += OnGreenHealed;
            Field.YellowBurst += OnYellowBurst;
            Field.PoisonTicked += OnPoisonTicked;
            Field.BarBurst += OnBarBurst;
            Field.BlueSped += OnBlueSped;
            Field.UnitAttacked += OnUnitAttacked;
            Field.CoinGained += OnCoinGained;
            Field.ShowcaseHeld += OnShowcaseHeld;
            Field.EnemyDefeated += OnEnemyDefeated;
            Field.CollapseStarted += OnCollapseStarted;
            Field.MapCollapsed += OnMapCollapsed;
            BaseFlashUntil = 0f;
            EdgeFlash.Hide();
            _showingVictory = false;
            BattleSpeed = 1;
            _completionReported = false;
            ResetShowcase();
            if (SkipShowcase)
            {
                Field.DisableShowcase();
            }

            UpdateSlotLock();
            fieldView.Show(map, stage.ThemeId);
            fieldView.Observe(Field);
            fieldView.Collapse.Prepare(SkipShowcase ? null : collapsed, Field);
            NodeBegan?.Invoke();
        }

        /// <summary>そのステージの開始時の所持金の下限（stages.csv の min_money、spec 031 FR-009）。</summary>
        public int MinMoney(int stage) => _stages.Get(stage).MinMoney;

        // 見せ場の後に建物が崩れる（spec 031 FR-001・FR-002）: 倒れるのは表示だけで、道に落ちた瞬間にマスの表示を作り直す。
        private void OnCollapseStarted() => fieldView.Collapse.Begin();

        private void OnMapCollapsed()
        {
            fieldView.Rebuild();
            fieldView.Collapse.Impact();
        }

        // 開始の演出の印（旧ルートのマスの種類の絵を流用: 最初・通常・中ボス・ボス）。
        private static string IntroKind(StageDefinition stage, bool isFinal)
        {
            if (stage.Number == 1) return RouteNodeKinds.First;
            if (stage.BossId == null) return RouteNodeKinds.Battle;
            return isFinal ? RouteNodeKinds.Boss : RouteNodeKinds.Elite;
        }

        // 揃った（リールが止まって揃いが決まった）: 戦闘中なら揃いのターンを始める（spec 017 FR-001）。ハズレでは始めない。
        private void OnSlotSettled(int lines)
        {
            if (lines <= 0 || Run == null || Run.Phase != WavePhase.Fighting)
            {
                return;
            }

            IsAlignTurn = true;
            _alignTailLeft = slotCabinet.Rules != null ? (float)slotCabinet.Rules.AlignTurnTailSeconds : 0f;
            UpdateSlotLock();
        }

        // 揃いのターンを進める: 出目の効果の待ちだけを進め、揃いを通知し終えて効果が入りきったら余韻の後に終える。
        private void StepAlignTurn()
        {
            Run.AdvanceEffectDelays(_clock.Advance(Time.deltaTime));
            if (Run.Phase == WavePhase.Completed && !_completionReported)
            {
                ShowVictory();
            }

            if (Run.Phase != WavePhase.Fighting)
            {
                IsAlignTurn = false;
                return;
            }

            if (slotCabinet.IsSpinning || Run.Field.HasPendingSlotEffects)
            {
                return;
            }

            _alignTailLeft -= Time.deltaTime;
            if (_alignTailLeft <= 0f)
            {
                IsAlignTurn = false;
            }
        }

        // 揃った図柄の効果を、揃えた賭け枚数の強さで戦闘へ渡す（FR-042、spec 011 FR-020）。
        // 見せ場で止めている戦闘は、最初の揃いで動かす（spec 011 FR-032）。
        private void OnSlotAligned(SlotSymbol symbol)
        {
            if (Run == null)
            {
                return;
            }

            if (Field.IsShowcaseHolding && _showcaseLeverPulled)
            {
                Field.ReleaseShowcase();
                _showcaseLeverPulled = false;
            }

            Run.ApplySlot(symbol, slotCabinet.LastAlignedRate);
        }

        /// <summary>ステージ1の見せ場の決め打ちの三重当たり（上段 白7・下段 黄7・中段 赤7、spec 015 FR-002）。この順に発動し、最後の赤7の衝撃で建物が崩れる（spec 031 FR-001）。</summary>
        public static readonly SlotLineHit[] ShowcaseHits =
        {
            new SlotLineHit(-1, SlotSymbol.White7), new SlotLineHit(1, SlotSymbol.Yellow7), new SlotLineHit(0, SlotSymbol.Red7),
        };

        private bool _showcaseLeverPulled;

        /// <summary>
        /// テスト用: ステージ1の見せ場（spec 015 FR-001）で止めずにそのまま進める。PlayMode テストは既定で true にし、
        /// 見せ場を見るテストだけ false にする。Play のたびに false へ戻す（ドメインの再読み込みを切っているため）。
        /// </summary>
        public static bool SkipShowcase { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSkipShowcase() => SkipShowcase = false;

        // 見せ場のウェーブが出そろって戦闘が止まった（spec 011 FR-031）: 賭けを3枚にし、コインを使わない1回にして、レバーを示す（spec 015 FR-001）。
        private void OnShowcaseHeld()
        {
            if (SkipShowcase)
            {
                Field.ReleaseShowcase();
                return;
            }

            slotCabinet.SetBet(SlotMachine.MaxBet);
            slotCabinet.FreeSpin = true;
            slotCabinet.ForcedHits = ShowcaseHits;
            slotCabinet.LeverHighlighted = true;
            slotCabinet.LeverPulled -= OnShowcaseLever;
            slotCabinet.LeverPulled += OnShowcaseLever;
        }

        private void OnShowcaseLever()
        {
            slotCabinet.LeverPulled -= OnShowcaseLever;
            slotCabinet.LeverHighlighted = false;
            _showcaseLeverPulled = true;
            _showcaseBetReset = true;
        }

        private bool _showcaseBetReset;

        // 見せ場の回転（揃いの通知まで）が終わったら賭けを1枚に戻す（spec 015 FR-003）。回転中の SetBet は効かないので待つ。
        private void ResetBetAfterShowcase()
        {
            if (!_showcaseBetReset || slotCabinet.IsSpinning)
            {
                return;
            }

            _showcaseBetReset = false;
            slotCabinet.SetBet(SlotMachine.MinBet);
        }

        // ステージを始め直したら見せ場の途中の状態を消す（やり直しで見せ場がもう一度起きる、FR-033）。
        private void ResetShowcase()
        {
            slotCabinet.LeverPulled -= OnShowcaseLever;
            _showcaseBetReset = false;
            slotCabinet.FreeSpin = false;
            slotCabinet.ForcedHits = null;
            slotCabinet.LeverHighlighted = false;
            _showcaseLeverPulled = false;
        }

        private void Update()
        {
            if (Run == null)
            {
                return;
            }

            ResetBetAfterShowcase();
            StepBossEntrance();
            if (IsShowingVictory)
            {
                _victoryElapsed += Time.unscaledDeltaTime;
                if (AutoContinueVictory) ContinueFromVictory();
            }
            else if (IsAlignTurn)
            {
                // 揃いのターン（spec 017 FR-001）: 戦闘は止め、効果の待ちだけ進める。ヒットストップが重なっても待ちは止めない。
                if (IsHitStopping && Time.timeScale > 0f) _hitStopLeft -= Time.unscaledDeltaTime;
                StepAlignTurn();
            }
            else if (IsHitStopping)
            {
                // ヒットストップ（spec 003 D-05）: 戦闘だけを止める。Time.timeScale は触らないのでスロットと操作は動く。
                // 実時間で減らすが、一時停止中（timeScale 0）は減らさない。
                if (Time.timeScale > 0f) _hitStopLeft -= Time.unscaledDeltaTime;
            }
            else if (EnteringBoss == null)
            {
                Run.Advance(_clock.Advance(Time.deltaTime));
                FindEnteringBoss();
                if (Run.Phase == WavePhase.Completed && !_completionReported)
                    ShowVictory();
            }

            // 勝利の帯・リザルトの間は時間が止まるので、縁の光を残さない。
            if (EdgeFlash.IsFlashing && (IsShowingVictory || IsFinished)) EdgeFlash.Hide();

            if (_slotLocked != IsSlotInputBlocked)
            {
                UpdateSlotLock();
            }

            ApplyTimeScale();
        }

        // ボスが出たら、ステージに1回だけ登場の演出を始める（spec 034 FR-007）。
        // 出現は戦闘を進めたときにだけ起きるので、揃いのターンの途中では始まらない（FR-006）。
        private void FindEnteringBoss()
        {
            if (_bossEntered || Run.Phase != WavePhase.Fighting) return;
            var enemies = Field.Enemies;
            for (var i = 0; i < enemies.Count; i++)
            {
                if (!enemies[i].IsBoss) continue;
                _bossEntered = true;
                EnteringBoss = enemies[i];
                BossEntranceTime = 0f;
                return;
            }
        }

        // 倍速・配置中のスローに関係なく同じ長さで見せる。演出中に揃ったら揃いの効果は並んで進み、戦闘は両方が終わってから動く。
        private void StepBossEntrance()
        {
            if (EnteringBoss == null) return;
            if (Run.Phase != WavePhase.Fighting)
            {
                EnteringBoss = null;
                return;
            }

            if (Time.timeScale > 0f) BossEntranceTime += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            if (BossEntranceTime >= BattlePresentationTiming.BossEntrance) EnteringBoss = null;
        }

        // 赤7の息吹が爆発した（spec 003 FR-002）: 戦闘を一瞬止め、表示へ知らせる。
        private void OnRedStruck()
        {
            _hitStopLeft = Mathf.Max(_hitStopLeft, hitStopSeconds);
            RedStruck?.Invoke();
        }

        // 白7で盤面が凍りついた（spec 004 FR-002）: 戦闘を一瞬止め、表示へ知らせる。赤7と重なったら長いほうを残す。
        private void OnWhiteFroze()
        {
            _hitStopLeft = Mathf.Max(_hitStopLeft, blueHitStopSeconds);
            WhiteFroze?.Invoke();
        }

        // 緑7の光の柱が立った（spec 005 FR-001）: 表示へ知らせるだけ（揺れ・ヒットストップなし、FR-003）。
        private void OnGreenHealed() => GreenHealed?.Invoke();

        // 黄7の毒の沼が弾けた・毒のダメージが入った（spec 006）: 表示へ知らせるだけ（ヒットストップなし、FR-002）。
        private void OnYellowBurst() => YellowBurst?.Invoke();

        // バーの闘気が爆発した・味方が攻撃した（spec 007）: 表示へ知らせるだけ（ヒットストップなし、FR-002）。
        private void OnBarBurst() => BarBurst?.Invoke();

        // 青7の攻撃速度アップが始まった（spec 023）: 表示へ知らせるだけ。
        private void OnBlueSped() => BlueSped?.Invoke();

        private void OnUnitAttacked(BattleUnit unit, BattleEnemy enemy) => UnitAttacked?.Invoke(unit, enemy);

        // コインの金貨が吸い込まれた・敵を倒した（spec 009）: 表示へ知らせるだけ（ヒットストップなし、FR-002）。
        private void OnCoinGained() => CoinGained?.Invoke();

        private void OnEnemyDefeated(BattleEnemy enemy, int money, int coins) => EnemyDefeated?.Invoke(enemy, money, coins);

        private void OnPoisonTicked() => PoisonTicked?.Invoke();

        private void OnBaseReached(GridPoint cell)
        {
            BaseFlashUntil = Time.unscaledTime + BattlePresentationTiming.BaseFlash;
            EdgeFlash.Play();
        }

        private static CsvTable Parse(string fileName, TextAsset asset)
        {
            if (asset == null)
            {
                throw new InvalidOperationException($"{fileName} が設定されていない");
            }

            return CsvParser.Parse(fileName, asset.text);
        }
    }
}
