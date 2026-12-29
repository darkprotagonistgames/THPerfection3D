# Custom ECS catalog

Inventory of **project-owned** Unity Entities types under `Assets/` (not Rukhanka, Unity Physics, or other packages). Generated frame events live in `Assets/EcsEventSystem/Generated/EcsEvents.generated.cs`.

`Assets/LevelGen/` is the GameObject director + pure grid library (not ECS). The committed layout snapshot and room entities live in `Assets/scripts/BuildingLayout/`.

When you add, rename, or remove a custom `IComponentData`, buffer, or system, update this file in the same change.

---

## Components

### Characters and player

| Type | Kind | What it does |
|------|------|----------------|
| `CharacterTag` | tag | Marks a character entity (player, enemy, NPC). |
| `FloorLockedMotion` | tag | Character Y comes from the occupied floor; physics cannot raise or drop them. |
| `FaceVelocityRotation` | data | Min XZ speed squared; when present, rotation follows velocity. |
| `Health` | data | Current and max hit points (`Max` = baked starting health; HUD health bar). |
| `PlayerMovementData` | data | Player acceleration and max speed. |
| `PlayerInputData` | data | Normalized XZ move and jump this frame. |
| `SnapToPlayerTag` | tag | Copy the player `LocalTransform` onto this entity each frame. |
| `FollowPlayerTag` | tag | Keep `MoveToTarget` pointed at the player. |
| `MoveToStatsReference` | data | Blob ref to shared accel / max speed for seek movement. |
| `MoveToTarget` | data | XZ seek target and whether seeking is active. |
| `NavAgent` | data | Routes to a target entity around walls: turn rate, spacing, current heading and speed fraction. |
| `NavMap` | singleton | Building tile grid (`NavGrid`) plus one shared distance map (`NavField`) per target, up to 16; owned by `NavSteeringSystem`. |
| `ActivePlayerWeaponTag` | tag | Currently equipped runtime weapon-system entity (one at a time). |
| `PlayerWeaponCatalogTag` | tag | Baked singleton that owns the weapon prefab catalog. |
| `PlayerWeaponPrefabEntry` | buffer | Weapon card id (`WeaponCardDefinition.Id`) → weapon-system prefab entity. |

### Combat

| Type | Kind | What it does |
|------|------|----------------|
| `HitboxData` | data | Attack volume damage and weapon type. |
| `HitboxOwner` | data | Character root that owns the hitbox (self-hit checks). |
| `DieOnHit` | data | On a hitbox: its owner dies on the first landed hit (rat bite); `Spent` stops a second hit. |
| `HurtboxData` | data | Receiver category and per-attacker invuln duration. |
| `HurtboxOwner` | data | Character root that owns the hurtbox (damage sender). |
| `HurtboxInvulnerabilityLink` | buffer | Points at TTL invuln record entities for this hurtbox. |
| `HurtboxInvulnerabilityRecord` | data | TTL entity storing the attacker root this window applies to. |
| `SpawnInvulnerabilityTag` | data | Blocks all hits while present. Seconds of game time left; 0 (spawned entities) lasts the first physics frame, the player gets 3 after a map exit. |
| `CombatColliderLocalOffset` | data | Baked local pose so kinematic hit/hurt colliders follow the root. Non-uniform scale is already in the collider geometry, so it bakes as 1. |
| `ConeAttackData` | data | Prefab, range, cone half-angle, cooldown, target layer mask. |
| `TargetedAttackData` | data | Prefab, range, cooldown, target layer mask (closest hurtbox). |
| `AttackSpawnContext` | data | Origin and target entities on a spawned attack instance. |
| `DirectDamageData` | data | One-shot damage + weapon type applied via `AttackSpawnContext`. |
| `KeepAfterDeathTag` | tag | Child to detach in world space instead of destroying with the dead root. |
| `SpawnGroupAnchorTag` | tag | Runtime child that parents spawned attacks and owns their `LinkedEntityGroup`. |
| `BulletData` | data | Projectile XZ direction, speed, acceleration, speed cap, turn rate, destroy-on-hit. |
| `BulletPatternData` | data | Enemy volley config (count, spread, speed, spin, burst timing, range, target mask) plus burst/spin runtime state. |

### Camera, world, radar

