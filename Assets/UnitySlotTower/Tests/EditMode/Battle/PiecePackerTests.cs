using System.Collections.Generic;
using NUnit.Framework;
using UnitySlotTower.Battle;
using UnitySlotTower.Core.Battle;

namespace UnitySlotTower.Tests.EditMode.Battle
{
    [Description("spec 022 D-07: つながった障害物のマスを大きめの飾りでまとめる")]
    public sealed class PiecePackerTests
    {
        private static readonly (int X, int Y)[] Sizes = { (1, 1), (2, 1), (1, 2), (3, 1), (2, 2) };

        private static HashSet<GridPoint> Rect(int x0, int y0, int w, int h)
        {
            var cells = new HashSet<GridPoint>();
            for (var y = y0; y < y0 + h; y++)
                for (var x = x0; x < x0 + w; x++)
                    cells.Add(new GridPoint(x, y));
            return cells;
        }

        private static int Covered(List<PiecePacker.Placement> placements)
        {
            var total = 0;
            foreach (var p in placements) total += Sizes[p.Piece].X * Sizes[p.Piece].Y;
            return total;
        }

        [Test]
        public void A_Two_By_Two_Area_Becomes_One_Piece()
        {
            var placements = PiecePacker.Pack(Rect(3, 4, 2, 2), Sizes);

            Assert.That((placements.Count, placements[0].Origin, Sizes[placements[0].Piece]),
                Is.EqualTo((1, new GridPoint(3, 4), (2, 2))));
        }

        [Test]
        public void A_Row_Of_Three_Becomes_One_Long_Piece()
        {
            var placements = PiecePacker.Pack(Rect(0, 0, 3, 1), Sizes);

            Assert.That((placements.Count, Sizes[placements[0].Piece]), Is.EqualTo((1, (3, 1))));
        }

        [Test]
        public void Every_Cell_Is_Covered_Once_And_Pieces_Stay_Inside()
        {
            var cells = Rect(0, 0, 5, 3);
            cells.Remove(new GridPoint(2, 1));
            cells.UnionWith(Rect(7, 0, 1, 1));

            var placements = PiecePacker.Pack(cells, Sizes);
            var seen = new HashSet<GridPoint>();
            foreach (var p in placements)
            {
                var (w, h) = Sizes[p.Piece];
                for (var dy = 0; dy < h; dy++)
                    for (var dx = 0; dx < w; dx++)
                    {
                        var cell = new GridPoint(p.Origin.X + dx, p.Origin.Y + dy);
                        Assert.That(cells.Contains(cell), Is.True, $"外にはみ出した: {cell.X},{cell.Y}");
                        Assert.That(seen.Add(cell), Is.True, $"重なった: {cell.X},{cell.Y}");
                    }
            }

            Assert.That((seen.Count, Covered(placements)), Is.EqualTo((cells.Count, cells.Count)));
            Assert.That(placements.Count, Is.LessThan(cells.Count), "大きい飾りでまとまっていない");
        }

        [Test]
        public void Same_Cells_Give_The_Same_Placements()
        {
            var a = PiecePacker.Pack(Rect(0, 0, 4, 4), Sizes);
            var b = PiecePacker.Pack(Rect(0, 0, 4, 4), Sizes);

            Assert.That(a, Is.EqualTo(b));
        }
    }
}
