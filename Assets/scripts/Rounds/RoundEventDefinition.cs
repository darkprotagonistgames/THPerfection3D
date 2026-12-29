using System;
using System.Collections.Generic;
using UnityEngine;

namespace THPerfection.Rounds
{
    public enum RoundSpawnTarget : byte
    {
        [Tooltip("Rooms this event just added; falls back to a random room when none were added.")]
        RoomsAddedByThisEvent = 0,
        [Tooltip("One random existing room that the player is not standing in.")]
        RandomRoomAwayFromPlayer = 1,
        [Tooltip("Spread across random rooms the player is not standing in.")]
        SpreadAwayFromPlayer = 2,
    }

    [Serializable]
    public struct OmenWeight
    {
        public OmenType Omen;

        [Tooltip("Multiplies this event's weight while the omen is kept. 0 = cannot roll, 1 = no change, 3 = three times as likely.")]
        [Min(0f)] public float Multiplier;
    }

    /// <summary>
    /// One rollable round event. The event owns its likelihood: <see cref="BaseWeight"/> times the
    /// <see cref="OmenWeights"/> entry for each kept omen. Effects are applied by <see cref="RoundDirector"/>
    /// into the persistent run world (nothing is removed).
    /// </summary>
    [CreateAssetMenu(menuName = "THPerfection/Rounds/Round Event", fileName = "RoundEvent")]
    public sealed class RoundEventDefinition : ScriptableObject
    {
        public string EventId;

        public string DisplayName;

        [TextArea] public string Description;

        [Tooltip("Weight before omen multipliers.")]
        [Min(0f)] public float BaseWeight = 1f;

        [Tooltip("How each kept omen changes this event's weight. Omens not listed leave it unchanged.")]
        public List<OmenWeight> OmenWeights = new();

        [Tooltip("If not empty, the event can only roll when at least one kept omen is in this list.")]
        public List<OmenType> RequiresAnyOmen = new();

        [Header("Effect: add rooms")]
        [Min(0)] public int AddRooms;

        [Header("Effect: spawn enemies")]
        [Tooltip("Id from RoundEnemyRegistryAuthoring in the subscene. Empty = no spawn.")]
        public string EnemyPrefabId;

        [Min(0)] public int EnemyCountMin;
        [Min(0)] public int EnemyCountMax;

        public RoundSpawnTarget SpawnTarget = RoundSpawnTarget.RandomRoomAwayFromPlayer;

        [Tooltip("Spawn the whole group packed together in one spot, so it attacks as a swarm.")]
        public bool SpawnTogether;

        public string Id => string.IsNullOrWhiteSpace(EventId) ? name : EventId;

        public string Label => string.IsNullOrWhiteSpace(DisplayName) ? Id : DisplayName;

        public bool HasEnemySpawn => !string.IsNullOrWhiteSpace(EnemyPrefabId) && Mathf.Max(EnemyCountMin, EnemyCountMax) > 0;

        public float MultiplierFor(OmenType omen)
        {
            float result = 1f;
            for (int i = 0; i < OmenWeights.Count; i++)
            {
                if (OmenWeights[i].Omen == omen)
                    result *= OmenWeights[i].Multiplier;
            }

            return result;
        }
    }
}
