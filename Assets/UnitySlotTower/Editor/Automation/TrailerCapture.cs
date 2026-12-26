using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Unity.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnitySlotTower.Battle;
using UnitySlotTower.Core.Battle;
using UnitySlotTower.Core.Run;
using UnitySlotTower.Core.Simulation;
using UnitySlotTower.Core.Slot;
using UnitySlotTower.Flow;
using UnitySlotTower.Slot;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

namespace UnitySlotTower.Editor.Automation
{
    /// <summary>
    /// 紹介映像の素材を撮る。Play 中に <see cref="Begin"/> を呼ぶと、台本（1行1命令のテキスト）どおりに実際のゲームを動かし、
    /// 時間を 1/60 秒に固定して画面を1コマずつ ffmpeg へ渡す（描画が遅くてもコマ落ちしない）。効果音も同じ時間で録り、
    /// リールの停止・揃い・効果の時刻を書き出す。ゲームのデータや設定は変えない。
    /// </summary>
    internal static class TrailerCapture
    {
        private const int Fps = 60;
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        private static string _status = "idle";
        private static readonly HashSet<string> Seen = new HashSet<string>(); // 最後にレバーを引いてからの出来事

        /// <summary>いまの状態。出力フォルダの status.txt にも書く（撮影中は Editor への問い合わせが間に合わないことがあるため）。</summary>
        public static string Status
        {
            get => _status;
            private set
            {
                _status = value;
                if (_folder != null) File.WriteAllText(Path.Combine(_folder, "status.txt"), value);
            }
        }

        private static string _folder;
        private static string _ffmpeg;
        private static int _width;
        private static RunController _run;
        private static BattleController _battle;
        private static SlotCabinet _cabinet;
        private static Recorder _recorder;
        private static GridPoint _cursor;

        /// <summary>台本を実行する。<paramref name="width"/> は撮る幅（px、3:4）。Game ビューの大きさを一時的に変え、終わったら戻す。</summary>
        public static string Begin(string scriptPath, string outputFolder, string ffmpegPath, int width)
        {
            if (!Application.isPlaying) return "Play 中ではない";
            if (Status.StartsWith("running", StringComparison.Ordinal)) return "撮影中: " + Status;
            _folder = outputFolder;
            _ffmpeg = ffmpegPath;
            _width = width;
            Directory.CreateDirectory(outputFolder);
            var host = new GameObject("Trailer Capture");
            Object.DontDestroyOnLoad(host);
            Status = "running";
            host.AddComponent<LayoutElement>().StartCoroutine(Guard(Execute(File.ReadAllLines(scriptPath)), host));
            return "started";
        }

        private static IEnumerator Guard(IEnumerator routine, GameObject host)
        {
            var background = Application.runInBackground;
            Application.runInBackground = true;
            var view = new GameViewSize(_width, _width * 4 / 3);
            yield return null;
            yield return null;
            Time.captureFramerate = Fps;
            AudioRenderer.Start();
            var stack = new Stack<IEnumerator>();
            stack.Push(routine);
            string error = null;
            while (stack.Count > 0)
            {
                object current;
                try
                {
                    if (!stack.Peek().MoveNext())
                    {
                        stack.Pop();
                        continue;
                    }

                    current = stack.Peek().Current;
                }
                catch (Exception e)
                {
                    error = e.ToString();
                    break;
                }

                if (current is IEnumerator inner)
                {
                    stack.Push(inner);
                    continue;
                }

                if (current != null)
                {
                    yield return current;
                    continue;
                }

                // 1コマ進める。録画中でなくても音は毎コマ取り出す（溜めると後の録音がずれる）。
                yield return new WaitForEndOfFrame();
                try
                {
                    Frame();
                }
                catch (Exception e)
                {
                    error = e.ToString();
                    break;
                }
            }

            _recorder?.Dispose();
            _recorder = null;
            AudioRenderer.Stop();
            Time.captureFramerate = 0;
            Time.timeScale = 1f;
            Application.runInBackground = background;
            view.Dispose();
            Status = error == null ? "done" : "error: " + error;
            Debug.Log("[Trailer] " + Status);
            Object.Destroy(host);
        }

