using System;
using System.Collections.Generic;
using Unity.Entities;
using UnityEngine;

namespace THPerfection.Rounds
{
    /// <summary>
    /// Bakes enemy entity prefabs that round events reference by id
    /// (<see cref="RoundEventDefinition.EnemyPrefabId"/>). Place inside the ECS subscene,
    /// like <c>RoomCatalogEcsAuthoring</c>.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RoundEnemyRegistryAuthoring : MonoBehaviour
    {
        [Serializable]
        public struct Entry
        {
            public string PrefabId;
            public GameObject Prefab;
        }

        public List<Entry> Entries = new();

        public class Baker : Baker<RoundEnemyRegistryAuthoring>
        {
            public override void Bake(RoundEnemyRegistryAuthoring authoring)
            {
                Entity registry = GetEntity(TransformUsageFlags.None);
                AddComponent<RoundEnemyPrefabRegistryTag>(registry);
                DynamicBuffer<RoundEnemyPrefabEntry> buffer = AddBuffer<RoundEnemyPrefabEntry>(registry);

                for (int i = 0; i < authoring.Entries.Count; i++)
                {
                    Entry entry = authoring.Entries[i];
                    if (entry.Prefab == null || string.IsNullOrWhiteSpace(entry.PrefabId))
                        continue;

                    DependsOn(entry.Prefab);
                    buffer.Add(new RoundEnemyPrefabEntry
                    {
                        PrefabId = entry.PrefabId,
                        Prefab   = GetEntity(entry.Prefab, TransformUsageFlags.Dynamic),
                    });
                }
            }
        }
    }
}
