using UnityEngine;

namespace THPerfection.Weapons
{
    /// <summary>
    /// One weapon card in the player's weapon deck. The HUD shows its name, icon, stats and
    /// description; <see cref="PlayerInventoryManager"/> equips the ECS weapon-system prefab that
    /// <see cref="PlayerWeaponCatalogAuthoring"/> baked under the same <see cref="Id"/>.
    /// </summary>
    [CreateAssetMenu(menuName = "THPerfection/Weapons/Weapon Card", fileName = "WeaponCard")]
    public sealed class WeaponCardDefinition : ScriptableObject
    {
        public const int MaxStat = 5;

        [Tooltip("Unique id. The baked weapon catalog maps this id to the weapon-system prefab.")]
        public string WeaponId;

        public string DisplayName;

        [Tooltip("Short label shown next to the name, e.g. Melee or Gun.")]
        public string Kind = "Weapon";

        [Tooltip("Optional. The HUD shows the name's initials when empty.")]
        public Sprite Icon;

        [Tooltip("Weapon-system prefab (ConeAttack / TargetedAttack root). Baked by PlayerWeaponCatalogAuthoring.")]
        public GameObject WeaponSystemPrefab;

        [Tooltip("Coins it costs in the store. GUESS: 3.")]
        [Min(0)] public int Price = 3;

        [Header("Card stats (display only, I to V)")]
        [Range(0, MaxStat)] public int Power = 1;
        [Range(0, MaxStat)] public int Amount = 1;
        [Range(0, MaxStat)] public int Cooldown = 1;
        [Range(0, MaxStat)] public int Range = 1;
        [Range(0, MaxStat)] public int Special;

        [TextArea] public string Description;

        public string Id => string.IsNullOrWhiteSpace(WeaponId) ? name : WeaponId;

        public string Label => string.IsNullOrWhiteSpace(DisplayName) ? Id : DisplayName;
    }
}
