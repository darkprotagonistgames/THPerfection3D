using Unity.Mathematics;

namespace THPerfection.Rounds
{
    /// <summary>Evenly packed spawn positions for a group that starts out together.</summary>
    public static class SwarmFormation
    {
        const float GoldenAngle = 2.39996323f;

        /// <summary>
        /// XZ offset of member <paramref name="index"/> from the middle of the group. Members sit about
        /// <paramref name="spacing"/> apart, or closer when the group would not fit in <paramref name="maxRadius"/>.
        /// </summary>
        public static float2 Offset(int index, int count, float spacing, float maxRadius)
        {
            // Sunflower spiral: the closest pair is a little over 1.5 steps apart, except next to the middle.
            float step = math.min(spacing * 0.6f, maxRadius / math.sqrt(math.max(1, count)));
            math.sincos(index * GoldenAngle, out float sin, out float cos);
            return new float2(cos, sin) * (step * math.sqrt(index));
        }
    }
}