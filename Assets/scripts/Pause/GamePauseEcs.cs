using Unity.Entities;

/// <summary>Singleton present while <see cref="GamePause.IsPaused"/>. Gameplay systems that do not scale by delta time early-out on it.</summary>
public struct GamePausedTag : IComponentData
{
}

/// <summary>
/// Mirrors <see cref="GamePause"/> into the <see cref="GamePausedTag"/> singleton at the start of each frame,
/// before simulation runs.
/// </summary>
[UpdateInGroup(typeof(InitializationSystemGroup))]
public partial class GamePauseSyncSystem : SystemBase
{
    EntityQuery _pausedQuery;

    protected override void OnCreate()
    {
        _pausedQuery = GetEntityQuery(ComponentType.ReadOnly<GamePausedTag>());
    }

    protected override void OnUpdate()
    {
        bool paused = GamePause.IsPaused;
        bool tagged = !_pausedQuery.IsEmptyIgnoreFilter;

        if (paused && !tagged)
        {
            Entity e = EntityManager.CreateEntity(typeof(GamePausedTag));
            EntityManager.SetName(e, "GamePaused");
        }
        else if (!paused && tagged)
        {
            EntityManager.DestroyEntity(_pausedQuery);
        }
    }
}
