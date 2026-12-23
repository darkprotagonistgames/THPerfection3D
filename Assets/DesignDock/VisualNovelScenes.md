# Visual novel scenes

A scene pauses the game and covers the space between the side panels: image on top, text below. The panels stay visible.

## Add a scene

1. Import the art as **Sprite (2D and UI)**. Draw at 1200 x 540, in palette colors. Images are shown whole, never cropped.
2. Create the scene: **Create > THPerfection > Visual Novel > Scene**. Add pages, each with text, an optional speaker and any number of images. Several images on a page play in order. A page with no image keeps the last one. About ten lines of text fit on a page.
3. Add a row to `Assets/VisualNovel/Resources/VisualNovelCatalog.asset`: trigger, name, scene, and how often it plays.
4. To test, enter Play mode, select the scene asset and use **THPerfection > Visual Novel > Play Selected Scene**. **Reset Player Progress** in the same menu makes "once ever" scenes play again.

## Triggers

| Trigger | Name to use | Fires when |
|---------|-------------|------------|
| `PlayerDeath` | not used | The player dies. |
| `RoomEntered` | Room template id, e.g. `bigX` | The player enters a room made from that template. |
| `EnemySeen` | `EnemyKindAuthoring` id on the enemy prefab, e.g. `zombi` | That enemy type is on screen, at most once per run. |
| `Victory` | Name chosen by the win condition | Code calls it. Nothing does yet. |
| `Custom` | Any name | Code calls it. |

From code: `VisualNovelDirector.Trigger(VisualNovelTrigger.Victory, "name");`

A blank name matches any. The first matching row, from the top, that is still allowed to play is used. New enemy prefabs need an `EnemyKindAuthoring` on the root to be noticed.

## Rules

- Death plays before victory, then everything else in the order it triggered. Death and victory drop ordinary scenes that are still waiting.
- A scene plays before an open omen pick. The Esc menu opens on top of a scene.
- `VisualNovelDirector.SceneFinished` is raised when a scene closes, for example to start a game over screen.

## Player progress file

`PlayerProgress` (`Assets/scripts/Progress/`) records finished scenes and seen enemies as separate lists of fixed ids. A scene counts when the player reaches the end.

- New kinds of progress, such as unlocked cards, are new list names. Use fixed ids, such as `WeaponCardDefinition.Id`.
- It is saved as readable JSON in `progress.json`, in Unity's save folder for the game: `%USERPROFILE%\AppData\LocalLow\<company>\<product>` on Windows. **THPerfection > Visual Novel > Show Progress File** opens the folder.
- The folder uses the company and product names from Project Settings. Changing either one starts a new, empty file.
- Edit the file by hand only while the game is not in Play mode. A damaged file is copied to `progress.json.damaged` and progress starts fresh.
- Do not change a scene id or enemy id after release; the player's progress refers to it.
