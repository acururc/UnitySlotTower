// 実際の Core の戦闘コードを自動で遊ばせ、方針（職・賭け方・強化）ごとの成績を比べる。人の腕の代わりではない。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnitySlotTower.Core.Battle;
using UnitySlotTower.Core.Data;
using UnitySlotTower.Core.Run;
using UnitySlotTower.Core.Simulation;
using UnitySlotTower.Core.Slot;

class Policy
{
    public string Name;
    public string[] Units = { "sword", "archer", "buffer", "tank" };
    public int Bet = 3;               // 0 = 回さない
    public string Timing = "asap";    // asap / need（敵が多いか本拠地に近いときだけ）
    public string[] Upgrade = { "archer", "sword" };  // 空 = 強化しない。順に1段ずつ上げる
    public bool FocusUpgrade;         // true = 先頭を最大まで上げてから次
    public int MinUnitsBeforeUpgrade = 5;
    public int MaxUnits = 8;
    public string Reward = "random";  // random / attack（赤・黄・バー・青を上げる札を優先）/ none
    public double React = 0.5;        // 判断の間隔（秒）
    public int[] Cap = { 0, 8, 8, 8, 8, 8, 8, 8, 8 };  // ステージごとの置く数の上限
    public double Thr = 0, Cover = .25, BlockBase = .6, Sat = 4, Buff = .12, BlockCells = 4, NeedCount = 7;
    public int UpFrom = 1;            // 強化を始めるステージ
    public Policy With(Action<Policy> f) { var q = (Policy)MemberwiseClone(); q.Cap = (int[])Cap.Clone(); f(q); return q; }
}

class Result
{
    public bool Clear; public int DiedAt; public int Life;
    public int[] LifeLost = new int[9], MoneyEnd = new int[9], CoinsEnd = new int[9], Spins = new int[9], Units = new int[9], Hits = new int[9], Idle = new int[9];
    public int[] Upg = new int[9]; public double[] Sec = new double[9], FullSec = new double[9], BrokeSec = new double[9];
    public Dictionary<string, int> Levels = new Dictionary<string, int>(); public bool[] Reached = new bool[9];
}

static class PlaySim
{
    static string _dir; static bool Trace = Environment.GetEnvironmentVariable("TRACE") == "1";
    static readonly System.Collections.Concurrent.ConcurrentDictionary<string, CsvTable> _tables = new System.Collections.Concurrent.ConcurrentDictionary<string, CsvTable>();
    static readonly System.Collections.Concurrent.ConcurrentDictionary<string, string> _maps = new System.Collections.Concurrent.ConcurrentDictionary<string, string>();
    static CsvTable T(string f) => _tables.GetOrAdd(f, k => CsvParser.Parse(k, File.ReadAllText(Path.Combine(_dir, k))));
    static BattleMap Map(string id) => BattleMap.Load(id, _maps.GetOrAdd(id, k => File.ReadAllText(Path.Combine(_dir, "maps", k + ".csv"))), T("map_paths.csv"));
    static readonly Facing[] Faces = { Facing.Right, Facing.Left, Facing.Up, Facing.Down };

