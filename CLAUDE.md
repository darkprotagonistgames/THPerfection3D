# THPerfection3D

Unity 6 (URP) top-down bullet hell roguelike set in a procedurally generated office building. Gameplay simulation runs in Entities/ECS with Unity Physics and Burst; animation uses Rukhanka (embedded package).

The ECS catalog rule lives in nested `CLAUDE.md` files under `Assets/scripts/` and `Assets/EcsEventSystem/`, so it loads when working there.

## No auto-commit

Do not commit or push unless the user explicitly asks.

Do not:
- Commit after finishing a task, fix, or feature
- Push to the remote "to save work" or to update a PR branch
- Offer to commit proactively at the end of a response
- Amend, rebase, or create branches for git housekeeping unless asked

Do:
- Make file edits and leave them unstaged and uncommitted
- Tell the user what changed and that they can commit when ready
- Use read-only git (`git status`, `git diff`, `git log`) freely for debugging or summaries
- Commit only when clearly asked (e.g. "commit this", "check in the plan", "push to level_gen")

If unclear, ask once: "Want me to commit these changes?" The default is no commit.

## Design Dock

Before designing or implementing gameplay loops, rounds, omens, events, world generation, spawning, UI colors, or faction art, read the relevant docs in `Assets/DesignDock/`:

| Doc | Use |
|-----|-----|
| `Assets/DesignDock/GameDesign.md` | Round-based top-down bullet hell, roguelike rounds, omens, events, persistent active map, ECS rationale |
| `Assets/DesignDock/EcsCatalog.md` | Custom ECS components and systems currently in `Assets/` |
| `Assets/DesignDock/LevelGenPlan.md` | Procedural building, `BuildingRunDirector`, per-room evaluator SOs, ECS after spawn |
| `Assets/DesignDock/FactionPaletteRules.md` | Faction and blood color rules |
| `Assets/DesignDock/README.md` | Palette files, hex table, MagicaVoxel paths |
| `Assets/DesignDock/palette-reference.json` | Machine-readable colors |

### Non-negotiables (from GameDesign)

- Gameplay sections are **top-down bullet hell**, and **everything on the map stays active** (ECS-friendly simulation).
- **Rounds** structure both story and roguelike run pacing.
- Each round: **3 omens, discard 1, the kept pair biases events**, then roll and apply events (spawns, new locations, etc.).
- **Do not remove the world between rounds.** Existing entities keep affecting the run.
- The run world is **several interacting generators/layers** (baseline + omens + events + leftover state), not a one-shot reset.

Do not introduce off-palette colors or round-end map wipes unless the user explicitly requests an exception that is documented in the Design Dock.

## Spawn orchestration vs ECS simulation

### Split of responsibilities

| Layer | Use for | Avoid for |
|-------|---------|-----------|
| **GameObject orchestrators** | Bulk spawn, procedural layout, when to generate/expand | Per-frame combat, collision, movement |
| **ScriptableObject evaluators** | Per-room placement scoring and weights (`RoomTemplateBase` subclasses) | Hot-path simulation |
| **Pure C# libraries** | Grid/placement algorithms testable without a Unity scene | Unity lifecycle, spawning |
| **ECS + Burst systems** | Attacks, hurtboxes, enemies, walls, pause, spatial queries on many entities | Picking rooms, spawning dozens of layout pieces |

### Rules

- Anything that **spawns many elements at once** (rooms, props, enemy waves) is controlled from a **MonoBehaviour director**, not an ECS system.
- **Room weights:** subclass `DefaultRoomEvaluator` and assign it on the prefab or the catalog's **Evaluator Override**. No separate run-level weight-multiplier policy layer.
- **Room generation:** `BuildingRunDirector` + `RoomCatalogAsset` + per-room evaluators. See `Assets/DesignDock/LevelGenPlan.md`.
- **After spawn / layout commit**, ECS simulates the live map. Systems may **read** layout snapshots; they do **not** own generation or bulk instantiation.
- Prefer **Burst-compatible** `ISystem` / `IJobEntity` for gameplay that scales with entity count.

### Examples

```csharp
// Good: director commits layout and spawns rooms (GameObject)
director.StartRun(seed);
director.ExpandRun(additionalRooms);

// Good: custom weight via evaluator subclass
public sealed class VaultRoomEvaluator : DefaultRoomEvaluator { ... }

// Good: ECS simulates after entities exist
[BurstCompile]
public partial struct ConeAttackSystem : ISystem { ... }

// Bad: ECS system that picks room templates and Instantiate()s floor prefabs
// Bad: separate SO that multiplies all room weights without placement logic
```

## Model forward is -Z

Voxel/character models in this project are authored **facing the camera**, not Unity's default +Z forward.

- **Gameplay forward** = world **-Z** (toward the camera in the default top-down rig).
- **Do not** use `new float3(0, 0, 1)` or "+Z forward" for aim cones, targeting arcs, or "in front of the character", unless deliberately reversing it for a one-off debug tool.
- Prefer `TopDownPlane.ModelForward` and `TopDownPlane.ForwardFromRotation(quaternion)` for XZ-plane direction from `LocalTransform.Rotation`.
- Cone attacks / targeting cones: center the arc on **-Z** in local space.
- New movement-facing or spawn-offset logic: match existing systems (`FaceVelocityRotationSystem`, `ConeAttackSystem`) before introducing any +Z assumption.

## Unity compile verification

After changing C# under `Assets/` (especially `Assets/LevelGen/` and `Assets/scripts/`), or asmdefs and editor tools, **verify the project compiles** before saying the work is done. Also do this when the user reports compile errors.

### How to check (Windows, PowerShell)

1. With Unity open and reimported, read the latest compiler errors from the Editor log:

```powershell
Select-String -Path "$env:LOCALAPPDATA\Unity\Editor\Editor.log" -Pattern "error CS" | Select-Object -Last 20
```

2. If no `error CS` lines appear among the recent matches, treat the script compile as clean.
3. If errors remain, fix them and re-check until clean, or report the blocker.

### Optional: force a recompile

If Unity is running with this project open, touching a script you changed triggers a recompile:

```powershell
(Get-Item "Assets/LevelGen/Scripts/Authoring/RoomTemplateDesign.cs").LastWriteTime = Get-Date
Start-Sleep -Seconds 8
Select-String -Path "$env:LOCALAPPDATA\Unity\Editor\Editor.log" -Pattern "error CS" | Select-Object -Last 20
```

Touch a file you actually changed. Do not batch-touch unrelated files.

### Do not

- Mark C# work complete without checking for `error CS` when the Unity log is available
- Ignore errors in `Assets/LevelGen/` or `Assets/scripts/` after your own edits

If a Unity MCP server is available, a refresh through it is optional and not a substitute for the Editor.log check.