| Type | Kind | What it does |
|------|------|----------------|
| `CameraAnchor` | enableable tag | Fixed camera pose; room anchors enabled only while the player is in that room. |
| `RoomCameraAnchor` | data | Per-instance room id stamped at spawn (`0` at bake). |
| `MainEntityCamera` | tag | Baked on the camera-rig/config entity; follow system mirrors the smoothed pose onto it when present. |
| `WorldSurfaceBounds` | singleton | Playable XZ plane width/depth from origin. |
| `HeatSignatureData` | data | Radar heat type, amount, and scatter size. |
| `RadarRendererConfig` | singleton | Radar texture size, filter, palette colors (background, grid, player, blip rim / mid / core), grid spacing, blip radius / minimum brightness, follow-player flag, world mapping. |

### Building layout

| Type | Kind | What it does |
|------|------|----------------|
| `BuildingSpatialConfig` | data | Cell size and main-floor Y for world mapping. |
| `BuildingLayoutBlobRef` | data | Blob snapshot of cells/rooms plus layout version. |
| `BuildingLayoutChanged` | enableable | Enabled one frame after a layout commit; then disabled. |
| `BuildingLayoutSingletonTag` | tag | Marks the layout singleton entity. |
| `BuildingRoomTag` | tag | Marks a spawned room instance entity. |
| `BuildingRoomInstance` | data | Room id, floor, origin, rotation, template id. |
| `BuildingRoomDoorState` | buffer | Per-edge door state on a room (cell, side, `CellDoorState`). |
| `BuildingRoomVisualPhaseState` | data | Current door visual phase for the room. |
| `BuildingRoomEntityEntry` | buffer | Room instance id → room entity (on the singleton). |
| `RoomVisualPrefabRegistryTag` | tag | Baked catalog of room visual prefabs. |
| `RoomVisualPrefabEntry` | buffer | Template id → room prefab entity. |
| `RoomDoorSocketBaked` | data | Baked door socket: local cell, side, open/closed visual entities. |
| `RoomDoorOpenVisualEntity` | buffer | Extra open-door visual entities on a socket. |
| `RoomDoorClosedVisualEntity` | buffer | Extra closed-door visual entities on a socket. |

### Spatial occupancy

| Type | Kind | What it does |
|------|------|----------------|
| `TracksSpatialOccupancy` | tag | Opt-in: entity participates in cell/room tracking. |
| `GridCellLocation` | data | Cached `FloorId` + grid `int2` from transform. |
| `RoomLocation` | data | Cached `RoomInstanceId` (`0` = outside stamped cells). |
| `GridCellChanged` | enableable | Enabled one frame when cell changes (previous/current). |
| `RoomChanged` | enableable | Enabled one frame when room changes (previous/current). |

### Spawning and lifetime

| Type | Kind | What it does |
|------|------|----------------|
| `PrefabSpawnerData` | data | Prefab + world position; consumed once at init. |
| `SafeRandomSpawnerData` | data | Prefab + blob config for protected random XZ spawns. |
| `SpawnRequest` | buffer | Request `EcsSpawnBridge` to place a registered prefab near a point. |
| `TtlData` | data | Seconds remaining; host entity is destroyed at zero. |

### Coins

| Type | Kind | What it does |
|------|------|----------------|
| `Coin` | data | Coin on the map: value and XZ pickup radius. Stays until collected. |
| `CoinDrop` | data | Coin prefab and drop chance, baked on the enemy prefab by `CoinDropAuthoring`. |

### Rounds (`THPerfection.Rounds`)

| Type | Kind | What it does |
|------|------|----------------|
| `RoundStateSingleton` | singleton | Current round index, phase, and the two kept `OmenType` values; written by `RoundDirector`. |
| `SpawnedByRound` | data | Round index stamped on enemies spawned by a round event. |
| `RoundEnemyPrefabRegistryTag` | tag | Baked singleton that owns the round enemy prefab list. |
| `RoundEnemyPrefabEntry` | buffer | Enemy id → entity prefab that round events can spawn. |

### Pause

| Type | Kind | What it does |
|------|------|----------------|
| `GamePausedTag` | singleton tag | Exists while `GamePause` is paused (pause menu, omen pick, visual novel scene or map exit); attack and bullet-pattern systems early-out on it. |

### Visual novel

| Type | Kind | What it does |
|------|------|----------------|
| `EnemyKind` | data | Fixed enemy type id, baked by `EnemyKindAuthoring`; used to notice the first time a type is on screen. |

### Generated frame events (`THPerfection.GeneratedEvents`)

Do not edit the generated file by hand; change the ECS Event System config and regenerate.

