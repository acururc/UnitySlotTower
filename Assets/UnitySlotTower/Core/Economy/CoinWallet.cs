using System;

namespace UnitySlotTower.Core.Economy
{
    /// <summary>所持コイン。スロットと召喚で共有する。</summary>
    public sealed class CoinWallet
    {
        public CoinWallet(int coins)
        {
            if (coins < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(coins), coins, "所持コインが負");
            }

            Coins = coins;
        }

        public int Coins { get; private set; }

        /// <summary>これまでに支払った合計（<see cref="Reset"/> では変わらない）。ステージの簡易リザルトは差分で数える。</summary>
        public int TotalSpent { get; private set; }

        /// <summary>これまでに加えた合計（<see cref="Reset"/> では変わらない）。</summary>
        public int TotalAdded { get; private set; }

        /// <summary>足りれば支払って true、足りなければ何もせず false。</summary>
        public bool TrySpend(int amount)
        {
            if (amount < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(amount), amount, "支払いが負");
            }

            if (Coins < amount)
            {
                return false;
            }

            Coins -= amount;
            TotalSpent += amount;
            return true;
        }

        /// <summary>残高を指定の値にする（ステージのやり直し: spec 010 FR-201）。</summary>
        public void Reset(int coins)
        {
            if (coins < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(coins), coins, "所持コインが負");
            }

            Coins = coins;
        }

        public void Add(int amount)
        {
            if (amount < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(amount), amount, "加算が負");
            }

            Coins += amount;
            TotalAdded += amount;
        }
    }
}
