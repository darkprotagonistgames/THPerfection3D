using UnityEngine;

namespace THPerfection.Rounds
{
    /// <summary>
    /// One omen card. It carries no weights of its own: events read its <see cref="Type"/>
    /// to decide how likely they are while it is kept.
    /// </summary>
    [CreateAssetMenu(menuName = "THPerfection/Rounds/Omen", fileName = "Omen")]
    public sealed class OmenDefinition : ScriptableObject
    {
        [Tooltip("Unique per omen. Events weight themselves by this value.")]
        public OmenType Type;

        public string DisplayName;

        [TextArea] public string Description;

        [Tooltip("Chance to be one of the three omens offered, relative to other omens.")]
        [Min(0f)] public float DrawWeight = 1f;

        public string Id => Type != OmenType.None ? Type.ToString() : name;

        public string Label => string.IsNullOrWhiteSpace(DisplayName) ? Id : DisplayName;
    }
}