    static Result Play(Policy p, ulong seed, int from = 1, int money = -1, int coins = 0, string levels = "")
    {
        var cfg = GameConfig.Load(T(GameConfig.FileName)); var units = UnitTable.Load(T(UnitTable.FileName));
        var ranges = UnitRanges.Load(T(UnitRanges.FileName), units); var upg = UnitUpgradeTable.Load(T(UnitUpgradeTable.FileName), units);
        var enemies = EnemyTable.Load(T(EnemyTable.FileName)); var stages = StageTable.Load(T(StageTable.FileName));
        var waves = T(WaveSchedule.FileName); var stageWaves = T(WaveSchedule.StageWavesFileName);
        var rules = SlotRules.Load(T(SlotRules.FileName)); var rewards = RunRewardTable.Load(T(RunRewardTable.FileName), units);
        var state = new RunState(cfg, upg, rules, rewards, new SeededRandom(seed * 7919 + 1));
        var machine = new SlotMachine(SlotReels.Load(T("slot_reels.csv")), SlotPatterns.Load(T(SlotPatterns.FileName)).Patterns, state.Coins, new SeededRandom(seed * 104729 + 2), rules.LineHitRate);
        machine.WeightBonus = state.Rewards.WeightBonus; state.SymbolWeight = machine.Weight;
        var rnd = new SeededRandom(seed * 15485863 + 3); var res = new Result();
        if (from > 1) { while (state.StageIndex < from) state.AdvanceStage(); state.Money.Reset(money); state.Coins.Reset(coins); }
        foreach (var lv in levels.Split(' ', StringSplitOptions.RemoveEmptyEntries)) { var kv = lv.Split(':'); while (state.Upgrades.Level(kv[0]) < int.Parse(kv[1])) state.Upgrades.GrantLevel(kv[0]); }
        for (var s = from; s <= (money >= 0 ? from : stages.Count); s++)
        {
            res.Reached[s] = true;
            var st = stages.Get(s); state.EnsureMoney(st.MinMoney);
            var map = Map(st.MapId); var col = st.CollapseMapId != null ? Map(st.CollapseMapId) : null;
            var sched = WaveSchedule.Load(waves, s, map, enemies, stageWaves, state.ChoosePattern(WaveSchedule.PatternCount(waves, s)));
            var run = new BattleNodeRun(cfg, units, ranges, state, st, s == stages.Count, map, new WaveProgress(sched, st.Mode, cfg.WaveGapSeconds), rnd, col);
            Stage(p, run, machine, sched, ranges, rules, res, s);
            res.LifeLost[s] = run.Summary.LifeLost; res.MoneyEnd[s] = state.Money.Coins; res.CoinsEnd[s] = state.Coins.Coins;
            if (run.Phase != WavePhase.Completed) { res.DiedAt = s; break; }
            if (s < stages.Count)
            {
                var ch = state.DrawRewards(3);
                if (p.Reward != "none" && ch.Count > 0)
                {
                    var pick = ch[0];
                    if (p.Reward == "attack") pick = ch.OrderByDescending(r => Rank(r.Symbol) - Rank(r.DownSymbol)).First();
                    state.ApplyReward(pick);
                }
                state.AdvanceStage();
            }
        }
        res.Clear = res.DiedAt == 0; res.Life = state.Life;
        foreach (var u in units.All) res.Levels[u.Id] = state.Upgrades.Level(u.Id);
        return res;
    }

    static int Rank(SlotSymbol x) => x == SlotSymbol.Red7 ? 3 : x == SlotSymbol.Yellow7 ? 3 : x == SlotSymbol.Bar ? 2 : x == SlotSymbol.Blue7 ? 2 : x == SlotSymbol.White7 ? 2 : x == SlotSymbol.Coin ? 1 : 0;

    static void Stage(Policy p, BattleNodeRun run, SlotMachine m, WaveSchedule sched, UnitRanges ranges, SlotRules rules, Result res, int s)
    {
        var f = run.Field; if (Trace) { f.UnitFell += u => Console.WriteLine($"  s{s} t{f.Tick/60} FELL {u.Definition.Id} {u.Cell}"); f.BaseReached += c => Console.WriteLine($"  s{s} t{f.Tick/60} LEAK life{f.Life}"); } var step = 0; var spin = -1; var every = Math.Max(1, (int)(p.React * 60));
        var reel = (int)((rules.FirstStopSeconds + 2 * rules.StopIntervalSeconds + 0.2) * 60);
        while ((run.Phase == WavePhase.Intro || run.Phase == WavePhase.Fighting) && step < 60 * 1200)
        {
            if (f.IsShowcaseHolding)
            {
                f.ReleaseShowcase();
                foreach (var x in new[] { SlotSymbol.White7, SlotSymbol.Yellow7, SlotSymbol.Red7 }) { run.ApplySlot(x, rules.MultiHitRate(3)); run.AdvanceEffectDelays(60); }
            }
            run.Advance(1); step++;
            if (run.Phase != WavePhase.Fighting) continue;
            if (spin > 0 && --spin == 0)
            {
                m.Settle(); res.Hits[s] += m.Hits.Count;
                // 揃いのターン: 盤面は止まり、効果の待ちだけ進む（1本ずつ1秒あけて通知）。
                foreach (var h in m.Hits)
                {
                    if (f.Enemies.Count == 0 && h.Symbol != SlotSymbol.Coin && h.Symbol != SlotSymbol.Bar && h.Symbol != SlotSymbol.Blue7) res.Idle[s]++;
                    run.ApplySlot(h.Symbol, rules.MultiHitRate(m.Hits.Count)); run.AdvanceEffectDelays((int)(rules.LineGapSeconds * 60));
                }
                for (var g = 0; g < 600 && f.HasPendingSlotEffects && run.Phase == WavePhase.Fighting; g++) run.AdvanceEffectDelays(1);
                if (run.Phase != WavePhase.Fighting) break;
                spin = -1;
            }
            if (run.Summoner.DeployedCount >= run.Summoner.DeployLimit) res.FullSec[s] += 1 / 60.0;
            if (run.Wallet.Coins < 100) res.BrokeSec[s] += 1 / 60.0;
            if (step % every != 0 || f.IsShowcasePending) continue;
            if (p.Bet > 0 && !m.IsSpinning && run.State.Coins.Coins >= p.Bet && f.Enemies.Count > 0 && (p.Timing == "asap" || Need(f, p)))
            {
                m.SelectedBet = p.Bet;
                if (m.TryLever(f.Effects.CanRoll) == LeverResult.Started) { spin = reel; res.Spins[s]++; }
            }
            Upgrade(p, run, res, s);
            Place(p, run, sched, ranges, res, s);
        }
        res.Sec[s] = step / 60.0;
    }

