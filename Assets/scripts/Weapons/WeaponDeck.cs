using System;
using System.Collections.Generic;

namespace THPerfection.Weapons
{
    /// <summary>
    /// Runtime weapon deck: draw pile, a hand of <see cref="HandSize"/> cards and the equipped card.
    /// Selecting a hand card equips it, discards the rest of the hand (and the previously equipped
    /// card), then draws a fresh hand. When the draw pile is empty nothing is drawn; the discard pile
    /// only comes back through <see cref="ShuffleIn"/>, which runs each time the player leaves the map.
    /// Plain C# so it can be unit tested without a scene.
    /// </summary>
    public sealed class WeaponDeck<TCard> where TCard : class
    {
        public const int HandSize = 4;

        readonly List<TCard> _drawPile;
        readonly List<TCard> _discardPile = new();
        readonly TCard[] _hand = new TCard[HandSize];

        /// <summary>Raised after the hand, equipped card or piles change.</summary>
        public event Action Changed;

        /// <param name="cards">Starting cards; shuffled with <paramref name="seed"/>.</param>
        public WeaponDeck(IEnumerable<TCard> cards, uint seed)
        {
            _drawPile = new List<TCard>();
            foreach (TCard card in cards)
            {
                if (card != null)
                    _drawPile.Add(card);
            }

            Shuffle(_drawPile, seed == 0 ? 1u : seed);
        }

        public int DrawPileCount => _drawPile.Count;
        public int DiscardPileCount => _discardPile.Count;
        public IReadOnlyList<TCard> Hand => _hand;
        public IReadOnlyList<TCard> DiscardPile => _discardPile;
        public TCard Equipped { get; private set; }

        public int HandCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < HandSize; i++)
                    if (_hand[i] != null)
                        n++;
                return n;
            }
        }

        /// <summary>Fills empty hand slots from the top of the draw pile. Used for the opening hand.</summary>
        public void DrawToFill()
        {
            for (int i = 0; i < HandSize && _drawPile.Count > 0; i++)
            {
                if (_hand[i] != null)
                    continue;
                _hand[i] = _drawPile[_drawPile.Count - 1];
                _drawPile.RemoveAt(_drawPile.Count - 1);
            }

            Changed?.Invoke();
        }

        /// <summary>
        /// Equips the card in <paramref name="slot"/>, discards the rest of the hand and the old
        /// equipped card, then draws up to <see cref="HandSize"/> new cards. False if the slot is empty.
        /// </summary>
        public bool Select(int slot)
        {
            if (slot < 0 || slot >= HandSize || _hand[slot] == null)
                return false;

            if (Equipped != null)
                _discardPile.Add(Equipped);

            Equipped = _hand[slot];
            _hand[slot] = null;

            for (int i = 0; i < HandSize; i++)
            {
                if (_hand[i] == null)
                    continue;
                _discardPile.Add(_hand[i]);
                _hand[i] = null;
            }

            DrawToFill();
            return true;
        }

        /// <summary>
        /// Shuffles the whole discard pile and any <paramref name="newCards"/> into the draw pile, then
        /// fills empty hand slots. The hand and the equipped card stay as they are.
        /// </summary>
        public void ShuffleIn(IEnumerable<TCard> newCards, uint seed)
        {
            _drawPile.AddRange(_discardPile);
            _discardPile.Clear();
            if (newCards != null)
            {
                foreach (TCard card in newCards)
                {
                    if (card != null)
                        _drawPile.Add(card);
                }
            }

            Shuffle(_drawPile, seed == 0 ? 1u : seed);
            DrawToFill();
        }

        static void Shuffle(List<TCard> list, uint seed)
        {
            var rng = new Unity.Mathematics.Random(seed);
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.NextInt(0, i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }
    }
}
