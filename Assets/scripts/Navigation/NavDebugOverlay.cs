#if UNITY_EDITOR
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Scene view overlay for navigation, toggled from the menu so no scene object is needed.
/// Draws an arrow on every tile toward its next step, and a line along each agent's heading.
/// </summary>
[InitializeOnLoad]
static class NavDebugOverlay
{
    const string MenuPath = "THPerfection/Navigation/Show Nav Overlay";
    const string PrefKey = "THPerfection.NavOverlay";
    const float Height = 2f;

    static NavDebugOverlay()
    {
        SceneView.duringSceneGui += Draw;
    }

    static bool Enabled
    {
        get => EditorPrefs.GetBool(PrefKey, false);
        set => EditorPrefs.SetBool(PrefKey, value);
    }

    [MenuItem(MenuPath)]
    static void Toggle()
    {
        Enabled = !Enabled;
        SceneView.RepaintAll();
    }

    [MenuItem(MenuPath, true)]
    static bool ToggleValidate()
    {
        Menu.SetChecked(MenuPath, Enabled);
        return true;
    }

    static void Draw(SceneView view)
    {
        if (Event.current.type != EventType.Repaint || !Application.isPlaying || !Enabled)
            return;

        World world = World.DefaultGameObjectInjectionWorld;
        if (world == null || !world.IsCreated)
            return;

        EntityManager em = world.EntityManager;
        using EntityQuery mapQuery = em.CreateEntityQuery(ComponentType.ReadOnly<NavMap>());
        if (!mapQuery.TryGetSingleton(out NavMap map))
            return;

        using EntityQuery configQuery = em.CreateEntityQuery(ComponentType.ReadOnly<BuildingSpatialConfig>());
        float y = configQuery.TryGetSingleton(out BuildingSpatialConfig config) ? config.MainFloorY + Height : Height;

        DrawTiles(in map, y);
        DrawAgents(em, y);
    }

    static void DrawTiles(in NavMap map, float y)
    {
        int slot = 0;
        while (slot < map.Fields.Length && !map.Fields[slot].HasDistances)
            slot++;

        Handles.color = Color.yellow;
        for (int i = 0; i < map.Grid.TileCount; i++)
        {
            int2 tile = map.Grid.TileAt(i);
            if (!map.Grid.IsWalkable(tile))
                continue;

            float2 center = map.Grid.TileCenter(tile);
            Handles.DrawWireCube(TopDownPlane.ToPosition(center, y), Vector3.one * (map.Grid.TileSize * 0.08f));
            if (slot == map.Fields.Length)
                continue;

            int offset = slot * map.Grid.TileCount;
            int best = -1;
            int bestCost = map.Distances[offset + i];
            for (int direction = 0; direction < NavGrid.DirectionCount; direction++)
            {
                if (!map.Grid.CanStep(i, direction))
                    continue;

                int cost = map.Distances[offset + map.Grid.IndexOf(tile + NavGrid.Direction(direction))];
                if (cost < bestCost)
                {
                    bestCost = cost;
                    best = direction;
                }
            }

            if (best >= 0)
            {
                float2 end = center + math.normalize((float2)NavGrid.Direction(best)) * map.Grid.TileSize * 0.4f;
                Handles.DrawLine(TopDownPlane.ToPosition(center, y), TopDownPlane.ToPosition(end, y));
            }
        }
    }

    static void DrawAgents(EntityManager em, float y)
    {
        using EntityQuery query = em.CreateEntityQuery(
            ComponentType.ReadOnly<NavAgent>(), ComponentType.ReadOnly<LocalTransform>());
        using NativeArray<NavAgent> agents = query.ToComponentDataArray<NavAgent>(Allocator.Temp);
        using NativeArray<LocalTransform> transforms = query.ToComponentDataArray<LocalTransform>(Allocator.Temp);

        Handles.color = Color.white;
        for (int i = 0; i < agents.Length; i++)
        {
            float2 position = TopDownPlane.FromPosition(transforms[i].Position);
            float2 end = position + agents[i].Heading * (10f + 20f * agents[i].SpeedScale);
            Handles.DrawLine(TopDownPlane.ToPosition(position, y), TopDownPlane.ToPosition(end, y), 3f);
        }
    }
}
#endif
