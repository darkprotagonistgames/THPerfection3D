using System.Collections.Generic;
using Unity.Mathematics;

namespace THPerfection.Rounds
{
    /// <summary>
    /// Pure round math: draw omens, weight events by the kept pair, roll events.
    /// No Unity lifecycle, no spawning — <see cref="RoundDirector"/> applies results.
    /// </summary>
    public static class RoundRoller
    {
        public const int OmensOffered = 3;

        /// <summary>Deterministic, never-zero seed for a round step.</summary>
        public static uint SeedFor(uint runSeed, int roundIndex, uint salt)
        {
            uint seed = math.hash(new uint3(runSeed, (uint)roundIndex, salt));
            return seed == 0 ? 1u : seed;
        }

        /// <summary>Picks up to three distinct omens by <see cref="OmenDefinition.DrawWeight"/>.</summary>
        public static List<OmenDefinition> DrawOmens(IReadOnlyList<OmenDefinition> pool, uint seed, int count = OmensOffered)
        {
            var result = new List<OmenDefinition>(count);
            var candidates = new List<OmenDefinition>();
            var weights = new List<float>();

            for (int i = 0; i < pool.Count; i++)
            {
                if (pool[i] != null && pool[i].DrawWeight > 0f && !candidates.Contains(pool[i]))
                {
                    candidates.Add(pool[i]);
                    weights.Add(pool[i].DrawWeight);
                }
            }

            var rng = new Random(seed);
            while (result.Count < count && candidates.Count > 0)
            {
                int pick = PickWeighted(weights, ref rng);
                if (pick < 0)
                    break;

                result.Add(candidates[pick]);
                candidates.RemoveAt(pick);
                weights.RemoveAt(pick);
            }

            return result;
        }

        /// <summary>
        /// Weight = event BaseWeight × the event's multiplier for each kept omen's <see cref="OmenType"/>.
        /// Returns 0 when the event is gated by <see cref="RoundEventDefinition.RequiresAnyOmen"/> and neither kept omen matches.
        /// </summary>
        public static float EventWeight(RoundEventDefinition evt, IReadOnlyList<OmenDefinition> kept)
        {
            if (evt == null || evt.BaseWeight <= 0f)
                return 0f;

            if (evt.RequiresAnyOmen != null && evt.RequiresAnyOmen.Count > 0)
            {
                bool unlocked = false;
                for (int i = 0; i < kept.Count && !unlocked; i++)
                    unlocked = kept[i] != null && evt.RequiresAnyOmen.Contains(kept[i].Type);

                if (!unlocked)
                    return 0f;
            }

            float weight = evt.BaseWeight;
            for (int i = 0; i < kept.Count; i++)
            {
                if (kept[i] != null)
                    weight *= evt.MultiplierFor(kept[i].Type);
            }

            return weight;
        }

        public static List<RoundEventDefinition> RollEvents(
            IReadOnlyList<RoundEventDefinition> table,
            IReadOnlyList<OmenDefinition> kept,
            int eventCount,
            uint seed)
        {
            var result = new List<RoundEventDefinition>(eventCount);
            var candidates = new List<RoundEventDefinition>();
            var weights = new List<float>();

            for (int i = 0; i < table.Count; i++)
            {
                float w = EventWeight(table[i], kept);
                if (w > 0f)
                {
                    candidates.Add(table[i]);
                    weights.Add(w);
                }
            }

            var rng = new Random(seed);
            while (result.Count < eventCount && candidates.Count > 0)
            {
                int pick = PickWeighted(weights, ref rng);
                if (pick < 0)
                    break;

                result.Add(candidates[pick]);
                candidates.RemoveAt(pick);
                weights.RemoveAt(pick);
            }

            return result;
        }

        static int PickWeighted(List<float> weights, ref Random rng)
        {
            float total = 0f;
            for (int i = 0; i < weights.Count; i++)
                total += weights[i];

            if (total <= 0f)
                return -1;

            float roll = rng.NextFloat(0f, total);
            for (int i = 0; i < weights.Count; i++)
            {
                roll -= weights[i];
                if (roll < 0f)
                    return i;
            }

            return weights.Count - 1;
        }
    }
}
