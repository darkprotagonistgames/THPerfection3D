using THPerfection.Rounds;
using THPerfection.Weapons;
using Unity.Entities;
using UnityEngine;
using UnityEngine.UIElements;

namespace THPerfection.UI
{
    /// <summary>
    /// Drives the side-panel HUD (GameHud.uxml): radar texture on the left; omen / weapon counters,
    /// player health, the equipped weapon card and the 4-card hand on the right.
    /// Polls its sources each frame and only touches the UI when a value changes.
    /// Clicking a hand card calls <see cref="PlayerInventoryManager.SelectHandSlot"/>.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UIDocument))]
    public sealed class GameHudController : MonoBehaviour
    {
        const int HandSize = WeaponDeck<WeaponCardDefinition>.HandSize;

        /// <summary>Keys shown on each hand slot; slot index = Attack1..Attack4.</summary>
        static readonly string[] SlotKeys = { "1", "2", "3", "4" };

        static readonly string[] StatNames = { "Power", "Amount", "Cooldown", "Range", "Special" };

        [Tooltip("Optional. Found in the scene when empty.")]
        public PlayerInventoryManager Inventory;

        [Tooltip("Optional. Found in the scene when empty.")]
        public RoundDirector Rounds;

        UIDocument _document;
        VisualElement _radarImage;
        Label _radarEmpty;
        Label _omensValue;
        Label _inventoryValue;
        Label _coinsValue;
        Label _healthValue;
        VisualElement _healthFill;
        Label _equippedName;
        Label _equippedKind;
        VisualElement _equippedIcon;
        Label _equippedInitials;
        Label _equippedDescription;
        readonly Label[] _statValues = new Label[StatNames.Length];
        readonly HandSlotView[] _slots = new HandSlotView[HandSize];

        EntityQuery _playerHealthQuery;
        bool _hasHealthQuery;

        Texture2D _shownRadar;
        int _shownOmens = int.MinValue;
        int _shownInventory = int.MinValue;
        int _shownCoins = int.MinValue;
        float _shownHealth = float.NaN;
        float _shownMaxHealth = float.NaN;
        WeaponCardDefinition _shownEquipped;
        bool _equippedInitialised;
        readonly WeaponCardDefinition[] _shownHand = new WeaponCardDefinition[HandSize];
        bool _handInitialised;

        sealed class HandSlotView
        {
            public VisualElement Root;
            public VisualElement Icon;
            public Label Initials;
            public Label Name;
        }

        void OnEnable()
        {
            _document = GetComponent<UIDocument>();
            TryBind();
        }

        void OnDisable()
        {
            // UIDocument rebuilds its tree when re-enabled; bind again then.
            _omensValue = null;
        }

        /// <summary>Finds the HUD elements once the UIDocument has built its tree.</summary>
        bool TryBind()
        {
            VisualElement root = _document != null ? _document.rootVisualElement : null;
            if (root == null || root.Q<Label>("omens-value") == null)
                return false;

            _radarImage = root.Q<VisualElement>("radar-image");
            _radarEmpty = root.Q<Label>("radar-empty");
            _inventoryValue = root.Q<Label>("inventory-value");
            _coinsValue = root.Q<Label>("coins-value");
            _healthValue = root.Q<Label>("health-value");
            _healthFill = root.Q<VisualElement>("health-fill");
            _equippedName = root.Q<Label>("equipped-name");
            _equippedKind = root.Q<Label>("equipped-kind");
            _equippedIcon = root.Q<VisualElement>("equipped-icon");
            _equippedInitials = root.Q<Label>("equipped-initials");
            _equippedDescription = root.Q<Label>("equipped-description");

            BuildStats(root.Q<VisualElement>("equipped-stats"));
            for (int i = 0; i < HandSize; i++)
                _slots[i] = BuildHandSlot(root.Q<VisualElement>($"hand-slot-{i}"), i);

            ResetShownState();
            _omensValue = root.Q<Label>("omens-value");
            return true;
        }