    static bool Need(Battlefield f, Policy p)
    {
        var near = f.Enemies.Any(e => e.RemainingDistance < 3 && e.BlockedBy == null) || f.Enemies.Any(e => e.IsBoss);
        return near || f.Enemies.Count >= p.NeedCount;
    }

    static void Upgrade(Policy p, BattleNodeRun run, Result res, int s)
    {
        if (p.Upgrade.Length == 0 || run.Summoner.DeployedCount < Math.Min(p.MinUnitsBeforeUpgrade, Math.Min(p.MaxUnits, p.Cap[s])) || s < p.UpFrom) return;
        var c = p.Upgrade.Where(u => run.Upgrades.NextCost(u) != null && run.Summoner.HasTile(run.Deployment == null ? null : _def(run, u))).ToList();
        if (c.Count == 0) return;
        var t = p.FocusUpgrade ? c[0] : c.OrderBy(u => run.Upgrades.Level(u)).First();
        if (run.Upgrades.Check(t) == UpgradeResult.Upgraded) { run.Deployment.Upgrade(t); res.Upg[s]++; }
    }
    static UnitDefinition _def(BattleNodeRun run, string id) => _units.Get(id);
    static UnitTable _units;

    // 置き方: これから来る敵（残りHP）を道ごとに重み付けし、いちばん効くマスと向きへ置く。
    class Cand { public GridPoint C; public Facing F; public HashSet<GridPoint> R; public Dictionary<string, GridPoint[]> Cov = new Dictionary<string, GridPoint[]>(); public Dictionary<string, int> At = new Dictionary<string, int>(); }
    static readonly System.Collections.Concurrent.ConcurrentDictionary<string, Cand[]> _cands = new System.Collections.Concurrent.ConcurrentDictionary<string, Cand[]>();
    static Cand[] Cands(BattleMap map, UnitDefinition d, UnitRanges ranges) => _cands.GetOrAdd(map.Id + "/" + map.Paths.Count + "/" + d.Id, _ =>
    {
        var l = new List<Cand>();
        for (var y = 0; y < map.Height; y++) for (var x = 0; x < map.Width; x++)
        {
            var c = new GridPoint(x, y); if (!UnitPlacement.CanPlace(map, c, d)) continue;
            foreach (var face in Faces)
            {
                var k = new Cand { C = c, F = face, R = new HashSet<GridPoint>(ranges.CellsFrom(d.Id, c, face)) };
                foreach (var p in map.Paths)
                {
                    k.Cov[p.Id] = p.IsAir && d.Role != UnitRole.Ranged ? new GridPoint[0] : p.Cells.Skip(1).Where(k.R.Contains).ToArray();
                    var at = -1; for (var i = 1; i < p.Cells.Count - 1; i++) if (p.Cells[i].Equals(c)) at = i; k.At[p.Id] = at;
                }
                l.Add(k);
            }
        }
        return l.ToArray();
    });
    static long PlaceTicks; static long PlaceMs => PlaceTicks * 1000 / System.Diagnostics.Stopwatch.Frequency;
    static void Place(Policy p, BattleNodeRun run, WaveSchedule sched, UnitRanges ranges, Result res, int s) { var t0 = System.Diagnostics.Stopwatch.GetTimestamp(); Place0(p, run, sched, ranges, res, s); System.Threading.Interlocked.Add(ref PlaceTicks, System.Diagnostics.Stopwatch.GetTimestamp() - t0); }
    static void Place0(Policy p, BattleNodeRun run, WaveSchedule sched, UnitRanges ranges, Result res, int s)
    {
        var f = run.Field;
        if (run.Summoner.DeployedCount >= Math.Min(p.MaxUnits, p.Cap[s])) return;
        if (!p.Units.Any(u => run.Summoner.Check(u) == SummonResult.Summoned)) return;
        var weight = new Dictionary<MapPath, double>();
        foreach (var e in f.Enemies) Add(weight, e.Path, e.Hp * (e.IsBoss ? .5 : 1));
        foreach (var sp in sched.Spawns) { var path = run.Map.FindPath(sp.Path.Id); if (path != null) Add(weight, path, sp.Enemy.MaxHp * (sp.IsBoss ? .3 : 1) * f.EnemyHpRate * .5); }
        var sum = weight.Values.Sum(); if (sum <= 0) return;
        var blocks = new HashSet<GridPoint>(f.Units.Where(u => u.Block > 0).Select(u => u.Cell));
        double Exposure(IReadOnlyList<GridPoint> range, bool ranged, MapPath path, HashSet<GridPoint> blk)
        {
            var v = 0.0; var set = new HashSet<GridPoint>(range);
            if (path.IsAir && !ranged) return 0;
            for (var i = 1; i < path.Cells.Count; i++) if (set.Contains(path.Cells[i])) v += 1 + (!path.IsAir && (blk.Contains(path.Cells[i])) ? p.BlockCells : 0);
            return v;
        }
        var dps = weight.Keys.ToDictionary(k => k, k => 0.0);
        foreach (var u in f.Units) if (u.Definition.Role != UnitRole.Buff && u.Atk > 0)
            foreach (var k in weight.Keys) dps[k] += Exposure(u.RangeCells, u.Definition.Role == UnitRole.Ranged, k, blocks) * u.Atk;
        double best = p.Thr; UnitDefinition bu = null; GridPoint bc = default; Facing bf = Facing.Right; var wait = false;
        var keys = weight.Keys.ToArray(); var used = new HashSet<GridPoint>(f.Units.Select(u => u.Cell));
        var buffed = f.Units.Where(b => b.Definition.Role == UnitRole.Buff).SelectMany(b => b.RangeCells).ToHashSet();
        var unbuffed = f.Units.Where(u => u.Definition.Role != UnitRole.Buff && u.Atk > 0 && !buffed.Contains(u.Cell)).Select(u => u.Cell).ToList();
        var rangedUnits = f.Units.Where(u => u.Definition.Role == UnitRole.Ranged).Select(u => u.RangeCells.ToHashSet()).ToList();
        var have = keys.ToDictionary(k => k, k => f.Units.Where(u => u.Block > 0 && k.Cells.Contains(u.Cell)).Sum(u => u.Block));
        foreach (var id in p.Units)
        {
            var d = _units.Get(id); if (!run.Summoner.HasTile(d)) continue;
            var ok = run.Summoner.Check(id) == SummonResult.Summoned;
            var atk = d.Atk * run.Upgrades.Current(id).AtkMult;
            foreach (var cand in Cands(run.Map, d, ranges))
            {
                var c = cand.C; if (used.Contains(c)) continue;
                var v = 0.0;
                if (d.Role == UnitRole.Buff) { foreach (var u in unbuffed) if (cand.R.Contains(u)) v += p.Buff; }
                else foreach (var k in keys)
                {
                    var w = weight[k] / sum; var e = 0.0;
                    foreach (var pc in cand.Cov[k.Id]) e += 1 + (!k.IsAir && (blocks.Contains(pc) || d.Block > 0 && pc.Equals(c)) ? p.BlockCells : 0);
                    v += w * atk * e / (p.Sat + dps[k]);
                    if (d.Block > 0 && !k.IsAir && cand.At[k.Id] > 0)
                    {
                        var covered = 0; foreach (var q in rangedUnits) if (q.Contains(c)) covered++;
                        v += w * (p.BlockBase + p.Cover * covered + .1 * cand.At[k.Id] / k.Cells.Count) * d.Block / (2.0 + 2 * have[k]);
                    }
                }
                v /= Math.Sqrt(d.Cost / 100.0);
                if (v > best) { best = v; bu = d; bc = c; bf = cand.F; wait = !ok; }
            }
        }
        if (bu == null) return;
        if (wait)
        {
            // いちばん良い職が待ち時間かお金待ちなら、敵が迫っているときだけ次善を置く。
            if (f.Enemies.Count == 0 || p.Units.Length == 1) return;
            var alt = p.With(q => q.Units = p.Units.Where(u => run.Summoner.Check(u) == SummonResult.Summoned).ToArray());
            if (alt.Units.Length > 0 && f.Enemies.Any(e => e.RemainingDistance < 5 && e.BlockedBy == null)) Place(alt, run, sched, ranges, res, s);
            return;
        }
        if (run.Deployment.SelectAt(bu.Id, bc) != SummonResult.Summoned || !run.Deployment.ChooseCell()) { run.Deployment.Cancel(); return; }
        run.Deployment.SetFacing(bf); if (run.Deployment.Confirm() == SummonResult.Summoned) { res.Units[s]++; if (Trace) Console.WriteLine($"s{s} t{f.Tick/60} {bu.Id} {bc} {bf} v{best:F2} money{run.Wallet.Coins} enemies{f.Enemies.Count} life{f.Life}"); }
    }
    static void Add(Dictionary<MapPath, double> d, MapPath k, double v) { d.TryGetValue(k, out var o); d[k] = o + v; }

