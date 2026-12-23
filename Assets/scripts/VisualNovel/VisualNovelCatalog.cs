using System;
using System.Collections.Generic;
using UnityEngine;

namespace THPerfection.VisualNovel
{
    public enum VisualNovelTrigger : byte
    {
        [Tooltip("The player died. Name is not used.")]
        PlayerDeath = 0,
        [Tooltip("A win condition was met. Name = the victory name passed by code.")]
        Victory = 1,
        [Tooltip("The player entered a room. Name = the room's template id, e.g. bigX.")]
        RoomEntered = 2,
        [Tooltip("An enemy type is on screen for the first time this run. Name = its EnemyKindAuthoring id.")]
        EnemySeen = 3,
        [Tooltip("Anything else. Name = the name passed by code.")]
        Custom = 4,
    }

    public enum VisualNovelRepeat : byte
    {
        EveryTime = 0,
        OncePerRun = 1,
        [Tooltip("Never again once the player has finished it, even after restarting the game.")]
        OnceEver = 2,
    }

    /// <summary>
    /// Connects triggers to scenes. Loaded from a Resources folder by <see cref="VisualNovelDirector"/>,
    /// so it must keep the name <see cref="ResourceName"/>.
    /// </summary>
    [CreateAssetMenu(menuName = "THPerfection/Visual Novel/Catalog", fileName = ResourceName)]
    public sealed class VisualNovelCatalog : ScriptableObject
    {
        public const string ResourceName = "VisualNovelCatalog";

        [Serializable]
        public struct Entry
        {
            public VisualNovelTrigger Trigger;

            [Tooltip("Room template id, enemy id, or the name passed by code. Blank matches any.")]
            public string Name;

            public VisualNovelScene Scene;
            public VisualNovelRepeat Repeat;

            public bool Matches(VisualNovelTrigger trigger, string triggerName) =>
                Trigger == trigger
                && (trigger == VisualNovelTrigger.PlayerDeath
                    || string.IsNullOrWhiteSpace(Name)
                    || string.Equals(Name.Trim(), triggerName, StringComparison.Ordinal));
        }

        [Tooltip("The first matching row, from the top, that is still allowed to play is used.")]
        public List<Entry> Entries = new();

        void OnValidate()
        {
            var byId = new Dictionary<string, VisualNovelScene>();
            foreach (Entry entry in Entries)
            {
                if (entry.Scene == null)
                    continue;

                if (byId.TryGetValue(entry.Scene.Id, out VisualNovelScene other) && other != entry.Scene)
                    Debug.LogWarning($"[VisualNovel] '{entry.Scene.name}' and '{other.name}' share the scene id '{entry.Scene.Id}'. Give each scene its own id.", this);
                byId[entry.Scene.Id] = entry.Scene;
            }
        }
    }
}