        void Start()
        {
            if (Inventory == null)
                Inventory = FindAnyObjectByType<PlayerInventoryManager>();
            if (Rounds == null)
                Rounds = FindAnyObjectByType<RoundDirector>();
        }

        void OnDestroy()
        {
            if (_hasHealthQuery && World.DefaultGameObjectInjectionWorld is { IsCreated: true })
                _playerHealthQuery.Dispose();
            _hasHealthQuery = false;
        }

        void Update()
        {
            if (_omensValue == null && !TryBind())
                return;

            UpdateRadar();
            UpdateCounters();
            UpdateHealth();
            UpdateWeapons();
        }

        void ResetShownState()
        {
            _shownRadar = null;
            _shownOmens = int.MinValue;
            _shownInventory = int.MinValue;
            _shownCoins = int.MinValue;
            _shownHealth = float.NaN;
            _shownMaxHealth = float.NaN;
            _equippedInitialised = false;
            _handInitialised = false;
            if (_radarImage != null)
                _radarImage.style.backgroundImage = StyleKeyword.None;
        }

        // ---------- Left panel ----------

        void UpdateRadar()
        {
            Texture2D tex = RadarTextureHolder.Texture;
            if (tex == _shownRadar)
                return;

            _shownRadar = tex;
            _radarImage.style.backgroundImage = tex != null
                ? new StyleBackground(Background.FromTexture2D(tex))
                : new StyleBackground(StyleKeyword.None);
            _radarEmpty.style.display = tex != null ? DisplayStyle.None : DisplayStyle.Flex;
        }

        // ---------- Right panel ----------

        void UpdateCounters()
        {
            int omens = Rounds != null ? Rounds.OmensRemaining : 0;
            if (omens != _shownOmens)
            {
                _shownOmens = omens;
                _omensValue.text = omens.ToString("00");
            }

            int cards = Inventory != null && Inventory.Deck != null ? Inventory.Deck.DrawPileCount : 0;
            if (cards != _shownInventory)
            {
                _shownInventory = cards;
                _inventoryValue.text = cards.ToString("00");
            }

            if (RunWallet.Coins != _shownCoins)
            {
                _shownCoins = RunWallet.Coins;
                _coinsValue.text = _shownCoins.ToString("00");
            }
        }

        void UpdateHealth()
        {
            if (!TryGetPlayerHealth(out Health health))
                return;

            if (Mathf.Approximately(health.Value, _shownHealth) && Mathf.Approximately(health.Max, _shownMaxHealth))
                return;

            _shownHealth = health.Value;
            _shownMaxHealth = health.Max;

            float current = Mathf.Max(0f, health.Value);
            float max = health.Max > 0f ? health.Max : Mathf.Max(current, 1f);
            _healthValue.text = $"{Mathf.CeilToInt(current)} / {Mathf.CeilToInt(max)}";
            _healthFill.style.width = Length.Percent(Mathf.Clamp01(current / max) * 100f);
        }

        bool TryGetPlayerHealth(out Health health)
        {
            health = default;
            World world = World.DefaultGameObjectInjectionWorld;
            if (world == null || !world.IsCreated)
                return false;

            if (!_hasHealthQuery)
            {
                _playerHealthQuery = world.EntityManager.CreateEntityQuery(
                    ComponentType.ReadOnly<PlayerMovementData>(),
                    ComponentType.ReadOnly<Health>());
                _hasHealthQuery = true;
            }

            if (_playerHealthQuery.CalculateEntityCount() != 1)
                return false;

            health = _playerHealthQuery.GetSingleton<Health>();
            return true;
        }

        void UpdateWeapons()
        {
            WeaponDeck<WeaponCardDefinition> deck = Inventory != null ? Inventory.Deck : null;

            WeaponCardDefinition equipped = deck?.Equipped;
            if (!_equippedInitialised || equipped != _shownEquipped)
            {
                _equippedInitialised = true;
                _shownEquipped = equipped;
                ShowEquipped(equipped);
            }

            for (int i = 0; i < HandSize; i++)
            {
                WeaponCardDefinition card = deck != null ? deck.Hand[i] : null;
                if (_handInitialised && card == _shownHand[i])
                    continue;

                _shownHand[i] = card;
                ShowHandSlot(_slots[i], card);
            }

            _handInitialised = true;
        }