| Type | Kind | What it does |
|------|------|----------------|
| `jumpEvent` | frame event | Jump from a sender (`high`). |
| `damageEvent` | frame event | Damage to a victim (amount, weapon, targetable type). |
| `deathEvent` | frame event | Death of `Sender`. |
| `roomChangedEvent` | frame event | Any tracked entity changed rooms (`previousRoomId`, `currentRoomId`). |
| `playerRoomChangedEvent` | frame event | Player (`PlayerMovementData`) changed rooms. |
| `weponbatTag` | tag | Added on damage events with `wepon.bat`. |
| `targetablewallTag` / `targetablezombiTag` / `targetableplayerTag` | tags | Added on damage events from `targetable`. |

`IEcsFrameEvent` is the marker interface for those event structs. Events start disabled; `EnableAllEcsEventsSystem` enables them the same frame, then `CleanupAllEcsEventsSystem` destroys enabled event entities.

---

## Systems

### Input, movement, facing

| System | Group / notes | What it does |
|--------|---------------|----------------|
| `PlayerInputSystem` | `SystemBase` (managed Input Actions) | Writes move/jump into `PlayerInputData`; writes no input while `GamePause` blocks gameplay input. |
| `GamePauseSyncSystem` | initialization, `SystemBase` | Creates / destroys the `GamePausedTag` singleton to match `GamePause.IsPaused`. |
| `PlayerMovementSystem` | simulation | Accelerates the player from input; emits `jumpEvent`. |
| `MoveToSystem` | simulation | Accelerates seekers toward `MoveToTarget` on XZ. |
| `FollowPlayerSystem` | before `MoveToSystem` | Sets follower targets to the player XZ, and the player as the `NavAgent` target. |
| `NavSteeringSystem` | between `FollowPlayerSystem` and `MoveToSystem` | Rebuilds the nav grid on layout changes and distance maps when targets change tile; steers `NavAgent`s along smoothed routes and spaces out crowds. |
| `NavVelocitySystem` | after `MoveToSystem`, before facing | Applies the `NavAgent` speed fraction and strips velocity that would cross a wall. |
| `FaceVelocityRotationSystem` | after player + move-to | Faces model forward along XZ velocity (`-Z` convention) and clears angular velocity. |
| `FloorPlaneBeforePhysicsSystem` | before physics | Pins floor-locked characters to floor Y, clears vertical and angular velocity, uprights yaw. |
| `FloorPlaneContactSystem` | after contacts, before jacobians | Flattens or disables vertical contacts on floor-locked bodies. |
| `FloorPlaneAfterPhysicsSystem` | after physics export | Writes the floor Y back over any solver offset. |
| `SnapToPlayerSystem` | before transforms | Copies player transform onto tagged entities. |

### Combat

| System | Group / notes | What it does |
|--------|---------------|----------------|
| `ConeAttackSystem` | after transforms | Spawns cone-attack prefab when a matching hurtbox is in arc. Skips while `GamePausedTag` exists. |
| `TargetedAttackSystem` | after transforms | Spawns attack prefab at closest matching hurtbox in range. Skips while `GamePausedTag` exists. |
| `DirectDamageSystem` | after targeted attack, before event enable | Emits `damageEvent` from `AttackSpawnContext`, then destroys self. |
| `CombatColliderFollowOwnerSystem` | fixed-step, first | Re-applies baked local offset on kinematic hit/hurt bodies. |
| `HitboxTriggerSystem` | physics simulation | Overlap hitbox→hurtbox → `damageEvent` + invuln TTL records. A `DieOnHit` hitbox also emits `deathEvent` for its owner. |
| `BulletPatternSystem` | after transforms | Fires fan / ring / spiral volleys of bullet prefabs at the closest matching hurtbox in range; sets `HitboxOwner` to the shooter. Skips while `GamePausedTag` exists. |
| `BulletMoveSystem` | fixed-step, before physics | Integrates `BulletData` (accel, cap, turn) into `PhysicsVelocity` or `LocalTransform`. |
| `BulletHitSystem` | physics simulation, after `HitboxTriggerSystem` | Zeroes TTL and strips `HitboxData` on destroy-on-hit bullets that overlap a hurtbox. |
| `DamageEventLoggerSystem` | after event enable | Debug-logs enabled damage events (the only damage log). |
| `DamageHealthSystem` | after event enable | Subtracts damage from victim `Health` (no logging). |
| `DeathFromHealthSystem` | after health | Emits one `deathEvent` per victim per frame when health ≤ 0. |
| `CoinDropSystem` | after event enable, before `DeathSystem`, `SystemBase` | Rolls `CoinDrop` once per dead entity and leaves a coin where it died. |
| `CoinPickupSystem` | after transforms, `SystemBase` | Collects coins in reach of the player into `RunWallet`. |
| `DeathSystem` | after event enable | Detaches `KeepAfterDeathTag` children, destroys dead hierarchy (once per entity per frame). |
| `HurtboxInvulnerabilityCleanupSystem` | after TTL | Drops stale invuln buffer links. |
| `SpawnInvulnerabilityCleanupSystem` | simulation, last | Counts down `SpawnInvulnerabilityTag` and removes it when no time is left. |

