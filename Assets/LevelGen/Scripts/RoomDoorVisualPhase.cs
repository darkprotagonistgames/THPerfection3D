namespace THPerfection.LevelGen
{
    /// <summary>
    /// Whether the run is in gameplay or in an active spawn/expansion pass. Doors look the same in both.
    /// Logical <see cref="CellDoorState"/> on <see cref="RoomInstance"/> is unchanged.
    /// </summary>
    public enum RoomDoorVisualPhase
    {
        Gameplay,
        Spawning,
    }

    public static class RoomDoorVisualRules
    {
        /// <summary>
        /// Doors to other rooms and doors to the outside show open. Closed doors never do.
        /// Collision follows the same rule, so a door that looks open can be walked through.
        /// </summary>
        public static bool ShouldShowOpen(CellDoorState logical, RoomDoorVisualPhase phase) =>
            logical != CellDoorState.Closed;
    }
}