        void ShowEquipped(WeaponCardDefinition card)
        {
            if (card == null)
            {
                _equippedName.text = "NO WEAPON";
                _equippedKind.text = string.Empty;
                SetIcon(_equippedIcon, _equippedInitials, null);
                for (int i = 0; i < _statValues.Length; i++)
                    _statValues[i].text = RomanNumerals.From(0);
                _equippedDescription.text = "Pick a card from your hand (1-4).";
                return;
            }

            _equippedName.text = card.Label.ToUpperInvariant();
            _equippedKind.text = string.IsNullOrWhiteSpace(card.Kind) ? string.Empty : card.Kind.ToUpperInvariant();
            SetIcon(_equippedIcon, _equippedInitials, card);
            _statValues[0].text = RomanNumerals.From(card.Power);
            _statValues[1].text = RomanNumerals.From(card.Amount);
            _statValues[2].text = RomanNumerals.From(card.Cooldown);
            _statValues[3].text = RomanNumerals.From(card.Range);
            _statValues[4].text = RomanNumerals.From(card.Special);
            _equippedDescription.text = card.Description;
        }

        void ShowHandSlot(HandSlotView slot, WeaponCardDefinition card)
        {
            if (slot == null)
                return;

            slot.Root.EnableInClassList("hand-slot--empty", card == null);
            slot.Name.text = card != null ? card.Label : string.Empty;
            SetIcon(slot.Icon, slot.Initials, card);
        }

        static void SetIcon(VisualElement icon, Label initials, WeaponCardDefinition card)
        {
            Sprite sprite = card != null ? card.Icon : null;
            icon.style.backgroundImage = sprite != null
                ? new StyleBackground(sprite)
                : new StyleBackground(StyleKeyword.None);
            initials.text = card != null && sprite == null ? Initials(card.Label) : string.Empty;
        }

        public static string Initials(string label)
        {
            if (string.IsNullOrWhiteSpace(label))
                return "?";

            string[] words = label.Split(' ', System.StringSplitOptions.RemoveEmptyEntries);
            if (words.Length == 1)
                return words[0].Substring(0, Mathf.Min(2, words[0].Length)).ToUpperInvariant();
            return $"{char.ToUpperInvariant(words[0][0])}{char.ToUpperInvariant(words[1][0])}";
        }

        // ---------- Building ----------

        void BuildStats(VisualElement container)
        {
            container.Clear();
            for (int i = 0; i < StatNames.Length; i++)
            {
                var row = new VisualElement();
                row.AddToClassList("stat-row");
                var label = new Label(StatNames[i]);
                label.AddToClassList("stat-label");
                var value = new Label(RomanNumerals.From(0));
                value.AddToClassList("stat-value");
                row.Add(label);
                row.Add(value);
                container.Add(row);
                _statValues[i] = value;
            }
        }

        HandSlotView BuildHandSlot(VisualElement root, int index)
        {
            if (root == null)
                return null;

            root.Clear();
            var icon = new VisualElement { pickingMode = PickingMode.Ignore };
            icon.AddToClassList("card-icon");
            var initials = new Label { pickingMode = PickingMode.Ignore };
            initials.AddToClassList("card-initials");
            icon.Add(initials);

            var name = new Label { pickingMode = PickingMode.Ignore };
            name.AddToClassList("hand-slot-name");
            var key = new Label(SlotKeys[index]) { pickingMode = PickingMode.Ignore };
            key.AddToClassList("hand-slot-key");

            root.Add(icon);
            root.Add(name);
            root.Add(key);

            int slot = index;
            root.RegisterCallback<ClickEvent>(_ =>
            {
                if (Inventory != null)
                    Inventory.SelectHandSlot(slot);
            });

            return new HandSlotView { Root = root, Icon = icon, Initials = initials, Name = name };
        }
    }
}
