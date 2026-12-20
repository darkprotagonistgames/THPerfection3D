using System.Collections.Generic;
using THPerfection.Rounds;
using THPerfection.UI;
using THPerfection.Weapons;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

/// <summary>
/// Creates the bat / gun weapon variants, their weapon cards and the starting weapon deck, the HUD
/// panel settings, and wires everything into SampleScene and its sampleSub subscene.
/// Existing variants and cards are left as they are, so your tuning survives re-running it.
/// </summary>
public static class GameHudSetupMenu
{
    const string BatSystemPath = "Assets/prefab/characters/player/wepons/bbbat/BBBAttakSystem.prefab";
    const string PistolSystemPath = "Assets/prefab/characters/player/wepons/pistol/PistolSystem.prefab";
    const string VariantFolder = "Assets/prefab/characters/player/wepons/variants";

    const string WeaponsRoot = "Assets/Weapons";
    const string CardFolder = WeaponsRoot + "/Cards";
    const string DeckPath = WeaponsRoot + "/StartingWeaponDeck.asset";
    const int CopiesPerCard = 3;

    const string HudFolder = "Assets/UI/Hud";
    const string HudTreePath = HudFolder + "/GameHud.uxml";
    const string HudThemePath = HudFolder + "/HudTheme.tss";
    const string PanelSettingsPath = HudFolder + "/GameHudPanelSettings.asset";

    const string SubScenePath = "Assets/Scenes/SampleScene/sampleSub.unity";
    const string HudObjectName = "GameHUD";

    /// <summary>Left panel width in the HUD (GameHud.uss .side-panel) plus a margin, for IMGUI overlays.</summary>
    const float LeftPanelWidth = 380f;

    [MenuItem("THPerfection/UI/Set Up Sample Scene HUD")]
    public static void SetUpSampleScene()
    {
        WeaponDeckDefinition deck = CreateWeaponContent();
        PanelSettings panel = CreatePanelSettings();
        var tree = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(HudTreePath);
        if (tree == null)
        {
            Debug.LogError($"[HUD] Missing {HudTreePath}.");
            return;
        }

        WireSubscene(deck);
        WireMainScene(deck, panel, tree);
        AssetDatabase.SaveAssets();
        Debug.Log("[HUD] Sample scene HUD set up. Enter Play mode to try it.");
    }

    [MenuItem("THPerfection/Weapons/Create Bat And Gun Cards")]
    public static void CreateWeaponContentMenu()
    {
        CreateWeaponContent();
        AssetDatabase.SaveAssets();
    }

    // ---------------- Weapons ----------------

    static WeaponDeckDefinition CreateWeaponContent()
    {
        EnsureFolder("Assets/prefab/characters/player/wepons", "variants");
        EnsureFolder("Assets", "Weapons");
        EnsureFolder(WeaponsRoot, "Cards");

        var batBase = AssetDatabase.LoadAssetAtPath<GameObject>(BatSystemPath);
        var pistolBase = AssetDatabase.LoadAssetAtPath<GameObject>(PistolSystemPath);
        if (batBase == null || pistolBase == null)
        {
            Debug.LogError($"[HUD] Could not find {BatSystemPath} or {PistolSystemPath}.");
            return null;
        }

        GameObject wideSwing = ConeVariant(batBase, "WideSwingSystem", range: 40f, angle: 160f, cooldown: 1.4f, hitPrefab: "WideSwingHit");
        GameObject quickJab = ConeVariant(batBase, "QuickJabSystem", range: 30f, angle: 50f, cooldown: 0.5f, hitPrefab: "QuickJabHit");
        GameObject longBat = ConeVariant(batBase, "LongBatSystem", range: 60f, angle: 90f, cooldown: 1.3f, hitPrefab: "LongBatHit");
        GameObject rapidPistol = TargetedVariant(pistolBase, "RapidPistolSystem", range: 100f, cooldown: 0.4f);
        GameObject longRifle = TargetedVariant(pistolBase, "LongRifleSystem", range: 240f, cooldown: 1.8f);

        // Stats are display ratings, I (low) to V (high). Higher Cooldown = faster attacks.
        // Damage comes from the shared hit prefab, so Power matches within each family.
        var cards = new List<WeaponCardDefinition>
        {
            Card("bat", "Bat", "Melee", batBase, 3, 1, 3, 2, 0,
                "A trusty office bat. Swings in a 90 degree arc in front of you."),
            Card("wide_swing", "Wide Swing", "Melee", wideSwing, 3, 1, 2, 2, 2,
                "A slow, sweeping 160 degree arc that catches everything nearby."),
            Card("quick_jab", "Quick Jab", "Melee", quickJab, 3, 1, 5, 1, 0,
                "Short and narrow, but twice as fast as a normal swing."),
            Card("long_bat", "Long Bat", "Melee", longBat, 3, 1, 2, 4, 0,
                "Extra reach for keeping the crowd at a distance."),
            Card("pistol", "Pistol", "Gun", pistolBase, 2, 1, 3, 3, 0,
                "Fires at the nearest target in range."),
            Card("rapid_pistol", "Rapid Pistol", "Gun", rapidPistol, 2, 1, 5, 2, 0,
                "Shorter range, much faster trigger."),
            Card("long_rifle", "Long Rifle", "Gun", longRifle, 2, 1, 1, 5, 0,
                "Reaches across the room. Slow to fire."),
        };

        var deck = AssetDatabase.LoadAssetAtPath<WeaponDeckDefinition>(DeckPath);
        if (deck == null)
        {
            deck = ScriptableObject.CreateInstance<WeaponDeckDefinition>();
            foreach (WeaponCardDefinition card in cards)
                deck.Cards.Add(new WeaponDeckDefinition.Entry { Card = card, Copies = CopiesPerCard });
            AssetDatabase.CreateAsset(deck, DeckPath);
        }

        AssetDatabase.SaveAssets();
        Debug.Log($"[HUD] Weapon variants in {VariantFolder}, cards in {CardFolder}, deck at {DeckPath}.");
        return deck;
    }

