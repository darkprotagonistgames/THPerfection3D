using THPerfection.GeneratedEvents;
using Unity.Collections;
using Unity.Entities;

/// <summary>
/// Emits <see cref="deathEvent"/> when a damage victim's <see cref="Health"/> reaches zero or below.
/// Emits at most one death per victim per frame, even when several lethal hits land together.
/// </summary>
[UpdateInGroup(typeof(SimulationSystemGroup))]
[UpdateAfter(typeof(DamageHealthSystem))]
[UpdateBefore(typeof(CleanupAllEcsEventsSystem))]
public partial class DeathFromHealthSystem : SystemBase
{
    protected override void OnUpdate()
    {
        var healthLookup = SystemAPI.GetComponentLookup<Health>(true);
        healthLookup.Update(this);

        var ecb = new EntityCommandBuffer(Allocator.Temp);
        var emitted = new NativeHashSet<Entity>(16, Allocator.Temp);

        foreach (var ev in SystemAPI.Query<RefRO<damageEvent>>())
        {
            if (!ev.ValueRO.Enabled)
                continue;

            Entity victim = ev.ValueRO.Sender;
            if (!healthLookup.HasComponent(victim))
                continue;

            if (healthLookup[victim].Value > 0f)
                continue;

            // Several damage events can target the same victim this frame.
            if (!emitted.Add(victim))
                continue;

            victim.CreatedeathEvent(ecb);
        }

        ecb.Playback(EntityManager);
        ecb.Dispose();
        emitted.Dispose();
    }
}