    static double Fit(Policy p, int n)
    {
        var v = new double[n]; Parallel.For(0, n, i => { var x = Play(p, (ulong)(i + 1001)); v[i] = x.Clear ? 9 + x.Life / 10.0 : x.DiedAt; }); return v.Average();
    }
    static Policy Mutate(Policy b, Random g)
    {
        string[][] ups = { new string[0], new[] { "archer", "sword" }, new[] { "archer" }, new[] { "sword" }, new[] { "archer", "sword", "tank" }, new[] { "sword", "archer", "buffer" } };
        return b.With(q =>
        {
            for (var k = 0; k < 1 + g.Next(3); k++) switch (g.Next(13))
            {
                case 0: case 1: case 2: q.Cap[1 + g.Next(8)] = 1 + g.Next(8); break;
                case 3: q.Thr = g.NextDouble() * .3; break; case 4: q.Cover = g.NextDouble() * .6; break;
                case 5: q.BlockBase = g.NextDouble() * 1.5; break; case 6: q.Sat = 1 + g.NextDouble() * 12; break;
                case 7: q.Buff = g.NextDouble() * .5; break; case 8: q.BlockCells = g.NextDouble() * 10; break;
                case 9: q.Upgrade = ups[g.Next(ups.Length)]; q.FocusUpgrade = g.Next(2) == 0; break;
                case 10: q.MinUnitsBeforeUpgrade = 1 + g.Next(8); break; case 11: q.UpFrom = 1 + g.Next(5); break;
                case 12: q.Timing = g.Next(2) == 0 ? "asap" : "need"; q.NeedCount = 3 + g.Next(8); q.Bet = 1 + g.Next(3); break;
            }
        });
    }
    static string Show(Policy p) => $"cap {string.Join(",", p.Cap.Skip(1))} thr {p.Thr:F3} cover {p.Cover:F2} block {p.BlockBase:F2} sat {p.Sat:F1} buff {p.Buff:F2} cells {p.BlockCells:F1} up [{string.Join("+", p.Upgrade)}] focus {p.FocusUpgrade} min {p.MinUnitsBeforeUpgrade} from {p.UpFrom} bet {p.Bet} {p.Timing} need {p.NeedCount}";
    static Policy Good() => new Policy().With(q => { q.Cap = new[] { 0, 1, 4, 2, 6, 6, 6, 7, 7 }; q.Thr = .227; q.Cover = .51; q.BlockBase = .18; q.Sat = 7; q.Buff = .16; q.BlockCells = 3.7; q.Upgrade = new[] { "archer" }; q.MinUnitsBeforeUpgrade = 3; q.UpFrom = 2; q.Bet = 1; q.Timing = "need"; q.NeedCount = 5; });
    static void Search(int n, int iter)
    {
        var g = new Random(5); var clock = System.Diagnostics.Stopwatch.StartNew(); var lockUp = Environment.GetEnvironmentVariable("UP"); var best = Good(); if (lockUp != null) best = best.With(q => { q.Upgrade = lockUp.Split('+'); q.FocusUpgrade = true; q.Bet = 3; for (var i = 4; i < 9; i++) q.Cap[i] = 8; }); var bf = Fit(best, n); var quick = Fit(best, n / 4); var done = 0; Console.WriteLine($"start {bf:F2}");
        for (var i = 0; i < 1000000 && clock.Elapsed.TotalSeconds < iter; i++) { var q = Mutate(best, g); if (lockUp != null) { q.Upgrade = best.Upgrade; q.FocusUpgrade = true; } if (Fit(q, n / 4) < quick - .6) continue; var v = Fit(q, n); done++; if (v >= bf) { if (v > bf) Console.WriteLine($"{i} {v:F2} {Show(q)}"); bf = v; best = q; quick = Fit(best, n / 4); } } var w = 0; Parallel.For(0, 100, i => { if (Play(best, (ulong)(i + 5001)).Clear) System.Threading.Interlocked.Increment(ref w); }); Console.WriteLine($"full evals {done}  別の100周でのクリア {w}%");
    }

