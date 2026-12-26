using System;
using System.Collections.Generic;
using UnityEngine;
using UnitySlotTower.Battle;
using UnitySlotTower.Core.Battle;
using UnitySlotTower.Core.Run;
using UnitySlotTower.Core.Simulation;
using UnitySlotTower.Slot;

namespace UnitySlotTower.Flow
{
    /// <summary>
    /// ゲーム1回分の進行（spec 002 FR-101）。<see cref="RunState"/> を作り、ステージ1から最後のステージまで順に
    /// <see cref="BattleController.BeginStage"/> で戦わせる。ステージをクリアすると勝利の帯の後で次のステージへ進む
    /// （<see cref="BattleController.NodeCompleted"/>）。最後のステージのクリアとライフ0はリザルト（<see cref="ResultScreen"/>）が拾う。
    /// リトライは Game の再読み込みで作り直す。
    /// </summary>
    [DefaultExecutionOrder(-20)]
    public sealed class RunController : MonoBehaviour
    {
        [SerializeField] private BattleController battle;
        [Tooltip("コインを RunState と共有するスロット筐体。")]
        [SerializeField] private SlotCabinet slotCabinet;
        [Tooltip("ステージクリアの報酬の3択（spec 019）。なければ報酬なしで次のステージへ進む。")]
        [SerializeField] private RewardChoiceScreen rewardScreen;

        /// <summary>報酬の3択で出す札の数（spec 019 FR-301）。</summary>
        public const int RewardChoiceCount = 3;

        /// <summary>テスト用: true なら報酬の3択を出さずにすぐ次のステージへ進む。</summary>
        public static bool SkipRewardChoice { get; set; }

        /// <summary>テスト用: 報酬の抽選と出現のパターンの選択に使う乱数。null なら時刻のシード（spec 019 G-06）。</summary>
        public static IRandom RandomOverride { get; set; }

        /// <summary>報酬の3択の画面（なければ null）。</summary>
        public RewardChoiceScreen RewardScreen => rewardScreen;

        /// <summary>ゲーム1回分の状態。Start まで null。</summary>
        public RunState State { get; private set; }

        // プレイの記録（spec 038）。記録しないとき（自動テスト・撮影）は null。
        private PlayRecorder _recorder;
        private IReadOnlyList<RunReward> _choices;
        private bool _retrying;

        /// <summary>ステージを始めた（引数はステージの番号）。</summary>
        public event Action<int> StageBegan;

        private void Start()
        {
            if (battle == null || slotCabinet == null || slotCabinet.Wallet == null)
            {
                Debug.LogError("戦闘の進行かスロット筐体がない", this);
                enabled = false;
                return;
            }

            try
            {
                battle.Initialize();
                // コインは筐体と共有し、召喚・強化は所持金で払う（plan 16.2）。
                State = new RunState(battle.Config, battle.UpgradeTable, slotCabinet.Rules, battle.RewardTable,
                    RandomOverride ?? new SeededRandom((ulong)DateTime.UtcNow.Ticks));
                slotCabinet.UseWallet(State.Coins);
                slotCabinet.WeightBonus = State.Rewards.WeightBonus;
                State.SymbolWeight = slotCabinet.DrawWeight;
                battle.NodeCompleted += OnStageCompleted;
                _recorder = PlayRecorder.Attach(gameObject, battle, slotCabinet, State);
                BeginStage();
            }
            catch (Exception e)
            {
                Debug.LogException(e, this);
                battle.enabled = false;
                enabled = false;
            }
        }

        private void OnDestroy()
        {
            if (battle != null)
            {
                battle.NodeCompleted -= OnStageCompleted;
            }
        }

        // 最後以外のステージをクリアして勝利の帯が消えた。図柄の強化の3択を出し、選んだら次のステージへ（spec 019 FR-301、G-11）。
        // 持ち越す状態はそのまま（FR-105）。
        private void OnStageCompleted()
        {
            var choices = SkipRewardChoice || rewardScreen == null
                ? Array.Empty<RunReward>()
                : State.DrawRewards(RewardChoiceCount);
            if (choices.Count == 0)
            {
                AdvanceStage();
                return;
            }

            _choices = choices;
            rewardScreen.Open(choices, State.Rewards, OnRewardChosen);
        }

        private void OnRewardChosen(RunReward reward)
        {
            if (_recorder != null) _recorder.RewardChosen(_choices, reward);
            State.ApplyReward(reward);
            AdvanceStage();
        }

        private void AdvanceStage()
        {
            State.AdvanceStage();
            BeginStage();
        }

        /// <summary>
        /// ゲームオーバーから、いまのステージを始めからやり直す（spec 010 FR-201・FR-203）。ライフ・所持金・コイン・強化を
        /// ステージ開始時の値に戻し、同じシーンでステージを始め直す。
        /// </summary>
        public void RetryStage()
        {
            State.RestoreStageStart();
            _retrying = true;
            BeginStage();
        }

        /// <summary>
        /// 一時停止中に、いまのステージを始めからやり直す（2026-12-26 ユーザー）。回っているスロットはやめる。戻すものは <see cref="RetryStage"/> と同じ。
        /// </summary>
        public void RestartFromPause()
        {
            if (State == null || !battle.IsPaused || (battle.Run.Phase != WavePhase.Intro && battle.Run.Phase != WavePhase.Fighting))
            {
                return;
            }

            slotCabinet.CancelSpin();
            battle.SetPaused(false);
            RetryStage();
        }

        private void BeginStage()
        {
            // 持ち越した所持金で何も置けないまま始まらないよう補う（spec 031 FR-009）。
            State.EnsureMoney(battle.MinMoney(State.StageIndex));
            State.RecordStageStart();
            battle.BeginStage(State);
            if (_recorder != null) _recorder.StageStarted(_retrying);
            _retrying = false;
            StageBegan?.Invoke(State.StageIndex);
        }
    }
}