    /// <summary><paramref name="hitPrefab"/> is the hit area sized for this range and arc, in <see cref="VariantFolder"/>.</summary>
    static GameObject ConeVariant(GameObject basePrefab, string name, float range, float angle, float cooldown, string hitPrefab)
    {
        return Variant(basePrefab, name, root =>
        {
            var cone = root.GetComponentInChildren<ConeAttackAuthoring>(true);
            if (cone == null)
            {
                Debug.LogError($"[HUD] {basePrefab.name} has no ConeAttackAuthoring.");
                return;
            }
            cone.Range = range;
            cone.ConeAngleDegrees = angle;
            var hit = AssetDatabase.LoadAssetAtPath<GameObject>($"{VariantFolder}/{hitPrefab}.prefab");
            if (hit != null)
                cone.ConeAttackPrefab = hit;
            else
                Debug.LogWarning($"[HUD] {name}: no {hitPrefab} prefab, using the normal bat's hit area.");
            cone.Cooldown = cooldown;
        });
    }

    static GameObject TargetedVariant(GameObject basePrefab, string name, float range, float cooldown)
    {
        return Variant(basePrefab, name, root =>
        {
            var targeted = root.GetComponentInChildren<TargetedAttackAuthoring>(true);
            if (targeted == null)
            {
                Debug.LogError($"[HUD] {basePrefab.name} has no TargetedAttackAuthoring.");
                return;
            }
            targeted.Range = range;
            targeted.Cooldown = cooldown;
        });
    }

    static GameObject Variant(GameObject basePrefab, string name, System.Action<GameObject> tweak)
    {
        string path = $"{VariantFolder}/{name}.prefab";
        var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (existing != null)
            return existing;

        var instance = (GameObject)PrefabUtility.InstantiatePrefab(basePrefab);
        try
        {
            instance.name = name;
            tweak(instance);
            // Saving a prefab instance as a new asset makes a Prefab Variant of the base.
            return PrefabUtility.SaveAsPrefabAsset(instance, path);
        }
        finally
        {
            Object.DestroyImmediate(instance);
        }
    }

    static WeaponCardDefinition Card(string id, string displayName, string kind, GameObject system,
        int power, int amount, int cooldown, int range, int special, string description)
    {
        string path = $"{CardFolder}/{displayName.Replace(" ", string.Empty)}.asset";
        var card = AssetDatabase.LoadAssetAtPath<WeaponCardDefinition>(path);
        if (card != null)
        {
            if (card.WeaponSystemPrefab == null)
            {
                card.WeaponSystemPrefab = system;
                EditorUtility.SetDirty(card);
            }
            return card;
        }

        card = ScriptableObject.CreateInstance<WeaponCardDefinition>();
        card.WeaponId = id;
        card.DisplayName = displayName;
        card.Kind = kind;
        card.WeaponSystemPrefab = system;
        card.Power = power;
        card.Amount = amount;
        card.Cooldown = cooldown;
        card.Range = range;
        card.Special = special;
        card.Description = description;
        AssetDatabase.CreateAsset(card, path);
        return card;
    }

    // ---------------- UI assets ----------------

    static PanelSettings CreatePanelSettings()
    {
        var panel = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelSettingsPath);
        if (panel != null)
            return panel;