    static void Human(int n)
    {
        var baseP = Good().With(q => { for (var i = 1; i < 9; i++) q.Cap[i] = 8; q.Thr = .194; q.Cover = .58; q.BlockBase = .05; q.Sat = 10.3; q.Buff = .48; q.BlockCells = 4.2; q.Upgrade = new string[0]; q.Bet = 3; q.NeedCount = 6; });
        var at = new (int s, int money, int coins, string lv)[] { (3, 1180, 19, "archer:2"), (4, 800, 27, "archer:3 buffer:2"), (5, 1060, 32, "archer:4 buffer:2"), (6, 2300, 30, "archer:4 buffer:2"), (7, 3235, 30, "archer:4 buffer:3"), (8, 1835, 35, "archer:5 buffer:4") };
        void Row(string name, Policy p, int s, int money, int coins, string lv)
        {
            var rs = new Result[n]; Parallel.For(0, n, i => rs[i] = Play(p, (ulong)i + 1, s, money, coins, lv));
            Console.WriteLine($"{s} {name,-34} 突破{rs.Count(x => x.DiedAt == 0) * 100.0 / n,4:F0}%  ライフ減{rs.Average(x => x.LifeLost[s]),5:F2}  回転{rs.Average(x => x.Spins[s]),5:F1}  残コイン{rs.Average(x => x.CoinsEnd[s]),5:F1}  残¥{rs.Average(x => x.MoneyEnd[s]),6:F0}");
        }
        Console.WriteLine("## 賭け方（強化は足さない）");
        foreach (var x in at) { foreach (var (nm, bet, tm) in new[] { ("回さない", 0, "need"), ("1枚ため", 1, "need"), ("3枚ため", 3, "need"), ("3枚すぐ", 3, "asap") }) Row(nm, baseP.With(q => { q.Bet = bet; q.Timing = tm; }), x.s, x.money, x.coins, x.lv); }
        Console.WriteLine("## 強化を1段だけ無料で足す（3枚ため）");
        foreach (var x in at) foreach (var u in new[] { "sword", "tank", "archer", "buffer" })
        {
            var now = x.lv.Split(' ').Select(v => v.Split(':')).ToDictionary(v => v[0], v => int.Parse(v[1])); now.TryGetValue(u, out var l); l = Math.Max(1, l) + 1; if (l > 5) continue; now[u] = l;
            Row("+" + u + l, baseP, x.s, x.money, x.coins, string.Join(" ", now.Select(v => v.Key + ":" + v.Value)));
        }
        Console.WriteLine("## ほぼ同じ費用の組み合わせ（3枚ため）");
        foreach (var lv in new[] { "archer:4 buffer:2", "archer:3 sword:3", "archer:3 buffer:3", "archer:4 sword:2", "archer:4 tank:2", "archer:2 sword:4" }) foreach (var s in new[] { 5, 6 }) Row(lv, baseP, s, 1500, 30, lv);
        foreach (var lv in new[] { "archer:5 buffer:4", "archer:5 sword:4", "archer:5 tank:4", "archer:4 buffer:4 sword:3", "archer:4 sword:4 buffer:3", "archer:3 sword:5 buffer:3" }) foreach (var s in new[] { 7, 8 }) Row(lv, baseP, s, 1835, 30, lv);
    }

