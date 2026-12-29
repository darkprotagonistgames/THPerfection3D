using System.Collections.Generic;
using THPerfection.LevelGen;
using THPerfection.Rounds;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Creates first-pass sample omens and events and wires a RoundDirector onto the scene's
/// BuildingRunDirector. All sample content is a GUESS meant to be retuned.
/// </summary>
public static class RoundSampleContentMenu
{
    const string Root = "Assets/Rounds";
    const string OmenFolder = Root + "/Omens";
    const string EventFolder = Root + "/Events";

    [MenuItem("THPerfection/Rounds/Create Sample Omens And Events")]
    public static void CreateSamples()
    {
        EnsureFolder("Assets", "Rounds");
        EnsureFolder(Root, "Omens");
        EnsureFolder(Root, "Events");

        OmenDefinition lights = Omen(OmenType.FlickeringLights, "flickering_lights", "Flickering Lights",
            "Something moves between the cubicles.");
        OmenDefinition overtime = Omen(OmenType.Overtime, "overtime", "Overtime",
            "The building keeps growing after hours.");
        OmenDefinition memo = Omen(OmenType.MemoFromAbove, "memo_from_above", "Memo From Above",
            "Management is paying attention.");
        OmenDefinition quiet = Omen(OmenType.QuietFloor, "quiet_floor", "Quiet Floor",
            "An unsettling calm.");
        OmenDefinition restructuring = Omen(OmenType.Restructuring, "restructuring", "Restructuring",
            "Walls move. New wings open.");
        OmenDefinition coffee = Omen(OmenType.ColdCoffee, "cold_coffee", "Cold Coffee",
            "The break room is no longer safe.");

        RoundEventDefinition shamble = Event("zombie_shamble", "Shamble", 3f,
            "A pack of zombies wanders into a room away from you.",
            (OmenType.FlickeringLights, 2f), (OmenType.Overtime, 1.2f), (OmenType.QuietFloor, 0.5f));
        shamble.EnemyPrefabId = "zombi";
        shamble.EnemyCountMin = 6;
        shamble.EnemyCountMax = 10;
        shamble.SpawnTarget = RoundSpawnTarget.RandomRoomAwayFromPlayer;

        RoundEventDefinition horde = Event("zombie_horde", "Horde", 1.5f,
            "Zombies spread across the floor. Only with Flickering Lights or Overtime.",
            (OmenType.FlickeringLights, 2f), (OmenType.QuietFloor, 0f));
        horde.EnemyPrefabId = "zombi";
        horde.EnemyCountMin = 15;
        horde.EnemyCountMax = 22;
        horde.SpawnTarget = RoundSpawnTarget.SpreadAwayFromPlayer;
        horde.RequiresAnyOmen.Clear();
        horde.RequiresAnyOmen.Add(OmenType.FlickeringLights);
        horde.RequiresAnyOmen.Add(OmenType.Overtime);

        RoundEventDefinition wing = Event("new_wing", "New Wing", 2f,
            "Two new rooms attach to open doorways.",
            (OmenType.Overtime, 2f), (OmenType.Restructuring, 2.5f));
        wing.AddRooms = 2;

        RoundEventDefinition infested = Event("infested_wing", "Infested Wing", 1f,
            "New rooms open, already occupied.",
            (OmenType.Restructuring, 2.5f), (OmenType.MemoFromAbove, 1.3f), (OmenType.QuietFloor, 0.5f));
        infested.AddRooms = 2;
        infested.EnemyPrefabId = "zombi";
        infested.EnemyCountMin = 8;
        infested.EnemyCountMax = 12;
        infested.SpawnTarget = RoundSpawnTarget.RoomsAddedByThisEvent;

        RoundEventDefinition rats = Event("rat_swarm", "Rat Swarm", 2f,
            "Twenty rats pour out of one room. One bite each, so sweep them up together.",
            (OmenType.ColdCoffee, 2.5f), (OmenType.QuietFloor, 0.5f));
        rats.EnemyPrefabId = "rat";
        rats.EnemyCountMin = 20;
        rats.EnemyCountMax = 20;
        rats.SpawnTarget = RoundSpawnTarget.RandomRoomAwayFromPlayer;
        rats.SpawnTogether = true;

        Event("quiet_shift", "Quiet Shift", 1f,
            "Nothing happens. Placeholder until pickups exist.",
            (OmenType.QuietFloor, 2f), (OmenType.MemoFromAbove, 0.5f));

        foreach (Object o in new Object[] { lights, overtime, memo, quiet, restructuring, coffee, shamble, horde, wing, infested, rats })
            EditorUtility.SetDirty(o);

        AssetDatabase.SaveAssets();
        Debug.Log($"[Rounds] Sample omens and events written under {Root}.");
    }