        private static void Frame()
        {
            var samples = AudioRenderer.GetSampleCountForCaptureFrame();
            var channels = AudioSettings.speakerMode == AudioSpeakerMode.Mono ? 1 : 2;
            using var audio = new NativeArray<float>(samples * channels, Allocator.Temp);
            AudioRenderer.Render(audio);
            _recorder?.Write(audio, channels);
        }

        private static IEnumerator Execute(string[] lines)
        {
            for (var n = 0; n < lines.Length; n++)
            {
                var line = lines[n].Split('#')[0].Trim();
                if (line.Length == 0) continue;
                Status = $"running {n + 1}/{lines.Length} {line}";
                var a = line.Split(' ').Where(x => x.Length > 0).ToArray();
                switch (a[0])
                {
                    case "load":
                        yield return Load(a.Length > 1 ? ulong.Parse(a[1]) : 1);
                        break;
                    case "title":
                        yield return SceneManager.LoadSceneAsync(GameSession.TitleScene);
                        MuteBgm();
                        break;
                    case "stage":
                        while (_run.State.StageIndex < int.Parse(a[1])) _run.State.AdvanceStage();
                        typeof(RunController).GetMethod("BeginStage", Private).Invoke(_run, null);
                        break;
                    case "intro":
                        while (_battle.IsInIntro) yield return null;
                        break;
                    case "wait":
                        for (var i = Mathf.RoundToInt(F(a[1]) * Fps); i > 0; i--) yield return null;
                        break;
                    case "ff":
                        // 録画しない間の早送り（ゲーム内の秒）。
                        Time.timeScale = 6f;
                        for (var end = Time.time + F(a[1]); Time.time < end;) yield return null;
                        Time.timeScale = 1f;
                        break;
                    case "slow":
                        // コマ数を落とさずに遅くする（編集での引き伸ばしだとカクつくため）。
                        Time.timeScale = F(a[1]);
                        break;
                    case "mark":
                        // 指定した出来事が起きるコマまで待つ。
                        for (var i = Mathf.RoundToInt(F(a[2]) * Fps); i > 0 && !Seen.Contains(a[1]); i--) yield return null;
                        Require(Seen.Contains(a[1]), line);
                        break;
                    case "ffuntil":
                        Time.timeScale = 6f;
                        yield return Until(a[1], F(a[2]));
                        Time.timeScale = 1f;
                        break;
                    case "defend":
                        // ボスが出るまで、スロットを回しながら早送りで守る。
                        Time.timeScale = 6f;
                        var nextSpin = Time.time;
                        for (var end = Time.time + F(a[1]); Time.time < end && !_battle.Field.Enemies.Any(e => e.Definition.Id == "final_boss");)
                        {
                            Require(_battle.Run.Phase != WavePhase.GameOver, line + " game over");
                            var ready = new[] { SlotSymbol.Red7, SlotSymbol.White7, SlotSymbol.Yellow7, SlotSymbol.Bar, SlotSymbol.Blue7, SlotSymbol.Green7 }
                                .Where(x => _battle.Field.Effects.CanRoll(x)).Take(3).Select((x, i) => $"{x}:{i - 1}").ToArray();
                            if (ready.Length > 0 && Time.time >= nextSpin && !_cabinet.InputLocked && !_cabinet.IsSpinning)
                            {
                                Spin(ready, line);
                                nextSpin = Time.time + 24f;
                            }

                            yield return null;
                        }

                        while (_cabinet.IsSpinning || _battle.IsAlignTurn) yield return null;
                        Time.timeScale = 1f;
                        break;
                    case "upgrade":
                        // 後半のステージの準備。それまでのステージで払っているはずの額なので、所持金は変えない。
                        var money = _run.State.Money.Coins;
                        _run.State.Money.Add(50000);
                        for (var i = int.Parse(a[2]); i > 0; i--)
                        {
                            var upgraded = _battle.Deployment.Upgrade(a[1]);
                            Require(upgraded == UpgradeResult.Upgraded, line + " " + upgraded);
                        }

                        _run.State.Money.TrySpend(_run.State.Money.Coins - money);

                        break;
                    case "until":
                        yield return Until(a[1], a.Length > 2 ? F(a[2]) : 20f);
                        break;
                    case "money":
                        _run.State.Money.Add(int.Parse(a[1]));
                        break;
                    case "coins":
                        _run.State.Coins.Add(int.Parse(a[1]));
                        break;
                    case "place":
                        // 召喚の待ち時間はゲームどおり待つ。
                        for (var i = 0; i < 30 * Fps && _battle.Deployment.Select(a[1]) == SummonResult.CoolingDown; i++) yield return null;
                        _battle.Deployment.Cancel();
                        Place(a[1], int.Parse(a[2]), int.Parse(a[3]), a.Length > 4 ? a[4] : "Right");
                        break;
                    case "placing":
                        var picked = _battle.Deployment.Select(a[1]);
                        Require(picked == SummonResult.Summoned, line + " " + picked);
                        _cursor = new GridPoint(int.Parse(a[2]), int.Parse(a[3]));
                        _battle.Deployment.SetCursor(_cursor);
                        break;
                    case "cursor":
                        _cursor = new GridPoint(int.Parse(a[1]), int.Parse(a[2]));
                        _battle.Deployment.SetCursor(_cursor);
                        break;
                    case "choose":
                        _battle.Deployment.SetCursor(_cursor);
                        Require(_battle.Deployment.ChooseCell(), line + " " + _battle.Deployment.Phase);
                        _battle.Deployment.SetFacing((Facing)Enum.Parse(typeof(Facing), a[1]));
                        break;
                    case "confirm":
                        _battle.Deployment.Confirm();
                        break;
                    case "spin":
                        for (var i = 0; i < 10 * Fps && (_cabinet.InputLocked || _cabinet.IsSpinning); i++) yield return null;
                        Seen.Clear();
                        Spin(a.Skip(1).ToArray(), line);
                        break;
                    case "reward":
                        OpenReward(a[1].Split(','));
                        break;
                    case "choosecard":
                        _run.RewardScreen.Choose(int.Parse(a[1]));
                        break;
                    case "selectcard":
                        typeof(RewardChoiceScreen).GetMethod("Select", Private).Invoke(_run.RewardScreen, new object[] { int.Parse(a[1]) });
                        break;
                    case "result":
                        // リザルトを直接開く（clear はステージ8まで終えた扱い、over はいまのステージで負けた扱い）。
                        var cleared = a[1] == "clear";
                        var screen = Object.FindAnyObjectByType<ResultScreen>(FindObjectsInactive.Include);
                        typeof(ResultScreen).GetMethod("Show", Private).Invoke(screen, new object[] { _battle.Run, cleared });
                        break;
                    case "rec":
                        _recorder?.Dispose();
                        _recorder = new Recorder(Path.Combine(_folder, a[1]), _ffmpeg);
                        break;
                    case "stop":
                        _recorder?.Dispose();
                        _recorder = null;
                        break;
                    case "info":
                        File.AppendAllText(Path.Combine(_folder, "info.txt"), $"{n + 1} {line}: t={Time.time:0.0} phase={_battle.Run.Phase} life={_run.State.Life} units={_battle.Field.Units.Count} " +
                                  string.Join(" ", _battle.Field.Enemies.Select(e => e.Definition.Id)) + "\n");
                        break;
                    default:
                        throw new InvalidOperationException("知らない命令: " + line);
                }
            }
        }

