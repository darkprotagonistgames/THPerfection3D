using NUnit.Framework;
using Unity.Mathematics;

namespace THPerfection.Rounds.Tests
{
    public sealed class SwarmFormationTests
    {
        [Test]
        public void Swarm_IsTight_WithoutStacking()
        {
            const int count = 20;
            const float spacing = 10f;
            for (int i = 0; i < count; i++)
            {
                float2 a = SwarmFormation.Offset(i, count, spacing, 52f);
                Assert.LessOrEqual(math.length(a), 30f);
                for (int j = 0; j < i; j++)
                    Assert.Greater(math.distance(a, SwarmFormation.Offset(j, count, spacing, 52f)), spacing * 0.55f);
            }
        }

        [Test]
        public void HugeSwarm_StaysInsideTheRadius()
        {
            for (int i = 0; i < 500; i++)
                Assert.LessOrEqual(math.length(SwarmFormation.Offset(i, 500, 10f, 52f)), 52f);
        }
    }
}