using Unity.Collections;
using Unity.Entities;
using UnityEngine;

/// <summary>Which type of enemy this is. Used to notice the first time a type is on screen.</summary>
public struct EnemyKind : IComponentData
{
    public FixedString64Bytes Id;
}

/// <summary>Bakes <see cref="EnemyKind"/>. Put it on the enemy prefab root, next to CharacterSettings.</summary>
[DisallowMultipleComponent]
public sealed class EnemyKindAuthoring : MonoBehaviour
{
    [Tooltip("Fixed id stored in the player's progress, e.g. zombi. Do not change it after release.")]
    public string EnemyId;

    public class Baker : Baker<EnemyKindAuthoring>
    {
        public override void Bake(EnemyKindAuthoring authoring)
        {
            if (string.IsNullOrWhiteSpace(authoring.EnemyId))
                return;

            Entity entity = GetEntity(TransformUsageFlags.Dynamic);
            AddComponent(entity, new EnemyKind { Id = authoring.EnemyId.Trim() });
        }
    }
}
