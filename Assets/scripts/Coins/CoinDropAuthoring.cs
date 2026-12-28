using Unity.Entities;
using UnityEngine;

/// <summary>This entity may leave a coin where it dies.</summary>
public struct CoinDrop : IComponentData
{
    public Entity CoinPrefab;

    /// <summary>0 = never, 1 = always.</summary>
    public float Chance;
}

/// <summary>Bakes <see cref="CoinDrop"/>. Put it on the enemy prefab root, next to CharacterSettings.</summary>
[DisallowMultipleComponent]
public sealed class CoinDropAuthoring : MonoBehaviour
{
    public GameObject CoinPrefab;

    [Tooltip("Chance to drop the coin on death. GUESS: 0.25.")]
    [Range(0f, 1f)] public float Chance = 0.25f;

    public class Baker : Baker<CoinDropAuthoring>
    {
        public override void Bake(CoinDropAuthoring authoring)
        {
            if (authoring.CoinPrefab == null)
                return;

            Entity entity = GetEntity(TransformUsageFlags.Dynamic);
            AddComponent(entity, new CoinDrop
            {
                CoinPrefab = GetEntity(authoring.CoinPrefab, TransformUsageFlags.Dynamic),
                Chance = authoring.Chance,
            });
        }
    }
}