    [MenuItem("THPerfection/Rounds/Add Round Director To Building Run")]
    public static void AddRoundDirector()
    {
        var building = Object.FindFirstObjectByType<BuildingRunDirector>(FindObjectsInactive.Include);
        if (building == null)
        {
            Debug.LogWarning("[Rounds] No BuildingRunDirector in the open scene.");
            return;
        }

        RoundDirector rounds = building.GetComponent<RoundDirector>();
        if (rounds == null)
            rounds = Undo.AddComponent<RoundDirector>(building.gameObject);
        if (building.GetComponent<RoundOmenDebugUI>() == null)
            Undo.AddComponent<RoundOmenDebugUI>(building.gameObject);

        Undo.RecordObject(rounds, "Assign round content");
        rounds.OmenPool = LoadAll<OmenDefinition>(OmenFolder);
        rounds.EventTable = LoadAll<RoundEventDefinition>(EventFolder);
        EditorUtility.SetDirty(rounds);
        Selection.activeGameObject = building.gameObject;
        Debug.Log($"[Rounds] RoundDirector on '{building.name}' with {rounds.OmenPool.Count} omens and {rounds.EventTable.Count} events.");
    }

    static OmenDefinition Omen(OmenType type, string fileId, string name, string description)
    {
        OmenDefinition omen = LoadOrCreate<OmenDefinition>($"{OmenFolder}/{fileId}.asset");
        omen.Type = type;
        omen.DisplayName = name;
        omen.Description = description;
        return omen;
    }

    static RoundEventDefinition Event(string id, string name, float weight, string description,
        params (OmenType omen, float multiplier)[] omenWeights)
    {
        RoundEventDefinition evt = LoadOrCreate<RoundEventDefinition>($"{EventFolder}/{id}.asset");
        evt.EventId = id;
        evt.DisplayName = name;
        evt.BaseWeight = weight;
        evt.Description = description;
        evt.OmenWeights.Clear();
        foreach ((OmenType omen, float multiplier) in omenWeights)
            evt.OmenWeights.Add(new OmenWeight { Omen = omen, Multiplier = multiplier });
        EditorUtility.SetDirty(evt);
        return evt;
    }

    static T LoadOrCreate<T>(string path) where T : ScriptableObject
    {
        T asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (asset != null)
            return asset;

        asset = ScriptableObject.CreateInstance<T>();
        AssetDatabase.CreateAsset(asset, path);
        return asset;
    }

    static List<T> LoadAll<T>(string folder) where T : ScriptableObject
    {
        var list = new List<T>();
        if (!AssetDatabase.IsValidFolder(folder))
            return list;

        foreach (string guid in AssetDatabase.FindAssets($"t:{typeof(T).Name}", new[] { folder }))
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid));
            if (asset != null)
                list.Add(asset);
        }

        return list;
    }

    static void EnsureFolder(string parent, string name)
    {
        if (!AssetDatabase.IsValidFolder($"{parent}/{name}"))
            AssetDatabase.CreateFolder(parent, name);
    }
}
