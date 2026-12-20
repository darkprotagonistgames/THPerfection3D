using Unity.Collections;
using Unity.Entities;

namespace THPerfection.Rounds
{
    /// <summary>Singleton mirror of the current round so ECS systems can read the kept omen pair.</summary>
    public struct RoundStateSingleton : IComponentData
    {
        public int RoundIndex;
        public RoundPhase Phase;
        public OmenType KeptOmenA;
        public OmenType KeptOmenB;
    }

    /// <summary>Stamped on enemies spawned by a round event (debug, future per-round rules).</summary>
    public struct SpawnedByRound : IComponentData
    {
        public int RoundIndex;
    }

    public struct RoundEnemyPrefabRegistryTag : IComponentData
    {
    }

    /// <summary>Id → baked entity prefab that round events can spawn.</summary>
    public struct RoundEnemyPrefabEntry : IBufferElementData
    {
        public FixedString64Bytes PrefabId;
        public Entity Prefab;
    }
}