        private static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);

        private static void Require(bool ok, string what)
        {
            if (!ok) throw new InvalidOperationException("できない: " + what);
        }

        private static IEnumerator Load(ulong seed)
        {
            BattleController.SkipShowcase = true;
            PlayRecorder.Disabled = true;
            RunController.RandomOverride = new SeededRandom(seed);
            SlotCabinet.RandomOverride = new SeededRandom(seed + 100);
            UnityEngine.Random.InitState((int)seed);
            yield return SceneManager.LoadSceneAsync(GameSession.GameScene);
            _run = Object.FindAnyObjectByType<RunController>();
            _battle = Object.FindAnyObjectByType<BattleController>();
            _cabinet = Object.FindAnyObjectByType<SlotCabinet>();
            while (_battle.Run == null) yield return null;
            RunController.RandomOverride = null;
            SlotCabinet.RandomOverride = null;
            BattleController.SkipShowcase = true;
            _cabinet.LeverPulled += () => Mark("lever");
            _cabinet.ReelStopped += i => Mark("reel" + i);
            _cabinet.Settled += n => Mark("settled" + n);
            _cabinet.LineSwept += (h, i) => Mark("sweep" + i);
            _cabinet.Aligned += s => Mark("aligned-" + s);
            _battle.RedStruck += () => Mark("red");
            _battle.WhiteFroze += () => Mark("white");
            _battle.GreenHealed += () => Mark("green");
            _battle.YellowBurst += () => Mark("yellow");
            _battle.BarBurst += () => Mark("bar");
            _battle.BlueSped += () => Mark("blue");
            _battle.CoinGained += () => Mark("coin");
            _battle.EnemyDefeated += (e, m, c) => Mark("kill");
            MuteBgm();
        }

