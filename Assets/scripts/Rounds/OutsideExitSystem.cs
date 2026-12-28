using THPerfection.Rounds;
using Unity.Entities;

/// <summary>
/// Tells <see cref="MapExitDirector"/> when the player steps from a room to outside the building.
/// Walls and closed doors are solid, so an outside door is the only way there.
/// </summary>
[UpdateInGroup(typeof(SimulationSystemGroup))]
[UpdateAfter(typeof(SpatialOccupancyUpdateSystem))]
[UpdateBefore(typeof(SpatialOccupancyCleanupSystem))]
public partial class OutsideExitSystem : SystemBase
{
    protected override void OnUpdate()
    {
        foreach (var change in SystemAPI.Query<RefRO<RoomChanged>>().WithAll<PlayerMovementData>())
        {
            if (change.ValueRO.PreviousRoomInstanceId != 0
                && change.ValueRO.CurrentRoomInstanceId == 0
                && MapExitDirector.Instance != null)
                MapExitDirector.Instance.RequestExit();
        }
    }
}
