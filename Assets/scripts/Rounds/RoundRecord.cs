using System.Collections.Generic;

namespace THPerfection.Rounds
{
    public enum RoundPhase : byte
    {
        Idle          = 0,
        ChoosingOmen  = 1,
        ApplyingEvents = 2,
        Gameplay      = 3,
    }

    /// <summary>
    /// What happened in one round. Kept on <see cref="RoundDirector.History"/> so events, UI
    /// and debug can read the offered / discarded / kept omens (GameDesign: log the active pair).
    /// </summary>
    public sealed class RoundRecord
    {
        public int RoundIndex;
        public uint Seed;
        public readonly List<OmenDefinition> Offered = new();
        public OmenDefinition Discarded;
        public readonly List<OmenDefinition> Kept = new();
        public readonly List<RoundEventDefinition> RolledEvents = new();
        public readonly List<string> AppliedLog = new();
        public int RoomsAdded;
        public int EnemiesSpawned;
    }
}
