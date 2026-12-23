using System.Collections.Generic;

namespace THPerfection.Rounds
{
    /// <summary>
    /// Omen draw and used piles. Discarded omens return to the draw pile at once; kept omens wait in
    /// the used pile, which is shuffled back in when a draw finds nothing left to draw.
    /// The draw pile is unordered: <see cref="RoundRoller.DrawOmens"/> picks from it by weight.
    /// </summary>
    public sealed class OmenDeck
    {
        readonly List<OmenDefinition> _drawPile = new();
        readonly List<OmenDefinition> _usedPile = new();

        public IReadOnlyList<OmenDefinition> DrawPile => _drawPile;
        public IReadOnlyList<OmenDefinition> UsedPile => _usedPile;

        /// <summary>Starts over with every distinct omen in <paramref name="pool"/> in the draw pile.</summary>
        public void Reset(IReadOnlyList<OmenDefinition> pool)
        {
            _drawPile.Clear();
            _usedPile.Clear();
            for (int i = 0; i < pool.Count; i++)
                AddDistinct(_drawPile, pool[i]);
        }

        /// <summary>
        /// Takes up to <paramref name="count"/> distinct omens out of the deck, reshuffling the used pile
        /// in if the draw pile runs out partway. Returns fewer only when both piles run out.
        /// </summary>
        public List<OmenDefinition> Draw(uint seed, int count = RoundRoller.OmensOffered)
        {
            List<OmenDefinition> drawn = TakeFromDrawPile(seed, count);
            if (drawn.Count < count && _usedPile.Count > 0)
            {
                _drawPile.AddRange(_usedPile);
                _usedPile.Clear();
                drawn.AddRange(TakeFromDrawPile(RoundRoller.SeedFor(seed, drawn.Count, 1), count - drawn.Count));
            }

            return drawn;
        }

        /// <summary>Puts a discarded omen straight back into the draw pile.</summary>
        public void Discard(OmenDefinition omen) => AddDistinct(_drawPile, omen);

        /// <summary>Sets a kept omen aside until the next reshuffle.</summary>
        public void Use(OmenDefinition omen) => AddDistinct(_usedPile, omen);

        List<OmenDefinition> TakeFromDrawPile(uint seed, int count)
        {
            List<OmenDefinition> taken = RoundRoller.DrawOmens(_drawPile, seed, count);
            foreach (OmenDefinition omen in taken)
                _drawPile.Remove(omen);
            return taken;
        }

        static void AddDistinct(List<OmenDefinition> pile, OmenDefinition omen)
        {
            if (omen != null && !pile.Contains(omen))
                pile.Add(omen);
        }
    }
}