### Building layout

| System | Group / notes | What it does |
|--------|---------------|----------------|
| `RoomDoorVisualBakingSystem` | baking (`PostBakingSystemGroup`) | Strips `Disabled` from baked door visuals so runtime can show them. |
| `BuildingLayoutChangedCleanupSystem` | simulation, last | Disables `BuildingLayoutChanged` after consumers have seen it. |

### Spatial occupancy

| System | Group / notes | What it does |
|--------|---------------|----------------|
| `SpatialOccupancyUpdateSystem` | after transforms, before event enable | Resolves cell/room from layout blob; enables change tags; emits room events. |
| `OutsideExitSystem` | after `SpatialOccupancyUpdateSystem`, `SystemBase` | Tells `MapExitDirector` when the player steps from a room to outside the building. |
| `SpatialOccupancyCleanupSystem` | simulation, last | Disables `GridCellChanged` / `RoomChanged` after consumers. |

### Camera, spawn, radar, TTL, events

| System | Group / notes | What it does |
|--------|---------------|----------------|
| `PrefabSpawnerSystem` | initialization | Instantiates authored prefabs at positions, then disables itself. |
| `SafeRandomSpawnerSystem` | simulation, first | Random XZ spawns avoiding spawn-protection spheres. |
| `PlayerRoomCameraAnchorSystem` | after event enable, before cleanup | Enables room `CameraAnchor`s matching `playerRoomChangedEvent` room id. |
| `CameraAnchorFollowSystem` | after Rukhanka, before transforms | Moves the GameObject camera toward the nearest enabled room anchor. |
| `RadarRendererSystem` | `SystemBase` | Paints the radar texture: grid, a blip in three flat palette steps per in-range `HeatSignatureData` (out of range is skipped), and the player dot; centered on the player when `FollowPlayer` is set. |
| `TtlSystem` | simulation | Counts down `TtlData` and destroys expired entities. |
| `EnableAllEcsEventsSystem` | generated | Sets `Enabled` on new frame-event entities. |
| `CleanupAllEcsEventsSystem` | generated, after enable | Destroys enabled frame-event entities. |
| `VisualNovelTriggerSystem` | after event enable, before `DeathSystem`, `SystemBase` | Reports player death, room entry and newly visible `EnemyKind`s to `VisualNovelDirector`. |
| `JumpEventLoggerSystem` | between enable and cleanup | Debug-logs enabled jump events. |

---

## Related (not components / systems)

- **Bakers / authoring** live next to many of the types above; they only exist at bake time.
- **`EcsSpawnBridge`** (MonoBehaviour) consumes `SpawnRequest` and instantiates registered prefabs.
- **`PlayerInventoryManager`** (MonoBehaviour) reads the weapon catalog and spawns the active weapon entity.
- **`RoundDirector`** (MonoBehaviour on `BuildingRunDirector`) runs the omen round cycle: offers three omens, applies the discard, rolls events from the kept pair, expands rooms and bulk-spawns enemy entities. No ECS system owns rounds.
- **`MapExitDirector`** (MonoBehaviour, spawns itself) runs the map exit: back to spawn, omen draw, card store, deck shuffle, map expansion, invincibility.
- **`RunWallet`** (static) holds the coins of the current run.
- **Door collision** follows the door visuals: `BuildingRoomVisualUtility` adds or removes `PhysicsWorldIndex` on the open and closed door parts.
- **`VisualNovelDirector`** (MonoBehaviour, spawns itself) queues and plays visual novel scenes while the game is paused. See [VisualNovelScenes.md](VisualNovelScenes.md).
- **`BuildingLayoutEcsBridge`** (MonoBehaviour on `BuildingRunDirector`) commits `BuildingRunState` into the layout singleton and room entities.
- **`CameraAnchorAuthoring`** (on room prefab children) bakes disabled room camera anchors; instance id stamped at spawn.
- **`RoomIdDebugOverlay`** (MonoBehaviour) optionally draws room instance ids at each layout cell center in the Game view (`drawRoomIds`).
- **`NavDebugOverlay`** (editor only, menu `THPerfection/Navigation/Show Nav Overlay`) draws walkable tiles and routes in the Scene view during Play mode.
- **`MoveToStats` / `SpawnConfigBlob` / `BuildingLayoutBlob`** are blob payloads referenced by components, not `IComponentData`.