        // 曲は編集で敷くので、ゲームの曲だけ消す（音量の設定は変えない）。
        private static void MuteBgm()
        {
            if (GameAudio.Instance == null) return;
            var sources = (AudioSource[])typeof(GameAudio).GetField("_bgm", Private).GetValue(GameAudio.Instance);
            if (sources == null) return;
            foreach (var source in sources) source.mute = true;
        }

        private static void Mark(string name)
        {
            Seen.Add(name);
            _recorder?.Mark(name);
        }

        private static IEnumerator Until(string what, float limit)
        {
            for (var i = Mathf.RoundToInt(limit * Fps); i > 0; i--)
            {
                Require(_battle.Run.Phase != WavePhase.GameOver, what + " game over");
                if (what == "idle" ? !_cabinet.IsSpinning && !_battle.IsAlignTurn && !_battle.IsHitStopping
                    : what == "victory" ? _battle.IsShowingVictory
                    : what == "boss" ? _battle.Field.Enemies.Any(e => e.Definition.Id == "final_boss")
                    : what.StartsWith("enemies", StringComparison.Ordinal) && _battle.Field.Enemies.Count >= int.Parse(what.Substring(7)))
                {
                    yield break;
                }

                yield return null;
            }

            Debug.LogWarning("[Trailer] 時間切れ: until " + what);
        }

        private static void Place(string unit, int x, int y, string facing)
        {
            var d = _battle.Deployment;
            var result = d.Select(unit);
            Require(result == SummonResult.Summoned, $"select {unit}: {result}");
            d.SetCursor(new GridPoint(x, y));
            Require(d.ChooseCell(), $"cell {unit} {x},{y}");
            d.SetFacing((Facing)Enum.Parse(typeof(Facing), facing));
            result = d.Confirm();
            Require(result == SummonResult.Summoned, $"confirm {unit}: {result}");
        }

        // 「Red7:0 White7:-1」のように図柄と段（上 -1・中 0・下 1）を決めて回す。ゲームの見せ場と同じ決め打ちの仕組みを使う。
        private static void Spin(string[] hits, string line)
        {
            _cabinet.SetBet(hits.Length == 0 ? 1 : SlotMachine.MaxBet);
            _cabinet.FreeSpin = true;
            if (hits.Length > 0)
            {
                _cabinet.ForcedHits = hits.Select(h => h.Split(':'))
                    .Select(p => new SlotLineHit(int.Parse(p[1]), (SlotSymbol)Enum.Parse(typeof(SlotSymbol), p[0]))).ToArray();
            }

            var before = _cabinet.SpinCount;
            typeof(SlotCabinet).GetMethod("OnLever", Private).Invoke(_cabinet, null);
            Require(_cabinet.SpinCount == before + 1, line + $" (locked={_cabinet.InputLocked} held={_cabinet.HeldByScreen} spinning={_cabinet.IsSpinning})");
        }

        private static void OpenReward(string[] pairs)
        {
            var template = _run.State.RewardTable.All[0];
            var list = pairs.Select(p => p.Split('>')).Select(p => RunReward.Shift(template,
                (SlotSymbol)Enum.Parse(typeof(SlotSymbol), p[0]), (SlotSymbol)Enum.Parse(typeof(SlotSymbol), p[1]))).ToList();
            _run.RewardScreen.Open(list, _run.State.Rewards, r => _run.State.ApplyReward(r));
        }

