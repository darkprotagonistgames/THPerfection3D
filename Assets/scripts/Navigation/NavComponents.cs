using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

/// <summary>
/// Routes this entity to <see cref="Target"/> around the building's walls.
/// Works together with <see cref="MoveToTarget"/>, which <see cref="NavSteeringSystem"/> writes.
/// </summary>
public struct NavAgent : IComponentData
{
    /// <summary>Entity to walk to. <see cref="FollowPlayerSystem"/> sets it on entities with <see cref="FollowPlayerTag"/>.</summary>
    public Entity Target;

    /// <summary>Fastest turn, in radians per second.</summary>
    public float TurnRate;

    /// <summary>Distance to keep from other agents and from the target.</summary>
    public float Spacing;

    /// <summary>Current unit walking direction on XZ. Zero until the first update.</summary>
    public float2 Heading;

    /// <summary>Fraction of max speed used this frame. Drops when the crowd ahead is packed.</summary>
    public float SpeedScale;

    /// <summary>Sideways shuffle away from crowding neighbors, as a fraction of max speed. Not limited by <see cref="TurnRate"/>.</summary>
    public float2 Nudge;
}

/// <summary>One shared distance map: every agent with the same target reads the same one.</summary>
public struct NavField
{
    /// <summary><see cref="Entity.Null"/> when the slot is free.</summary>
    public Entity Target;
    public float2 TargetPosition;
    public int2 TargetTile;

    /// <summary>False until the target has stood on a walkable tile.</summary>
    public bool HasDistances;
}

/// <summary>Singleton owned by <see cref="NavSteeringSystem"/>: the building grid and its distance maps.</summary>
public struct NavMap : IComponentData
{
    /// <summary>How many different targets can be routed to at once.</summary>
    public const int MaxTargets = 16;

    public uint LayoutVersion;
    public NavGrid Grid;
    public NativeArray<NavField> Fields;

    /// <summary><see cref="MaxTargets"/> blocks of <see cref="NavGrid.TileCount"/> costs.</summary>
    public NativeArray<int> Distances;

    public int FindField(Entity target)
    {
        if (target == Entity.Null)
            return -1;

        for (int i = 0; i < Fields.Length; i++)
        {
            if (Fields[i].Target == target)
                return i;
        }

        return -1;
    }
}
