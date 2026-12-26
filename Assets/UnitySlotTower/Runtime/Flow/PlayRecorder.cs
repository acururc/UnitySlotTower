using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnitySlotTower.Battle;
using UnitySlotTower.Core.Battle;
using UnitySlotTower.Core.Run;
using UnitySlotTower.Core.Simulation;
using UnitySlotTower.Slot;

namespace UnitySlotTower.Flow
{
    /// <summary>
    /// 人がどう遊んだかを PC の中のファイルに残す（spec 038）。<see cref="RunController"/> が1周の始めに自分へ付ける。
    /// 戦闘の状態を毎フレーム前と比べて違いを書くだけで、ゲームの動きは変えない。集計は scripts/playlog/Get-PlayLogSummary.ps1。
    /// </summary>
    public sealed class PlayRecorder : MonoBehaviour
    {
        /// <summary>true なら記録しない（自動テストと撮影、FR-001）。Play のたびに false へ戻す。</summary>
        public static bool Disabled { get; set; }

        /// <summary>テスト用: 保存先。null なら <c>persistentDataPath/PlayLogs</c>。</summary>
        public static string DirectoryOverride { get; set; }

        private struct Seen
        {
            public long SpawnTick;
            public int Frame;
        }

        private BattleController _battle;
        private SlotCabinet _cabinet;
        private RunState _state;
        private PlayLogFile _log;
        private BattleNodeRun _run;
        private Battlefield _field;
        private WavePhase _phase;
        private bool _paused;
        private int _speed;
        private int _life;
        private int _wave;
        private long _nextSnapshot;
        private readonly HashSet<BattleUnit> _units = new HashSet<BattleUnit>();
        private readonly List<BattleUnit> _goneUnits = new List<BattleUnit>();
        private readonly Dictionary<BattleEnemy, Seen> _enemies = new Dictionary<BattleEnemy, Seen>();
        private readonly List<BattleEnemy> _goneEnemies = new List<BattleEnemy>();
        private readonly Dictionary<string, int> _levels = new Dictionary<string, int>();
        private readonly SortedDictionary<string, int> _counts = new SortedDictionary<string, int>(System.StringComparer.Ordinal);

        /// <summary>いま書いているファイル（書けていなければ null）。</summary>
        public string FilePath => _log?.FilePath;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Disabled = false;
            DirectoryOverride = null;
        }

        /// <summary>記録を始める。記録しないときは null。</summary>
        public static PlayRecorder Attach(GameObject host, BattleController battle, SlotCabinet cabinet, RunState state)
        {
            if (Disabled) return null;
            var recorder = host.AddComponent<PlayRecorder>();
            recorder._battle = battle;
            recorder._cabinet = cabinet;
            recorder._state = state;
            recorder._log = new PlayLogFile(DirectoryOverride ?? Path.Combine(Application.persistentDataPath, "PlayLogs"));
            cabinet.LeverPulled += recorder.OnLeverPulled;
            cabinet.LeverRefused += recorder.OnLeverRefused;
            battle.EnemyDefeated += recorder.OnEnemyDefeated;
            recorder._log.Begin("run").Add("version", Application.version).Add("editor", Application.isEditor).End();
            return recorder;
        }

        private void OnDestroy()
        {
            if (_cabinet != null)
            {
                _cabinet.LeverPulled -= OnLeverPulled;
                _cabinet.LeverRefused -= OnLeverRefused;
            }

            if (_battle != null) _battle.EnemyDefeated -= OnEnemyDefeated;
            if (_field != null) _field.UnitFell -= OnUnitFell;
            if (_log == null) return;
            if (_run != null) Begin("close").Add("phase", _run.Phase.ToString()).End();
            _log.Dispose();
        }

        /// <summary>ステージを始めた直後（やり直しなら retry）。</summary>
        public void StageStarted(bool retry)
        {
            if (_field != null) _field.UnitFell -= OnUnitFell;
            _run = _battle.Run;
            _field = _run.Field;
            _field.UnitFell += OnUnitFell;
            _phase = _run.Phase;
            _paused = _battle.IsPaused;
            _speed = _battle.BattleSpeed;
            _life = _state.Life;
            _wave = 0;
            _nextSnapshot = 0;
            _units.Clear();
            _enemies.Clear();
            _levels.Clear();
            foreach (var unit in _battle.Units.All) _levels[unit.Id] = _state.Upgrades.Level(unit.Id);
            Begin("stage").Add("retry", retry).Add("pattern", _field.Waves.Schedule.Pattern).Add("waves", _field.Waves.WaveCount)
                .Add("money", _state.Money.Coins).Add("coins", _state.Coins.Coins).Add("life", _state.Life)
                .Add("levels", Levels()).End();
        }

        /// <summary>3択の札を選んだ。</summary>
        public void RewardChosen(IReadOnlyList<RunReward> choices, RunReward chosen) =>
            Begin("reward").Add("choices", string.Join(" ", choices.Select(c => c.Id))).Add("chosen", chosen.Id).End();

