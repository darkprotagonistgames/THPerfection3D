using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace THPerfection.Rounds.Tests
{
    public sealed class OmenDeckTests
    {
        readonly List<OmenDefinition> _pool = new();
        OmenDeck _deck;

        [SetUp]
        public void SetUp()
        {
            for (int i = 0; i < 6; i++)
                _pool.Add(ScriptableObject.CreateInstance<OmenDefinition>());

            _deck = new OmenDeck();
            _deck.Reset(_pool);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (OmenDefinition omen in _pool)
                Object.DestroyImmediate(omen);
            _pool.Clear();
        }

        [Test]
        public void Discard_ReturnsToDrawPile_UsedDoesNot()
        {
            List<OmenDefinition> drawn = _deck.Draw(1);
            _deck.Discard(drawn[0]);
            _deck.Use(drawn[1]);
            _deck.Use(drawn[2]);

            Assert.AreEqual(4, _deck.DrawPile.Count);
            CollectionAssert.Contains(_deck.DrawPile, drawn[0]);
            CollectionAssert.AreEquivalent(new[] { drawn[1], drawn[2] }, _deck.UsedPile);
        }

        [Test]
        public void Draw_ReshufflesUsedPileWhenEmptyPartway()
        {
            for (uint seed = 1; seed < 50; seed++)
            {
                _deck.Reset(_pool);
                foreach (OmenDefinition omen in _deck.Draw(seed, 4))
                    _deck.Use(omen);
                OmenDefinition[] left = _deck.DrawPile.ToArray();

                List<OmenDefinition> drawn = _deck.Draw(seed);

                Assert.AreEqual(3, drawn.Distinct().Count());
                CollectionAssert.IsSubsetOf(left, drawn);
                Assert.AreEqual(3, _deck.DrawPile.Count);
                Assert.AreEqual(0, _deck.UsedPile.Count);
            }
        }

        [Test]
        public void Draw_DoesNotReshuffleWhileDrawPileCoversIt()
        {
            foreach (OmenDefinition omen in _deck.Draw(1))
                _deck.Use(omen);

            Assert.AreEqual(3, _deck.Draw(2).Count);
            Assert.AreEqual(0, _deck.DrawPile.Count);
            Assert.AreEqual(3, _deck.UsedPile.Count);
        }

        [Test]
        public void Rounds_AlwaysOfferThreeDistinctAndLoseNoOmens()
        {
            for (uint round = 1; round <= 100; round++)
            {
                List<OmenDefinition> drawn = _deck.Draw(round);
                Assert.AreEqual(3, drawn.Distinct().Count(), $"Round {round}");

                _deck.Discard(drawn[0]);
                _deck.Use(drawn[1]);
                _deck.Use(drawn[2]);
                CollectionAssert.AreEquivalent(_pool, _deck.DrawPile.Concat(_deck.UsedPile));
            }
        }

        [Test]
        public void Reset_ClearsUsedPile()
        {
            foreach (OmenDefinition omen in _deck.Draw(1))
                _deck.Use(omen);

            _deck.Reset(_pool);

            CollectionAssert.AreEquivalent(_pool, _deck.DrawPile);
            Assert.AreEqual(0, _deck.UsedPile.Count);
        }
    }
}
