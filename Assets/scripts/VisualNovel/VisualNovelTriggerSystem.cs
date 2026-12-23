using THPerfection.GeneratedEvents;
using THPerfection.VisualNovel;
using Unity.Collections;
using Unity.Entities;
using Unity.Transforms;
using UnityEngine;

/// <summary>
/// Reports player death, room entry and newly visible <see cref="EnemyKind"/>s to
/// <see cref="VisualNovelDirector"/>. Managed because the director and camera are GameObjects.
/// </summary>
[UpdateInGroup(typeof(SimulationSystemGroup))]
[UpdateAfter(typeof(EnableAllEcsEventsSystem))]
[UpdateBefore(typeof(DeathSystem))]
[UpdateBefore(typeof(CleanupAllEcsEventsSystem))]
public partial class VisualNovelTriggerSystem : SystemBase
{
    protected override void OnUpdate()
    {
        VisualNovelDirector director = VisualNovelDirector.Instance;
        if (director == null)
            return;

        foreach (var ev in SystemAPI.Query<RefRO<deathEvent>>())
        {
            if (ev.ValueRO.Enabled && SystemAPI.HasComponent<PlayerMovementData>(ev.ValueRO.Sender))
                VisualNovelDirector.Trigger(VisualNovelTrigger.PlayerDeath);
        }

        foreach (var ev in SystemAPI.Query<RefRO<playerRoomChangedEvent>>())
        {
            if (ev.ValueRO.Enabled && TryGetTemplateId(ev.ValueRO.currentRoomId, out string templateId))
                VisualNovelDirector.Trigger(VisualNovelTrigger.RoomEntered, templateId);
        }

        // Nobody is looking while paused, or once the player is gone.
        if (!GamePause.IsPaused && SystemAPI.HasSingleton<PlayerMovementData>())
            CheckEnemies(director);
    }

    bool TryGetTemplateId(int roomInstanceId, out string templateId)
    {
        templateId = null;
        if (roomInstanceId == 0)
            return false;

        foreach (var room in SystemAPI.Query<RefRO<BuildingRoomInstance>>())
        {
            if (room.ValueRO.RoomInstanceId != roomInstanceId)
                continue;

            templateId = room.ValueRO.TemplateId.ToString();
            return true;
        }

        return false;
    }

    void CheckEnemies(VisualNovelDirector director)
    {
        // Collect the types first: normally all are known, and nothing below runs.
        var newKinds = new NativeHashSet<FixedString64Bytes>(4, Allocator.Temp);
        var checkedKinds = new NativeHashSet<FixedString64Bytes>(8, Allocator.Temp);
        foreach (var kind in SystemAPI.Query<RefRO<EnemyKind>>())
        {
            if (checkedKinds.Add(kind.ValueRO.Id) && director.IsNewEnemyThisRun(kind.ValueRO.Id.ToString()))
                newKinds.Add(kind.ValueRO.Id);
        }

        Camera camera = newKinds.IsEmpty ? null : MainGameObjectCamera.Resolve();
        if (camera != null)
        {
            Rect area = director.GameAreaViewport();
            foreach (var (kind, transform) in SystemAPI.Query<RefRO<EnemyKind>, RefRO<LocalToWorld>>())
            {
                if (!newKinds.Contains(kind.ValueRO.Id))
                    continue;

                Vector3 point = camera.WorldToViewportPoint(transform.ValueRO.Position);
                if (point.z <= 0f || !area.Contains(new Vector2(point.x, point.y)))
                    continue;

                newKinds.Remove(kind.ValueRO.Id);
                director.NotifyEnemySeen(kind.ValueRO.Id.ToString());
            }
        }

        newKinds.Dispose();
        checkedKinds.Dispose();
    }
}