        private void LateUpdate()
        {
            if (_run == null || _run != _battle.Run) return;
            if (_battle.IsPaused != _paused)
            {
                _paused = _battle.IsPaused;
                Begin(_paused ? "pause" : "resume").End();
            }

            if (_battle.BattleSpeed != _speed)
            {
                _speed = _battle.BattleSpeed;
                Begin("speed").Add("speed", _speed).End();
            }

            if (_field.Waves.StartedWaves != _wave)
            {
                _wave = _field.Waves.StartedWaves;
                Begin("wave").End();
            }

            CompareUnits();
            CompareLevels();
            CompareEnemies();
            if (_state.Life != _life)
            {
                Begin("damage").Add("lost", _life - _state.Life).Add("life", _state.Life).End();
                _life = _state.Life;
            }

            if (_run.Phase == WavePhase.Fighting && _field.Tick >= _nextSnapshot)
            {
                _nextSnapshot = _field.Tick + SimulationClock.StepsPerSecond;
                Begin("sec").Add("enemies", EnemyCounts()).Add("money", _state.Money.Coins).Add("coins", _state.Coins.Coins)
                    .Add("life", _state.Life).Add("units", _field.Units.Count).End();
            }

            if (_run.Phase != _phase)
            {
                _phase = _run.Phase;
                if (_phase == WavePhase.Completed || _phase == WavePhase.GameOver)
                {
                    Begin("end").Add("win", _phase == WavePhase.Completed).Add("money", _state.Money.Coins)
                        .Add("coins", _state.Coins.Coins).Add("life", _state.Life).End();
                }
            }
        }

        private void CompareUnits()
        {
            var units = _field.Units;
            for (var i = 0; i < units.Count; i++)
            {
                if (_units.Add(units[i])) Unit("place", units[i]);
            }

            if (_units.Count == units.Count) return;
            // 倒れた味方は OnUnitFell で外してあるので、残りは下げた味方。
            _goneUnits.Clear();
            foreach (var unit in _units)
            {
                if (!units.Contains(unit)) _goneUnits.Add(unit);
            }

            foreach (var unit in _goneUnits)
            {
                _units.Remove(unit);
                Unit("retreat", unit);
            }
        }

        private void CompareLevels()
        {
            var all = _battle.Units.All;
            for (var i = 0; i < all.Count; i++)
            {
                var level = _state.Upgrades.Level(all[i].Id);
                if (level == _levels[all[i].Id]) continue;
                _levels[all[i].Id] = level;
                Begin("upgrade").Add("unit", all[i].Id).Add("level", level)
                    .Add("cost", _battle.UpgradeTable.Get(all[i].Id, level).Cost).End();
            }
        }

        // 倒した敵は OnEnemyDefeated で外してあるので、いなくなった残りは本拠地に入った敵。
        private void CompareEnemies()
        {
            var enemies = _field.Enemies;
            for (var i = 0; i < enemies.Count; i++)
            {
                var spawn = _enemies.TryGetValue(enemies[i], out var seen) ? seen.SpawnTick : _field.Tick;
                _enemies[enemies[i]] = new Seen { SpawnTick = spawn, Frame = Time.frameCount };
            }

            if (_enemies.Count == enemies.Count) return;
            _goneEnemies.Clear();
            foreach (var pair in _enemies)
            {
                if (pair.Value.Frame != Time.frameCount) _goneEnemies.Add(pair.Key);
            }

            foreach (var enemy in _goneEnemies)
            {
                Begin("leak").Add("enemy", enemy.Definition.Id).Add("hp", enemy.Hp).End();
                _enemies.Remove(enemy);
            }
        }

        private void OnUnitFell(BattleUnit unit)
        {
            if (_units.Add(unit)) Unit("place", unit);
            _units.Remove(unit);
            Unit("fell", unit);
        }

        // slot: 揃いのターン中に倒れた（スロットの効果で倒した）。毒の続きのダメージはふつうの戦闘に数える。
        private void OnEnemyDefeated(BattleEnemy enemy, int money, int coins)
        {
            if (_run == null) return;
            var lived = _enemies.TryGetValue(enemy, out var seen) ? (_field.Tick - seen.SpawnTick) / (double)SimulationClock.StepsPerSecond : 0;
            _enemies.Remove(enemy);
            Begin("kill").Add("enemy", enemy.Definition.Id).Add("lived", lived).Add("walked", enemy.Distance)
                .Add("slot", _battle.IsAlignTurn).Add("showcase", enemy.FromShowcase).Add("money", money).Add("coins", coins).End();
        }

        private void OnLeverPulled()
        {
            if (_run == null) return;
            var hits = _cabinet.Hits;
            Begin("spin").Add("bet", _cabinet.SpinBet).Add("showcase", _field.IsShowcasePending).Add("enemies", _field.Enemies.Count)
                .Add("coins", _state.Coins.Coins).Add("hits", hits == null ? "" : string.Join(" ", hits.Select(h => h.Symbol))).End();
        }

        private void OnLeverRefused()
        {
            if (_run != null) Begin("nocoin").End();
        }

        private void Unit(string kind, BattleUnit unit) =>
            Begin(kind).Add("unit", unit.Definition.Id).Add("x", unit.Cell.X).Add("y", unit.Cell.Y)
                .Add("facing", unit.Facing.ToString()).Add("money", _state.Money.Coins).End();

        // どの行にも: ステージ・ウェーブ・戦闘の経過秒（t）・起動してからの実時間（real）。
        private PlayLogFile Begin(string kind) =>
            _log.Begin(kind).Add("stage", _battle.StageNumber).Add("wave", _field == null ? 0 : _field.Waves.StartedWaves)
                .Add("t", _field == null ? 0 : _field.Tick / (double)SimulationClock.StepsPerSecond)
                .Add("real", Time.realtimeSinceStartupAsDouble);

        private string Levels() => string.Join(" ", _levels.Select(p => p.Key + ":" + p.Value));

        private string EnemyCounts()
        {
            _counts.Clear();
            foreach (var enemy in _field.Enemies)
            {
                _counts.TryGetValue(enemy.Definition.Id, out var count);
                _counts[enemy.Definition.Id] = count + 1;
            }

            return string.Join(" ", _counts.Select(p => p.Key + ":" + p.Value));
        }
    }
}