    static void Main(string[] a)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8; _dir = a[0]; var n = int.Parse(a[1]); var only = a.Length > 2 ? a[2] : "";
        _units = UnitTable.Load(T(UnitTable.FileName));
        if (only == "search") { Search(n, a.Length > 3 ? int.Parse(a[3]) : 400); return; }
        if (only == "start") { Console.WriteLine("ステージ2だけ: 開始所持金 / コイン5枚で突破% / 0枚で突破%"); foreach (var mny in new[] { 0, 50, 100, 150, 200, 250, 300, 400, 500, 600 }) { string row = mny.ToString(); foreach (var cn in new[] { 5, 0 }) { var bestc = 0.0; var bc = 0; foreach (var cap in new[] { 3, 5, 8 }) { var g1 = Good().With(q => { q.Cap[2] = cap; q.Timing = "need"; q.NeedCount = 3; }); var ok = 0; Parallel.For(0, n, i => { if (Play(g1, (ulong)i + 1, 2, mny, cn).DiedAt == 0) System.Threading.Interlocked.Increment(ref ok); }); if (ok * 100.0 / n >= bestc) { bestc = ok * 100.0 / n; bc = cap; } } row += $"  {bestc:F0}%(上限{bc}体)"; } Console.WriteLine(row); } return; }
        // stage6 など: そのステージだけを、強化の方針ごとに同じ所持金とコインで試す（マップやウェーブの変更前後を比べる）。
        if (only.StartsWith("stage") && int.TryParse(only.Substring(5), out var one))
        {
            Console.WriteLine("方針 / 所持金 / 突破% / ライフの減り / 秒");
            foreach (var up in new[] { "archer", "sword", "archer+buffer" })
                foreach (var mny in new[] { 1500, 3000, 5000 })
                {
                    var g2 = Good().With(q => { q.Cap[one] = 8; q.Upgrade = up.Split('+'); q.FocusUpgrade = true; q.Bet = 3; });
                    var rs = new Result[n]; Parallel.For(0, n, i => rs[i] = Play(g2, (ulong)i + 1, one, mny, 10));
                    Console.WriteLine($"{up,-14} {mny,5} {rs.Count(x => x.DiedAt == 0) * 100.0 / n,4:F0}% {rs.Average(x => x.LifeLost[one]),5:F2} {rs.Average(x => x.Sec[one]),5:F0}");
                }
            return;
        }
        // human: 人の記録（spec 038、2026-12-26 の2周目）のステージ開始時の状態から、賭け方・強化1段・同じ費用の強化の組み合わせを比べる。
        if (only == "human") { Human(n); return; }
        if (only == "prof") { var sw = System.Diagnostics.Stopwatch.StartNew(); var g0 = Good(); var steps = 0.0; for (var i = 0; i < n; i++) { var x = Play(g0, (ulong)i + 1); steps += x.Sec.Sum(); Console.WriteLine($"{i} {sw.ElapsedMilliseconds}ms died{x.DiedAt} " + string.Join(" ", x.Sec.Skip(1).Select(v => v.ToString("F0"))) + " place" + PlaceMs); } Console.WriteLine($"game sec {steps:F0} cpu {Environment.ProcessorCount}"); return; }
        var P = new List<Policy> {
            Good().With(q => { q.Name = "基準";  }),
            Good().With(q => { q.Name = "ステージ1で2体"; q.Cap[1] = 2; }),
            Good().With(q => { q.Name = "ステージ1で5体"; q.Cap[1] = 5; }),
            Good().With(q => { q.Name = "回さない"; q.Bet = 0; }),
            Good().With(q => { q.Name = "1枚すぐ"; q.Timing = "asap"; }),
            Good().With(q => { q.Name = "3枚ため"; q.Bet = 3; }),
            Good().With(q => { q.Name = "3枚すぐ"; q.Bet = 3; q.Timing = "asap"; }),
            Good().With(q => { q.Name = "強化なし"; q.Upgrade = new string[0]; }),
            Good().With(q => { q.Name = "剣士強化"; q.Upgrade = new[] { "sword" }; }),
            Good().With(q => { q.Name = "弓剣士強化"; q.Upgrade = new[] { "archer", "sword" }; }),
            Good().With(q => { q.Name = "弓だけ"; q.Units = new[] { "archer" }; }),
            Good().With(q => { q.Name = "タンクなし"; q.Units = new[] { "sword", "archer", "buffer" }; }),
            Good().With(q => { q.Name = "バッファーなし"; q.Units = new[] { "sword", "archer", "tank" }; }),
            Good().With(q => { q.Name = "剣士なし"; q.Units = new[] { "tank", "archer", "buffer" }; }),
            Good().With(q => { q.Name = "札攻撃"; q.Reward = "attack"; }),
            Good().With(q => { q.Name = "札なし"; q.Reward = "none"; }),
            Good().With(q => { q.Name = "B弓→剣"; q.Bet = 3; q.Upgrade = new[] { "archer", "sword" }; q.FocusUpgrade = true; }),
            Good().With(q => { q.Name = "B弓→バフ→剣"; q.Bet = 3; q.Upgrade = new[] { "archer", "buffer", "sword" }; q.FocusUpgrade = true; }),
            Good().With(q => { q.Name = "Bバフ→弓"; q.Bet = 3; q.Upgrade = new[] { "buffer", "archer" }; q.FocusUpgrade = true; }),
            Good().With(q => { q.Name = "B剣→弓"; q.Bet = 3; q.Upgrade = new[] { "sword", "archer" }; q.FocusUpgrade = true; }),
            Good().With(q => { q.Name = "B弓→バフ→剣 タンクなし"; q.Bet = 3; q.Upgrade = new[] { "archer", "buffer", "sword" }; q.FocusUpgrade = true; q.Units = new[] { "sword", "archer", "buffer" }; }),
            Good().With(q => { q.Name = "B弓→バフ→剣 タンク弓バフ"; q.Bet = 3; q.Upgrade = new[] { "archer", "buffer", "tank" }; q.FocusUpgrade = true; q.Units = new[] { "tank", "archer", "buffer" }; }),
            Good().With(q => { q.Name = "B弓→バフ→剣 上限8"; q.Bet = 3; q.Upgrade = new[] { "archer", "buffer", "sword" }; q.FocusUpgrade = true; for (var i = 4; i < 9; i++) q.Cap[i] = 8; }),
        };
        foreach (var p in P.Where(q => only == "" || q.Name.Contains(only)))
        {
            var r = new Result[n]; Parallel.For(0, n, i => r[i] = Play(p, (ulong)i + 1));
            Console.WriteLine($"\n## {p.Name}: クリア {r.Count(x => x.Clear) * 100.0 / n:F0}%  クリア時の残りライフ平均 {(r.Any(x => x.Clear) ? r.Where(x => x.Clear).Average(x => x.Life) : 0):F1}  強化段 " + string.Join(" ", r[0].Levels.Keys.Select(k => k + r.Average(x => x.Levels[k]).ToString("F1"))));
            Console.WriteLine("stage 到達% 脱落% ﾗｲﾌ減 置数 強化 回転 揃い 空振り 残¥ 残ｺｲﾝ 秒 上限秒 金欠秒");
            for (var s = 1; s <= 8; s++)
            {
                var q = r.Where(x => x.Reached[s]).ToList(); if (q.Count == 0) break;
                Console.WriteLine($"{s,3} {q.Count * 100.0 / n,6:F0} {q.Count(x => x.DiedAt == s) * 100.0 / q.Count,6:F0} {q.Average(x => x.LifeLost[s]),6:F1} {q.Average(x => x.Units[s]),5:F1} {q.Average(x => x.Upg[s]),5:F1} {q.Average(x => x.Spins[s]),5:F1} {q.Average(x => x.Hits[s]),5:F1} {q.Average(x => x.Idle[s]),5:F1} {q.Average(x => x.MoneyEnd[s]),6:F0} {q.Average(x => x.CoinsEnd[s]),5:F1} {q.Average(x => x.Sec[s]),5:F0} {q.Average(x => x.FullSec[s]),5:F0} {q.Average(x => x.BrokeSec[s]),5:F0}");
            }
        }
    }
}
