using UnitySlotTower.Core.Simulation;

namespace UnitySlotTower.Tests.PlayMode
{
    /// <summary>
    /// いつも範囲の最初の値を返す乱数。<c>RunController.RandomOverride</c> に入れると、出現はいつもパターン1になる（spec 019）。
    /// </summary>
    internal sealed class FirstChoiceRandom : IRandom
    {
        public int NextInt(int minInclusive, int maxExclusive) => minInclusive;

        public double NextDouble() => 0.0;
    }
}
