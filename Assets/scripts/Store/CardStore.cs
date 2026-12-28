using System;
using System.Collections.Generic;

namespace THPerfection.Store
{
    /// <summary>
    /// One store visit: a few random cards, each of which can be bought once.
    /// Plain C# so it can be unit tested without a scene.
    /// </summary>
    public sealed class CardStore<TCard> where TCard : class
    {
        public const int OfferCount = 3;

        readonly List<TCard> _offers = new();
        readonly List<TCard> _bought = new();
        readonly bool[] _sold = new bool[OfferCount];
        readonly Func<TCard, int> _priceOf;
        readonly Func<int, bool> _trySpend;

        /// <param name="stock">Cards that may be offered. Repeats count once.</param>
        /// <param name="trySpend">Takes the price from the player, or returns false when they cannot pay.</param>
        public CardStore(IEnumerable<TCard> stock, uint seed, Func<TCard, int> priceOf, Func<int, bool> trySpend)
        {
            _priceOf = priceOf;
            _trySpend = trySpend;

            var pool = new List<TCard>();
            foreach (TCard card in stock)
            {
                if (card != null && !pool.Contains(card))
                    pool.Add(card);
            }

            var rng = new Unity.Mathematics.Random(seed == 0 ? 1u : seed);
            while (_offers.Count < OfferCount && pool.Count > 0)
            {
                int pick = rng.NextInt(pool.Count);
                _offers.Add(pool[pick]);
                pool.RemoveAt(pick);
            }
        }

        public IReadOnlyList<TCard> Offers => _offers;
        public IReadOnlyList<TCard> Bought => _bought;

        public int PriceOf(int index) => _priceOf(_offers[index]);
        public bool IsSold(int index) => _sold[index];

        /// <summary>Buys an offer. False if there is no such offer, it is sold, or the player cannot pay.</summary>
        public bool TryBuy(int index)
        {
            if (index < 0 || index >= _offers.Count || _sold[index] || !_trySpend(PriceOf(index)))
                return false;

            _sold[index] = true;
            _bought.Add(_offers[index]);
            return true;
        }
    }
}
