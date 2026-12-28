using THPerfection.UI;
using THPerfection.Weapons;
using UnityEngine;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UIElements;

namespace THPerfection.Store
{
    /// <summary>
    /// Shows a <see cref="CardStore{TCard}"/> in the HUD's store panel (GameHud.uxml, inside game-view).
    /// Owned by <see cref="Rounds.MapExitDirector"/>, which reads the clicks.
    /// </summary>
    public sealed class StoreView
    {
        VisualElement _panel;
        VisualElement _cards;
        Label _coins;
        Label _leave;
        bool _shownForGamepad;
        CardStore<WeaponCardDefinition> _store;

        /// <summary>Offer clicked since last read, or -1.</summary>
        public int ClickedOffer { get; set; } = -1;
        public bool LeaveClicked { get; set; }

        /// <summary>Finds the panel. False when the HUD is missing. Rebinds after the UIDocument rebuilds its tree.</summary>
        public bool TryBind()
        {
            if (_panel != null && _panel.panel != null)
                return true;

            _panel = null;
            var hud = Object.FindAnyObjectByType<GameHudController>();
            UIDocument document = hud != null ? hud.GetComponent<UIDocument>() : null;
            VisualElement panel = document != null ? document.rootVisualElement?.Q<VisualElement>("store-panel") : null;
            if (panel == null || panel.panel == null)
                return false;

            _cards = panel.Q<VisualElement>("store-cards");
            _coins = panel.Q<Label>("store-coins");
            _leave = panel.Q<Label>("store-leave");
            _leave.RegisterCallback<ClickEvent>(_ => LeaveClicked = true);
            _panel = panel;

            if (_store != null)
                Show();
            return true;
        }

        public void Open(CardStore<WeaponCardDefinition> store)
        {
            _store = store;
            ClearClicks();
            Show();
        }

        public void Close()
        {
            _store = null;
            ClearClicks();
            if (_panel != null)
                _panel.style.display = DisplayStyle.None;
        }

        public void ClearClicks()
        {
            ClickedOffer = -1;
            LeaveClicked = false;
        }

        /// <summary>Redraws the button prompts when a controller is connected or removed.</summary>
        public void RefreshPrompts()
        {
            if (_shownForGamepad != InputPrompt.UsesGamepad)
                Show();
        }

        /// <summary>Redraws the offers and coin count, e.g. after a purchase.</summary>
        public void Show()
        {
            _panel.style.display = DisplayStyle.Flex;
            _shownForGamepad = InputPrompt.UsesGamepad;
            _coins.text = $"Coins: {RunWallet.Coins}";
            _leave.text = $"LEAVE [{InputPrompt.For(GamepadButton.South, "Space")}]";
            _cards.Clear();
            for (int i = 0; i < _store.Offers.Count; i++)
                _cards.Add(BuildCard(i));
        }

        VisualElement BuildCard(int index)
        {
            WeaponCardDefinition card = _store.Offers[index];
            bool sold = _store.IsSold(index);
            int price = _store.PriceOf(index);

            var root = new VisualElement();
            root.AddToClassList("store-card");
            root.EnableInClassList("store-card--unavailable", sold || price > RunWallet.Coins);

            var icon = new VisualElement();
            icon.AddToClassList("card-icon");
            icon.AddToClassList("store-card-icon");
            if (card.Icon != null)
            {
                icon.style.backgroundImage = new StyleBackground(card.Icon);
            }
            else
            {
                var initials = new Label(GameHudController.Initials(card.Label));
                initials.AddToClassList("card-initials");
                icon.Add(initials);
            }

            root.Add(icon);
            AddLabel(root, card.Label, "store-card-name");
            AddLabel(root, card.Kind, "store-card-kind");
            AddLabel(root, card.Description, "store-card-text");
            AddLabel(root, sold ? "SOLD" : $"{price} {(price == 1 ? "coin" : "coins")}  [{InputPrompt.ForCard(index)}]", "store-card-price");

            root.RegisterCallback<ClickEvent>(_ => ClickedOffer = index);
            return root;
        }

        static void AddLabel(VisualElement parent, string text, string className)
        {
            var label = new Label(text);
            label.AddToClassList(className);
            parent.Add(label);
        }
    }
}