        // Game ビューの大きさを変え、Dispose で選んでいた大きさに戻して足した項目を消す。
        private sealed class GameViewSize : IDisposable
        {
            private const string Label = "Trailer Capture (temporary)";
            private static readonly Type ViewType = typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.GameView");
            private static readonly PropertyInfo Selected =
                ViewType.GetProperty("selectedSizeIndex", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

            private readonly UnityEditor.EditorWindow _view;
            private readonly int _before;

            public GameViewSize(int width, int height)
            {
                _view = UnityEditor.EditorWindow.GetWindow(ViewType, false, null, false);
                _before = (int)Selected.GetValue(_view);
                UnityEditor.PlayModeWindow.SetCustomRenderingResolution((uint)width, (uint)height, Label);
            }

            public void Dispose()
            {
                Selected.SetValue(_view, _before);
                var sizesType = typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.GameViewSizes");
                var sizes = typeof(UnityEditor.ScriptableSingleton<>).MakeGenericType(sizesType).GetProperty("instance").GetValue(null);
                var group = sizesType.GetProperty("currentGroup").GetValue(sizes);
                var type = group.GetType();
                var texts = (string[])type.GetMethod("GetDisplayTexts").Invoke(group, null);
                for (var i = texts.Length - 1; i >= 0; i--)
                {
                    if (texts[i].StartsWith(Label, StringComparison.Ordinal)) type.GetMethod("RemoveCustomSize").Invoke(group, new object[] { i });
                }

                sizesType.GetMethod("SaveToHDD").Invoke(sizes, null);
                _view.Repaint();
            }
        }

        private sealed class Recorder : IDisposable
        {
            private readonly string _path;
            private readonly string _exe;
            private readonly List<float> _samples = new List<float>(48000 * 20);
            private readonly StringBuilder _marks = new StringBuilder();
            private Process _process;
            private byte[] _buffer;
            private int _frames;
            private int _channels = 2;

            public Recorder(string path, string exe)
            {
                _path = path;
                _exe = exe;
            }

            public void Mark(string name) =>
                _marks.AppendLine($"{(_frames / (float)Fps).ToString("0.000", CultureInfo.InvariantCulture)} {name}");

            public void Write(NativeArray<float> audio, int channels)
            {
                _channels = channels;
                for (var i = 0; i < audio.Length; i++) _samples.Add(audio[i]);
                var texture = ScreenCapture.CaptureScreenshotAsTexture();
                try
                {
                    var data = texture.GetRawTextureData<byte>();
                    if (_process == null) Open(texture, data.Length);
                    data.CopyTo(_buffer);
                    _process.StandardInput.BaseStream.Write(_buffer, 0, _buffer.Length);
                    _frames++;
                }
                finally
                {
                    Object.DestroyImmediate(texture);
                }
            }

            private void Open(Texture2D texture, int length)
            {
                _buffer = new byte[length];
                var format = length == texture.width * texture.height * 4 ? (texture.format == TextureFormat.ARGB32 ? "argb" : "rgba") : "rgb24";
                _process = Process.Start(new ProcessStartInfo(_exe,
                    $"-v error -y -f rawvideo -pix_fmt {format} -s {texture.width}x{texture.height} -r {Fps} -i - -vf vflip " +
                    "-c:v libx264 -preset ultrafast -threads 4 -qp 8 -pix_fmt yuv444p " +
                    "-colorspace bt709 -color_primaries bt709 -color_trc bt709 -color_range tv " + $"\"{_path}.mkv\"")
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardInput = true,
                });
            }

            public void Dispose()
            {
                if (_process != null)
                {
                    _process.StandardInput.Close();
                    _process.WaitForExit();
                    _process.Dispose();
                    _process = null;
                }

                File.WriteAllText(_path + ".txt", _marks.ToString());
                var bytes = new byte[_samples.Count * 4];
                Buffer.BlockCopy(_samples.ToArray(), 0, bytes, 0, bytes.Length);
                using var w = new BinaryWriter(File.Create(_path + ".wav"));
                var rate = AudioSettings.outputSampleRate;
                w.Write(Encoding.ASCII.GetBytes("RIFF"));
                w.Write(36 + bytes.Length);
                w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
                w.Write(16);
                w.Write((short)3);
                w.Write((short)_channels);
                w.Write(rate);
                w.Write(rate * _channels * 4);
                w.Write((short)(_channels * 4));
                w.Write((short)32);
                w.Write(Encoding.ASCII.GetBytes("data"));
                w.Write(bytes.Length);
                w.Write(bytes);
            }
        }
    }
}
