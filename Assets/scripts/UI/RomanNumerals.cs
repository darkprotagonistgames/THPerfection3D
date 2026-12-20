namespace THPerfection.UI
{
    /// <summary>Small roman numerals for card stats (0 shows as a dash).</summary>
    public static class RomanNumerals
    {
        static readonly string[] Small = { "-", "I", "II", "III", "IV", "V", "VI", "VII", "VIII", "IX", "X" };

        public static string From(int value)
        {
            if (value <= 0)
                return Small[0];
            return value < Small.Length ? Small[value] : value.ToString();
        }
    }
}
