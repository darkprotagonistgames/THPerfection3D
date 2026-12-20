using System;
using System.Collections.Generic;
using UnityEngine;

namespace THPerfection.Weapons
{
    /// <summary>Starting contents of the player's weapon deck: each card and how many copies of it.</summary>
    [CreateAssetMenu(menuName = "THPerfection/Weapons/Weapon Deck", fileName = "WeaponDeck")]
    public sealed class WeaponDeckDefinition : ScriptableObject
    {
        [Serializable]
        public struct Entry
        {
            public WeaponCardDefinition Card;
            [Min(0)] public int Copies;
        }

        public List<Entry> Cards = new();

        /// <summary>Every copy of every card, in list order (unshuffled).</summary>
        public List<WeaponCardDefinition> BuildCardList()
        {
            var cards = new List<WeaponCardDefinition>();
            foreach (Entry entry in Cards)
            {
                if (entry.Card == null)
                    continue;
                for (int i = 0; i < entry.Copies; i++)
                    cards.Add(entry.Card);
            }
            return cards;
        }
    }
}
