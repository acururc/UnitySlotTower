#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnitySlotTower.Battle;
using UnitySlotTower.Core.Battle;
using UnitySlotTower.Core.Run;
using UnitySlotTower.Core.Simulation;
using UnitySlotTower.Core.Slot;
using UnitySlotTower.Flow;
using UnitySlotTower.Slot;

namespace UnitySlotTower.Automation
{
    // Opt-in diagnostic for development players: "-automationTour <absolute png>" plays stage 1 to its result
    // and goes on to stage 2 through the reward choice. With "-automationTourEntrances" it only shows how enemies enter stages 3-8,
    // so the two parts can run at the same time.
    // Numbered images are written beside the given png, which is written last. Play logs are not recorded.
    public sealed class PlayerTour : MonoBehaviour
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private string _output;
        private int _shots;
        private RunController _run;
        private BattleController _battle;
        private SlotCabinet _cabinet;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Initialize()
        {
            if (Application.isEditor) return;
            var arguments = Environment.GetCommandLineArgs();
            var index = Array.IndexOf(arguments, "-automationTour");
            if (index < 0) return;
            if (index + 1 >= arguments.Length || !Path.IsPathRooted(arguments[index + 1]))
            {
                Debug.LogError("-automationTour requires an absolute PNG path.");
                Application.Quit(2);
                return;
            }

            PlayRecorder.Disabled = true;
            Application.runInBackground = true;
            var owner = new GameObject("SlotTower Tour Automation");
            DontDestroyOnLoad(owner);
            owner.AddComponent<PlayerTour>()._output = arguments[index + 1];
        }

        private void OnEnable() => Application.logMessageReceived += OnLog;
        private void OnDisable() => Application.logMessageReceived -= OnLog;

