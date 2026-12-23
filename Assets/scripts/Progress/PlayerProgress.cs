using System;
using System.Collections.Generic;
using UnityEngine;

namespace THPerfection.Progress
{
    /// <summary>
    /// Everything the player has done for good, across runs and sessions: named lists of string ids.
    /// Game code asks this record and never touches storage, which is a JSON file (<see cref="FileProgressStorage"/>).
    /// New kinds of progress (e.g. unlocked cards) are new list names; no other change is needed.
    /// Ids must be fixed text (scene id, enemy type, weapon card id), never asset names or paths.
    /// </summary>
    public sealed class PlayerProgress
    {
        /// <summary>Visual novel scenes the player read to the end.</summary>
        public const string ScenesFinished = "scenes_finished";

        /// <summary>Enemy types that have been on screen, whether or not they have a scene.</summary>
        public const string EnemiesSeen = "enemies_seen";

        /// <summary>Raise when the text format changes, and convert older data in <see cref="Load"/>.</summary>
        public const int CurrentVersion = 1;

        [Serializable]
        sealed class SaveData
        {
            public int Version = CurrentVersion;
            public List<IdList> Lists = new();
        }

        [Serializable]
        sealed class IdList
        {
            public string Name;
            public List<string> Ids = new();
        }

        static PlayerProgress _current;

        readonly IProgressStorage _storage;
        SaveData _data;

        public PlayerProgress(IProgressStorage storage)
        {
            _storage = storage ?? throw new ArgumentNullException(nameof(storage));
            _data = Load(storage);
        }

        /// <summary>The player's progress, loaded on first use.</summary>
        public static PlayerProgress Current
        {
            get => _current ??= new PlayerProgress(new FileProgressStorage(FileProgressStorage.DefaultPath));
            set => _current = value;
        }

        public bool Has(string list, string id)
        {
            IdList found = Find(list);
            return found != null && found.Ids.Contains(id);
        }

        /// <summary>Records an id and saves. False if it was already recorded or is blank.</summary>
        public bool Add(string list, string id)
        {
            if (string.IsNullOrWhiteSpace(list) || string.IsNullOrWhiteSpace(id) || Has(list, id))
                return false;

            IdList target = Find(list);
            if (target == null)
            {
                target = new IdList { Name = list };
                _data.Lists.Add(target);
            }

            target.Ids.Add(id);
            _storage.Write(JsonUtility.ToJson(_data, true));
            return true;
        }

        /// <summary>Forgets everything, including the stored copy.</summary>
        public void Reset()
        {
            _data = new SaveData();
            _storage.Clear();
        }

        IdList Find(string list)
        {
            foreach (IdList candidate in _data.Lists)
            {
                if (candidate.Name == list)
                    return candidate;
            }

            return null;
        }

        static SaveData Load(IProgressStorage storage)
        {
            string text = storage.Read();
            if (string.IsNullOrWhiteSpace(text))
                return new SaveData();

            try
            {
                SaveData data = JsonUtility.FromJson<SaveData>(text);
                if (data?.Lists != null)
                    return data;
            }
            catch (ArgumentException e)
            {
                Debug.LogWarning($"[PlayerProgress] Stored progress could not be read, starting fresh. {e.Message}");
            }

            storage.SetAsideDamaged();

            return new SaveData();
        }

        // Statics survive Play mode when domain reload is disabled.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => _current = null;
    }
}
