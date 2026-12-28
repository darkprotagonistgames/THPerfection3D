using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;

/// <summary>
/// Applies <see cref="NavAgent.SpeedScale"/> to the velocity from <see cref="MoveToSystem"/> and
/// removes any part of it that would carry the agent through a wall.
/// </summary>
[BurstCompile]
[UpdateAfter(typeof(MoveToSystem))]
[UpdateBefore(typeof(FaceVelocityRotationSystem))]
public partial struct NavVelocitySystem : ISystem
{
    [BurstCompile]
    public void OnCreate(ref SystemState state)
    {
        state.RequireForUpdate<NavMap>();
        state.RequireForUpdate<NavAgent>();
    }

    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        state.Dependency = new LimitVelocityJob
        {
            Grid = SystemAPI.GetSingleton<NavMap>().Grid,
            LookAheadSeconds = math.max(SystemAPI.Time.DeltaTime, 1f / 60f) * 2f,
        }.ScheduleParallel(state.Dependency);
    }

    [BurstCompile]
    partial struct LimitVelocityJob : IJobEntity
    {
        /// <summary>Gap kept between an agent's center and a wall it walks into.</summary>
        const float WallGap = 5f;

        [ReadOnly] public NavGrid Grid;
        public float LookAheadSeconds;

        void Execute(
            ref PhysicsVelocity physicsVelocity,
            in LocalTransform transform,
            in NavAgent agent,
            in MoveToStatsReference stats)
        {
            float2 velocity = TopDownPlane.FromPosition(physicsVelocity.Linear);
            float maxSpeed = stats.Stats.Value.MaxMoveSpeed * agent.SpeedScale;
            float speed = math.length(velocity);
            if (speed > maxSpeed)
                velocity *= maxSpeed / speed;
            velocity += agent.Nudge * stats.Stats.Value.MaxMoveSpeed;

            float2 position = TopDownPlane.FromPosition(transform.Position);
            if (Grid.IsWalkable(Grid.WorldToTile(position)) && !IsClear(position, velocity))
            {
                // Slide along the wall on whichever axis is still open.
                float2 alongX = new float2(velocity.x, 0f);
                float2 alongZ = new float2(0f, velocity.y);
                bool preferX = math.abs(velocity.x) >= math.abs(velocity.y);
                float2 first = preferX ? alongX : alongZ;
                float2 second = preferX ? alongZ : alongX;
                velocity = IsClear(position, first) ? first
                    : IsClear(position, second) ? second
                    : float2.zero;
            }

            physicsVelocity.Linear = TopDownPlane.ToLinear(velocity, physicsVelocity.Linear.y);
        }

        bool IsClear(float2 position, float2 velocity) =>
            Grid.CanWalk(position, position + velocity * LookAheadSeconds + math.normalizesafe(velocity) * WallGap);
    }
}
