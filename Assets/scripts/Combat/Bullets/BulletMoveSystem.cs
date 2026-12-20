using Unity.Burst;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Physics.Systems;
using Unity.Transforms;

/// <summary>
/// Integrates <see cref="BulletData"/> (acceleration, speed cap, turn rate) each fixed step.
/// Bullets with a (kinematic) physics body get their <see cref="PhysicsVelocity"/> set so physics
/// moves them and trigger events stay continuous; bullets without one are moved directly.
/// </summary>
[BurstCompile]
[UpdateInGroup(typeof(FixedStepSimulationSystemGroup))]
[UpdateBefore(typeof(PhysicsSystemGroup))]
public partial struct BulletMoveSystem : ISystem
{
    [BurstCompile]
    public void OnCreate(ref SystemState state)
    {
        state.RequireForUpdate<BulletData>();
    }

    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        float deltaTime = SystemAPI.Time.DeltaTime;
        new PhysicsBulletJob { DeltaTime = deltaTime }.ScheduleParallel();
        new TransformBulletJob { DeltaTime = deltaTime }.ScheduleParallel();
    }

    static void Step(ref BulletData bullet, float deltaTime)
    {
        if (bullet.TurnRateRadians != 0f)
        {
            math.sincos(bullet.TurnRateRadians * deltaTime, out float s, out float c);
            float2 d = bullet.Direction;
            bullet.Direction = math.normalizesafe(new float2(d.x * c - d.y * s, d.x * s + d.y * c), d);
        }

        bullet.Speed = math.max(0f, bullet.Speed + bullet.Acceleration * deltaTime);
        if (bullet.MaxSpeed > 0f)
            bullet.Speed = math.min(bullet.Speed, bullet.MaxSpeed);
    }

    [BurstCompile]
    public partial struct PhysicsBulletJob : IJobEntity
    {
        public float DeltaTime;

        public void Execute(ref BulletData bullet, ref LocalTransform transform, ref PhysicsVelocity velocity)
        {
            Step(ref bullet, DeltaTime);
            float2 v = bullet.Direction * bullet.Speed;
            velocity.Linear = new float3(v.x, 0f, v.y);
            velocity.Angular = float3.zero;
            transform.Rotation = BulletPatternSystem.FacingRotation(bullet.Direction);
        }
    }

    [BurstCompile]
    [WithNone(typeof(PhysicsVelocity))]
    public partial struct TransformBulletJob : IJobEntity
    {
        public float DeltaTime;

        public void Execute(ref BulletData bullet, ref LocalTransform transform)
        {
            Step(ref bullet, DeltaTime);
            float2 v = bullet.Direction * bullet.Speed * DeltaTime;
            transform.Position += new float3(v.x, 0f, v.y);
            transform.Rotation = BulletPatternSystem.FacingRotation(bullet.Direction);
        }
    }
}
