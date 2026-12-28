using Unity.Entities;
using UnityEngine;

/// <summary>A coin lying on the map. It stays until the player walks over it.</summary>
public struct Coin : IComponentData
{
    public int Value;

    /// <summary>XZ distance from the player at which the coin is collected.</summary>
    public float PickupRadius;
}

/// <summary>Bakes <see cref="Coin"/> on the coin prefab.</summary>
[DisallowMultipleComponent]
public sealed class CoinAuthoring : MonoBehaviour
{
    [Min(1)] public int Value = 1;

    [Tooltip("How close the player must be, in world units. The player's body radius is about 6.")]
    [Min(0f)] public float PickupRadius = 14f;

    public class Baker : Baker<CoinAuthoring>
    {
        public override void Bake(CoinAuthoring authoring)
        {
            Entity entity = GetEntity(TransformUsageFlags.Dynamic);
            AddComponent(entity, new Coin
            {
                Value = authoring.Value,
                PickupRadius = authoring.PickupRadius,
            });
        }
    }
}