        panel = ScriptableObject.CreateInstance<PanelSettings>();
        panel.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(HudThemePath);
        panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
        panel.referenceResolution = new Vector2Int(1920, 1080);
        panel.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
        panel.match = 1f; // keep the panels full height on any aspect ratio
        AssetDatabase.CreateAsset(panel, PanelSettingsPath);
        return panel;
    }

    // ---------------- Scenes ----------------

    static void WireSubscene(WeaponDeckDefinition deck)
    {
        if (deck == null)
            return;

        Scene sub = SceneManager.GetSceneByPath(SubScenePath);
        bool openedHere = false;
        if (!sub.IsValid() || !sub.isLoaded)
        {
            sub = EditorSceneManager.OpenScene(SubScenePath, OpenSceneMode.Additive);
            openedHere = true;
        }

        PlayerWeaponCatalogAuthoring catalog = null;
        foreach (GameObject root in sub.GetRootGameObjects())
        {
            catalog = root.GetComponentInChildren<PlayerWeaponCatalogAuthoring>(true);
            if (catalog != null)
                break;
        }

        if (catalog == null)
        {
            var go = new GameObject("PlayerWeaponCatalog");
            SceneManager.MoveGameObjectToScene(go, sub);
            catalog = go.AddComponent<PlayerWeaponCatalogAuthoring>();
            Undo.RegisterCreatedObjectUndo(go, "Create weapon catalog");
        }

        Undo.RecordObject(catalog, "Fill weapon catalog");
        catalog.Cards.Clear();
        foreach (WeaponDeckDefinition.Entry entry in deck.Cards)
        {
            if (entry.Card != null && !catalog.Cards.Contains(entry.Card))
                catalog.Cards.Add(entry.Card);
        }
        EditorUtility.SetDirty(catalog);

        foreach (GameObject root in sub.GetRootGameObjects())
        {
            var radarConfig = root.GetComponentInChildren<RadarConfigAuthoring>(true);
            if (radarConfig == null)
                continue;

            Undo.RecordObject(radarConfig, "Set radar color");
            radarConfig.TargetColor = new Color32(0xF0, 0xC0, 0x6A, 0xFF); // Lu gold
            EditorUtility.SetDirty(radarConfig);
            break;
        }

        EditorSceneManager.MarkSceneDirty(sub);
        EditorSceneManager.SaveScene(sub);
        if (openedHere)
            EditorSceneManager.CloseScene(sub, true);
    }

    static void WireMainScene(WeaponDeckDefinition deck, PanelSettings panel, VisualTreeAsset tree)
    {
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != "Assets/SampleScene.unity")
            Debug.LogWarning($"[HUD] Active scene is '{scene.path}', not Assets/SampleScene.unity. Setting it up anyway.");

        // Weapon deck on the inventory manager.
        PlayerInventoryManager inventory = FindInScene<PlayerInventoryManager>(scene);
        if (inventory == null)
        {
            Debug.LogWarning("[HUD] No PlayerInventoryManager in the scene; add one and assign StartingDeck.");
        }
        else if (deck != null)
        {
            Undo.RecordObject(inventory, "Assign weapon deck");
            inventory.StartingDeck = deck;
            EditorUtility.SetDirty(inventory);
        }

        // HUD object.
        GameObject hud = null;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name == HudObjectName)
            {
                hud = root;
                break;
            }
        }

        if (hud == null)
        {
            hud = new GameObject(HudObjectName);
            SceneManager.MoveGameObjectToScene(hud, scene);
            Undo.RegisterCreatedObjectUndo(hud, "Create GameHUD");
        }

        // Explicit null checks: Unity's fake-null components are not caught by the null-coalescing operator.
        UIDocument document = hud.GetComponent<UIDocument>();
        if (document == null)
            document = Undo.AddComponent<UIDocument>(hud);
        Undo.RecordObject(document, "Configure HUD document");
        document.panelSettings = panel;
        document.visualTreeAsset = tree;
        EditorUtility.SetDirty(document);

        GameHudController controller = hud.GetComponent<GameHudController>();
        if (controller == null)
            controller = Undo.AddComponent<GameHudController>(hud);
        Undo.RecordObject(controller, "Configure HUD");
        controller.Inventory = inventory;
        controller.Rounds = FindInScene<RoundDirector>(scene);
        EditorUtility.SetDirty(controller);

        // The HUD shows the radar now; hide the old radar canvas (not deleted).
        RadarUIBridge radar = FindInScene<RadarUIBridge>(scene);
        if (radar != null)
        {
            Canvas canvas = radar.GetComponentInParent<Canvas>(true);
            GameObject old = canvas != null ? canvas.rootCanvas.gameObject : radar.gameObject;
            Undo.RecordObject(old, "Hide old radar canvas");
            old.SetActive(false);
        }

        // Keep the IMGUI round status out from under the left panel.
        RoundOmenDebugUI omenUi = FindInScene<RoundOmenDebugUI>(scene);
        if (omenUi != null && omenUi.StatusPosition.x < LeftPanelWidth)
        {
            Undo.RecordObject(omenUi, "Move round status");
            omenUi.StatusPosition = new Vector2(LeftPanelWidth, omenUi.StatusPosition.y);
            EditorUtility.SetDirty(omenUi);
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    static T FindInScene<T>(Scene scene) where T : Component
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            T found = root.GetComponentInChildren<T>(true);
            if (found != null)
                return found;
        }
        return null;
    }

    static void EnsureFolder(string parent, string name)
    {
        if (!AssetDatabase.IsValidFolder($"{parent}/{name}"))
            AssetDatabase.CreateFolder(parent, name);
    }
}
