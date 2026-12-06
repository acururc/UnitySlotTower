using System.Collections.Generic;
using UnitySlotTower.Core.Battle;

namespace UnitySlotTower.Battle
{
    /// <summary>
    /// spec 022 D-07: つながったマスの集まりを、大きさの決まった長方形の飾り（2×1・3×1・2×2 など）で埋める。
    /// 上の行・左の列から順に、まだ埋まっていないマスを左上にして入る長方形のうち一番広いものを置く。
    /// 同じ広さの候補が複数あればマスの位置で選ぶので、同じマップは毎回同じ並びになる。
    /// </summary>
    public static class PiecePacker
    {
        /// <summary>置いた飾り。<see cref="Origin"/> は左上（x・y の小さいほう）のマス。</summary>
        public readonly struct Placement
        {
            public Placement(GridPoint origin, int piece)
            {
                Origin = origin;
                Piece = piece;
            }

            public GridPoint Origin { get; }

            /// <summary>sizes の添字。</summary>
            public int Piece { get; }
        }

        /// <param name="cells">埋めるマス。</param>
        /// <param name="sizes">飾りの大きさ（x がマスの横、y が縦のマス数、どちらも1以上）。1×1 がなければ埋まらないマスが残る。</param>
        /// <param name="seed">選び方を変える値（マップごとに変えると、同じ座標でも別の並びになる）。</param>
        public static List<Placement> Pack(ICollection<GridPoint> cells, IReadOnlyList<(int X, int Y)> sizes, int seed = 0)
        {
            var result = new List<Placement>();
            if (cells == null || sizes == null || sizes.Count == 0) return result;

            var free = new HashSet<GridPoint>(cells);
            var ordered = new List<GridPoint>(cells);
            ordered.Sort((a, b) => a.Y != b.Y ? a.Y.CompareTo(b.Y) : a.X.CompareTo(b.X));
            var candidates = new List<int>();
            foreach (var origin in ordered)
            {
                if (!free.Contains(origin)) continue;
                var best = 0;
                candidates.Clear();
                for (var i = 0; i < sizes.Count; i++)
                {
                    var (w, h) = sizes[i];
                    if (w < 1 || h < 1 || !Fits(free, origin, w, h)) continue;
                    var area = w * h;
                    if (area > best)
                    {
                        best = area;
                        candidates.Clear();
                    }

                    if (area == best) candidates.Add(i);
                }

                if (candidates.Count == 0) continue;
                var chosen = candidates[Hash(origin.X + seed, origin.Y - seed * 3) % candidates.Count];
                var (cw, ch) = sizes[chosen];
                for (var dy = 0; dy < ch; dy++)
                {
                    for (var dx = 0; dx < cw; dx++) free.Remove(new GridPoint(origin.X + dx, origin.Y + dy));
                }

                result.Add(new Placement(origin, chosen));
            }

            return result;
        }

        /// <summary>マスの位置から決まる 0 以上の値（並びに規則が見えないよう混ぜる）。</summary>
        public static int Hash(int x, int y)
        {
            unchecked
            {
                var hash = x * 374761393 + y * 668265263;
                hash = (hash ^ (hash >> 13)) * 1274126177;
                hash ^= hash >> 16;
                return hash & 0x7fffffff;
            }
        }

        private static bool Fits(HashSet<GridPoint> free, GridPoint origin, int w, int h)
        {
            for (var dy = 0; dy < h; dy++)
            {
                for (var dx = 0; dx < w; dx++)
                {
                    if (!free.Contains(new GridPoint(origin.X + dx, origin.Y + dy))) return false;
                }
            }

            return true;
        }
    }
}
