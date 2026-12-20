using System.Collections.Generic;
using NUnit.Framework;

namespace THPerfection.Weapons.Tests
{
    public sealed class WeaponDeckTests
    {
        sealed class Card
        {
            public readonly string Name;
            public Card(string name) => Name = name;
            public override string ToString() => Name;
        }

        static List<Card> Cards(int count)
        {
            var list = new List<Card>();
            for (int i = 0; i < count; i++)
                list.Add(new Card("c" + i));
            return list;
        }

        [Test]
        public void OpeningHand_DrawsFour()
        {
            var deck = new WeaponDeck<Card>(Cards(10), 7);
            deck.DrawToFill();

            Assert.AreEqual(4, deck.HandCount);
            Assert.AreEqual(6, deck.DrawPileCount);
            Assert.IsNull(deck.Equipped);
        }

        [Test]
        public void Select_EquipsCard_DiscardsRest_DrawsNewHand()
        {
            var deck = new WeaponDeck<Card>(Cards(10), 7);
            deck.DrawToFill();
            Card picked = deck.Hand[2];

            Assert.IsTrue(deck.Select(2));

            Assert.AreSame(picked, deck.Equipped);
            Assert.AreEqual(3, deck.DiscardPileCount);
            Assert.AreEqual(4, deck.HandCount);
            Assert.AreEqual(2, deck.DrawPileCount);
        }

        [Test]
        public void Select_DiscardsPreviouslyEquipped()
        {
            var deck = new WeaponDeck<Card>(Cards(10), 7);
            deck.DrawToFill();
            deck.Select(0);
            Card first = deck.Equipped;
            deck.Select(0);

            CollectionAssert.Contains(deck.DiscardPile, first);
            Assert.AreEqual(7, deck.DiscardPileCount);
        }

        [Test]
        public void EmptyDrawPile_DrawsWhatIsLeft_ThenNothing()
        {
            var deck = new WeaponDeck<Card>(Cards(6), 3);
            deck.DrawToFill();
            deck.Select(0); // 2 left in pile -> hand of 2

            Assert.AreEqual(2, deck.HandCount);
            Assert.AreEqual(0, deck.DrawPileCount);

            int slot = deck.Hand[0] != null ? 0 : deck.Hand[1] != null ? 1 : deck.Hand[2] != null ? 2 : 3;
            Assert.IsTrue(deck.Select(slot));
            Assert.AreEqual(0, deck.HandCount);
            Assert.IsNotNull(deck.Equipped);
        }

        [Test]
        public void Select_EmptySlot_ReturnsFalse()
        {
            var deck = new WeaponDeck<Card>(Cards(2), 3);
            deck.DrawToFill();

            int empty = deck.Hand[3] == null ? 3 : deck.Hand[2] == null ? 2 : 1;
            Assert.IsFalse(deck.Select(empty));
            Assert.IsNull(deck.Equipped);
        }

        [Test]
        public void SameSeed_SameOrder()
        {
            List<Card> cards = Cards(12);
            var a = new WeaponDeck<Card>(cards, 99);
            var b = new WeaponDeck<Card>(cards, 99);
            a.DrawToFill();
            b.DrawToFill();

            for (int i = 0; i < WeaponDeck<Card>.HandSize; i++)
                Assert.AreSame(a.Hand[i], b.Hand[i]);
        }
    }
}
