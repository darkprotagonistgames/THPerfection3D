using System.Collections.Generic;
using THPerfection.Weapons;
using Unity.Collections;
using Unity.Entities;
using UnityEngine;

/// <summary>
/// Bakes weapon-system prefab entity references keyed by <see cref="WeaponCardDefinition.Id"/> for
/// <see cref="PlayerInventoryManager"/>. Place on a GameObject inside your ECS subscene and list every
/// weapon card the player can draw (menu THPerfection/UI/Set Up Sample Scene HUD fills it).
/// </summary>
[DisallowMultipleComponent]
public class PlayerWeaponCatalogAuthoring : MonoBehaviour
{
    [Tooltip("Every weapon card that can be drawn. Each card's WeaponSystemPrefab is baked under its id.")]
    public List<WeaponCardDefinition> Cards = new();

    public class Baker : Baker<PlayerWeaponCatalogAuthoring>
    {
        public override void Bake(PlayerWeaponCatalogAuthoring authoring)
        {
            Entity entity = GetEntity(TransformUsageFlags.None);
            AddComponent<PlayerWeaponCatalogTag>(entity);

            DynamicBuffer<PlayerWeaponPrefabEntry> buffer = AddBuffer<PlayerWeaponPrefabEntry>(entity);
            var seen = new HashSet<string>();

            foreach (WeaponCardDefinition card in authoring.Cards)
            {
                if (card == null)
                    continue;

                DependsOn(card);
                GameObject prefab = card.WeaponSystemPrefab;
                if (prefab == null || !seen.Add(card.Id))
                    continue;

                DependsOn(prefab);
                buffer.Add(new PlayerWeaponPrefabEntry
                {
                    WeaponId = new FixedString64Bytes(card.Id),
                    PrefabEntity = GetEntity(prefab, TransformUsageFlags.Dynamic),
                });
            }
        }
    }
}

/// <summary>Baked singleton marker for <see cref="PlayerWeaponCatalogAuthoring"/>.</summary>
public struct PlayerWeaponCatalogTag : IComponentData { }

/// <summary>Baked weapon-system prefab reference for one weapon card id.</summary>
public struct PlayerWeaponPrefabEntry : IBufferElementData
{
    public FixedString64Bytes WeaponId;
    public Entity PrefabEntity;
}