        private void OnLog(string message, string stackTrace, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) Application.Quit(1);
        }

        private IEnumerator Start()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_output));
            RunController.RandomOverride = new SeededRandom(1);
            SlotCabinet.RandomOverride = new SeededRandom(101);
            yield return SceneManager.LoadSceneAsync(GameSession.GameScene);
            _run = FindAnyObjectByType<RunController>();
            _battle = FindAnyObjectByType<BattleController>();
            _cabinet = FindAnyObjectByType<SlotCabinet>();
            yield return Wait(() => _battle.Run != null, 10f, "stage 1");
            RunController.RandomOverride = null;
            SlotCabinet.RandomOverride = null;

            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-automationTourEntrances") >= 0)
            {
                yield return LaterEntrances();
                yield return Finish();
                yield break;
            }

            yield return Entrance();
            // The first wave is beaten by the forced triple hit, as in the real game.
            yield return Wait(() => _cabinet.LeverHighlighted, 30f, "showcase");
            Pull();
            yield return Wait(() => _battle.Field.ShowcaseFinished && !_cabinet.IsSpinning && !_battle.IsAlignTurn, 40f, "showcase end");
            yield return Shoot("showcase-end");
            _run.State.Money.Add(3000);
            yield return Place("tank", 6, 2);
            yield return Place("sword", 5, 2);
            yield return Place("archer", 7, 1);
            yield return Place("buffer", 6, 3);

            yield return Wait(() => !_cabinet.InputLocked && !_cabinet.IsSpinning, 20f, "lever");
            _cabinet.SetBet(SlotMachine.MaxBet);
            _cabinet.FreeSpin = true;
            _cabinet.ForcedHits = new[] { new SlotLineHit(0, SlotSymbol.Blue7) };
            Pull();
            yield return Wait(() => _battle.Field.Effects.IsSpeedUp && !_battle.IsAlignTurn, 20f, "attack speed");
            for (var i = 0; i < 4; i++)
            {
                yield return new WaitForSecondsRealtime(0.2f);
                yield return Shoot("speed");
            }

            Time.timeScale = 4f;
            yield return Wait(() => _battle.IsShowingVictory, 60f, "victory");
            Time.timeScale = 1f;
            yield return Wait(() => _battle.CanContinueFromVictory, 10f, "result");
            yield return new WaitForSecondsRealtime(0.5f);
            Debug.Log("[SlotTower Automation] Result: " + FindAnyObjectByType<StageSummaryView>().Text);
            yield return Shoot("result");

            _battle.ContinueFromVictory();
            yield return new WaitForSecondsRealtime(1.5f);
            yield return Shoot("reward");
            _run.RewardScreen.Choose(0);
            yield return Wait(() => _run.State.StageIndex == 2 && _battle.IsInIntro, 10f, "stage 2");
            yield return Entrance();

            yield return Finish();
        }

        private IEnumerator LaterEntrances()
        {
            _run.State.AdvanceStage();
            while (_run.State.StageIndex < _battle.StageCount)
            {
                _run.State.AdvanceStage();
                typeof(RunController).GetMethod("BeginStage", Private).Invoke(_run, null);
                yield return Entrance();
            }
        }

        private IEnumerator Finish()
        {
            yield return Shoot(null);
            Debug.Log("[SlotTower Automation] Tour finished");
            Application.Quit(0);
        }

        // Walking in from off screen, half way, and just after the first enemy joined the battle.
        private IEnumerator Entrance()
        {
            var actors = FindAnyObjectByType<BattleActorsView>();
            var name = "stage" + _run.State.StageIndex;
            yield return Wait(() => actors.WalkerCount > 0, 30f, name + " walker");
            var start = actors.NearestWalkerCells;
            yield return Shoot(name + "-a");
            yield return Wait(() => actors.WalkerCount == 0 || actors.NearestWalkerCells < start * 0.5f, 30f, name + " half way");
            yield return Shoot(name + "-b");
            yield return Wait(() => _battle.Field.Enemies.Count > 0, 30f, name + " enemy");
            yield return new WaitForSecondsRealtime(0.3f);
            yield return Shoot(name + "-c");
        }

        private void Pull()
        {
            var before = _cabinet.SpinCount;
            typeof(SlotCabinet).GetMethod("OnLever", Private).Invoke(_cabinet, null);
            Require(_cabinet.SpinCount == before + 1, "lever did not start a spin");
        }

        private IEnumerator Place(string unit, int x, int y)
        {
            var deployment = _battle.Deployment;
            var result = SummonResult.CoolingDown;
            yield return Wait(() => (result = deployment.Select(unit)) != SummonResult.CoolingDown, 60f, "select " + unit);
            Require(result == SummonResult.Summoned, $"select {unit}: {result}");
            deployment.SetCursor(new GridPoint(x, y));
            Require(deployment.ChooseCell(), $"cell {unit} {x},{y}");
            deployment.SetFacing(Facing.Left);
            result = deployment.Confirm();
            Require(result == SummonResult.Summoned, $"confirm {unit}: {result}");
        }

        private IEnumerator Wait(Func<bool> condition, float seconds, string what)
        {
            var limit = Time.realtimeSinceStartup + seconds;
            while (!condition())
            {
                Require(_battle.Run == null || _battle.Run.Phase != WavePhase.GameOver, "game over while waiting: " + what);
                Require(Time.realtimeSinceStartup < limit, "timed out: " + what);
                yield return null;
            }
        }

        private static void Require(bool ok, string what)
        {
            if (!ok) throw new InvalidOperationException("Tour failed: " + what);
        }

        private IEnumerator Shoot(string name)
        {
            yield return new WaitForEndOfFrame();
            var image = ScreenCapture.CaptureScreenshotAsTexture();
            var path = name == null ? _output : Path.Combine(Path.GetDirectoryName(_output), $"{++_shots:00}-{name}.png");
            File.WriteAllBytes(path, image.EncodeToPNG());
            Destroy(image);
        }
    }
}
#endif
