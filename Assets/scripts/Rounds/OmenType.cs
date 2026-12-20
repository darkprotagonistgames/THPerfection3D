namespace THPerfection.Rounds
{
    /// <summary>
    /// One unique value per omen. Each <see cref="OmenDefinition"/> owns exactly one;
    /// <see cref="RoundEventDefinition"/> uses these to say how likely it is while that omen is kept.
    /// Add a value here when you add an omen asset.
    /// </summary>
    public enum OmenType : byte
    {
        None             = 0,
        FlickeringLights = 1,
        Overtime         = 2,
        MemoFromAbove    = 3,
        QuietFloor       = 4,
        Restructuring    = 5,
        ColdCoffee       = 6,
    }
}
