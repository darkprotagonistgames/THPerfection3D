using System;
using THPerfection.Weapons;
using Unity.Collections;
using Unity.Entities;
using Unity.Transforms;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Main-scene weapon hand: owns the player's <see cref="WeaponDeck{TCard}"/>, reads Attack1–Attack4
/// (keys 1–4 / gamepad face buttons) or HUD clicks, equips the picked card's ECS weapon system from the
/// baked <see cref="PlayerWeaponCatalogAuthoring"/> catalog, then the deck draws a new hand.
/// </summary>
[DisallowMultipleComponent]
public class PlayerInventoryManager : MonoBehaviour
{
    const int SlotCount = WeaponDeck<WeaponCardDefinition>.HandSize;

    static readonly string[] AttackActionNames =
    {
        "Attack1",
        "Attack2",
        "Attack3",
        "Attack4",
    };

    [Tooltip("Cards the run starts with. Shuffled at Start.")]
    public WeaponDeckDefinition StartingDeck;

    [Tooltip("0 = random seed each play session.")]
    public uint ShuffleSeed;

    InputSystem_Actions _actions;
    InputAction[] _attackActions = new InputAction[SlotCount];
    EntityManager _entityManager;
    EntityQuery _playerQuery;
    EntityQuery _catalogQuery;
    EntityQuery _activeWeaponQuery;
    bool _worldReady;
    bool _ready;
    bool _catalogMissingLogged;

    const float CatalogWaitTimeoutSeconds = 10f;
    float _catalogWaitStartTime;

    /// <summary>The player's weapon deck. Null until Start, or if no <see cref="StartingDeck"/> is set.</summary>
    public WeaponDeck<WeaponCardDefinition> Deck { get; private set; }

    void OnEnable()
    {
        _actions ??= new InputSystem_Actions();
        _actions.Player.Enable();

        InputActionMap playerMap = _actions.Player.Get();
        for (int i = 0; i < AttackActionNames.Length; i++)
            _attackActions[i] = playerMap.FindAction(AttackActionNames[i], throwIfNotFound: true);
    }

    void OnDisable()
    {
        if (_actions == null)
            return;

        _actions.Player.Disable();
        _actions.Dispose();
        _actions = null;
    }

    void Awake()
    {
        if (StartingDeck == null)
        {
            Debug.LogWarning("[PlayerInventoryManager] No StartingDeck assigned; the weapon hand stays empty. " +
                             "Run THPerfection/UI/Set Up Sample Scene HUD.");
            return;
        }

        uint seed = ShuffleSeed != 0 ? ShuffleSeed : (uint)Environment.TickCount | 1u;
        Deck = new WeaponDeck<WeaponCardDefinition>(StartingDeck.BuildCardList(), seed);
        Deck.DrawToFill();
    }

    void Start()
    {
        World world = World.DefaultGameObjectInjectionWorld;
        if (world == null)
        {
            Debug.LogError("[PlayerInventoryManager] No default ECS world found.");
            return;
        }

        _entityManager = world.EntityManager;
        _playerQuery = _entityManager.CreateEntityQuery(
            ComponentType.ReadOnly<PlayerMovementData>(),
            ComponentType.ReadOnly<LocalTransform>());
        _catalogQuery = _entityManager.CreateEntityQuery(
            ComponentType.ReadOnly<PlayerWeaponCatalogTag>(),
            ComponentType.ReadOnly<PlayerWeaponPrefabEntry>());
        _activeWeaponQuery = _entityManager.CreateEntityQuery(
            ComponentType.ReadOnly<ActivePlayerWeaponTag>());
        _catalogWaitStartTime = Time.realtimeSinceStartup;
        _worldReady = true;
    }

    void Update()
    {
        if (!_ready)
        {
            if (!_worldReady || _catalogQuery.IsEmpty)
            {
                if (_worldReady
                    && !_catalogMissingLogged
                    && Time.realtimeSinceStartup - _catalogWaitStartTime >= CatalogWaitTimeoutSeconds)
                {
                    _catalogMissingLogged = true;
                    Debug.LogError(
                        "[PlayerInventoryManager] No baked weapon catalog found after subscene load. " +
                        "Add PlayerWeaponCatalogAuthoring to a GameObject in your ECS subscene and list the weapon cards " +
                        "(THPerfection/UI/Set Up Sample Scene HUD does this), then rebake.");
                }

                return;
            }

            _ready = true;
        }

        if (_actions == null)
            return;

        // Weapon keys belong to the pause / omen UI while paused (keys 1–3 discard omens).
        if (GamePause.BlocksGameplayInput)
            return;

        for (int i = 0; i < _attackActions.Length; i++)
        {
            InputAction action = _attackActions[i];
            if (!action.WasPerformedThisFrame())
                continue;

            // Attack1 is also bound to the left mouse button; mouse clicks pick cards through the HUD instead.
            if (action.activeControl != null && action.activeControl.device is Pointer)
                continue;

            SelectHandSlot(i);
        }
    }

    /// <summary>
    /// Equips the card in hand slot <paramref name="slot"/> (0–3) and draws a new hand.
    /// Called by keys 1–4 / gamepad and by clicking a card in the HUD.
    /// </summary>
    public bool SelectHandSlot(int slot)
    {
        if (!_ready || Deck == null || slot < 0 || slot >= SlotCount)
            return false;

        if (GamePause.BlocksGameplayInput)
            return false;

        WeaponCardDefinition card = Deck.Hand[slot];
        if (card == null)
            return false;

        if (!TryGetPrefabEntity(card, out Entity prefabEntity))
            return false;

        if (_playerQuery.IsEmpty)
        {
            Debug.LogWarning("[PlayerInventoryManager] No player entity found.");
            return false;
        }

        if (!Deck.Select(slot))
            return false;

        DestroyActiveWeapon();

        Entity playerEntity = _playerQuery.GetSingletonEntity();
        LocalTransform playerTransform = _entityManager.GetComponentData<LocalTransform>(playerEntity);

        Entity weaponEntity = _entityManager.Instantiate(prefabEntity);
        _entityManager.SetComponentData(weaponEntity, playerTransform);

        if (!_entityManager.HasComponent<SnapToPlayerTag>(weaponEntity))
            _entityManager.AddComponent<SnapToPlayerTag>(weaponEntity);

        _entityManager.AddComponent<ActivePlayerWeaponTag>(weaponEntity);
        return true;
    }

    bool TryGetPrefabEntity(WeaponCardDefinition card, out Entity prefabEntity)
    {
        prefabEntity = Entity.Null;

        Entity catalogEntity = _catalogQuery.GetSingletonEntity();
        DynamicBuffer<PlayerWeaponPrefabEntry> catalog =
            _entityManager.GetBuffer<PlayerWeaponPrefabEntry>(catalogEntity);

        var id = new FixedString64Bytes(card.Id);
        for (int i = 0; i < catalog.Length; i++)
        {
            if (catalog[i].WeaponId != id)
                continue;

            prefabEntity = catalog[i].PrefabEntity;
            return prefabEntity != Entity.Null;
        }

        Debug.LogWarning($"[PlayerInventoryManager] Weapon '{card.Id}' is not in the baked catalog. " +
                         "Add its card to PlayerWeaponCatalogAuthoring in the subscene.");
        return false;
    }

    void DestroyActiveWeapon()
    {
        using var entities = _activeWeaponQuery.ToEntityArray(Allocator.Temp);
        for (int i = 0; i < entities.Length; i++)
        {
            if (_entityManager.Exists(entities[i]))
                _entityManager.DestroyEntity(entities[i]);
        }
    }
}
