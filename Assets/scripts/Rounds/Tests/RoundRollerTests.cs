using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace THPerfection.Rounds.Tests
{
    public sealed class RoundRollerTests
    {
        readonly List<Object> _created = new();

        [TearDown]
        public void TearDown()
        {
            foreach (Object o in _created)
                Object.DestroyImmediate(o);
            _created.Clear();
        }

        OmenDefinition Omen(OmenType type)
        {
            var omen = ScriptableObject.CreateInstance<OmenDefinition>();
            omen.Type = type;
            _created.Add(omen);
            return omen;
        }

        RoundEventDefinition Event(string id, float baseWeight = 1f, params (OmenType omen, float mul)[] weights)
        {
            var evt = ScriptableObject.CreateInstance<RoundEventDefinition>();
            evt.EventId = id;
            evt.BaseWeight = baseWeight;
            foreach (var w in weights)
                evt.OmenWeights.Add(new OmenWeight { Omen = w.omen, Multiplier = w.mul });
            _created.Add(evt);
            return evt;
        }

        List<OmenDefinition> Pool() => new()
        {
            Omen(OmenType.FlickeringLights), Omen(OmenType.Overtime), Omen(OmenType.MemoFromAbove),
            Omen(OmenType.QuietFloor), Omen(OmenType.Restructuring),
        };

        [Test]
        public void DrawOmens_ReturnsThreeDistinct()
        {
            List<OmenDefinition> pool = Pool();
            for (uint seed = 1; seed < 50; seed++)
            {
                List<OmenDefinition> drawn = RoundRoller.DrawOmens(pool, seed);
                Assert.AreEqual(3, drawn.Count);
                Assert.AreEqual(3, new HashSet<OmenDefinition>(drawn).Count);
            }
        }

        [Test]
        public void DrawOmens_IsDeterministicForSeed()
        {
            List<OmenDefinition> pool = Pool();
            CollectionAssert.AreEqual(RoundRoller.DrawOmens(pool, 77), RoundRoller.DrawOmens(pool, 77));
        }

        [Test]
        public void EventWeight_UsesEventMultiplierForEachKeptOmen()
        {
            var kept = new List<OmenDefinition> { Omen(OmenType.FlickeringLights), Omen(OmenType.Overtime) };
            RoundEventDefinition horde = Event("horde", 2f,
                (OmenType.FlickeringLights, 2f), (OmenType.Overtime, 1.5f), (OmenType.QuietFloor, 0f));
            RoundEventDefinition unrelated = Event("unrelated", 1f, (OmenType.ColdCoffee, 5f));

            Assert.AreEqual(6f, RoundRoller.EventWeight(horde, kept), 1e-4f);
            Assert.AreEqual(1f, RoundRoller.EventWeight(unrelated, kept), 1e-4f);
        }

        [Test]
        public void EventWeight_ZeroWhenRequiredOmenNotKept()
        {
            RoundEventDefinition evt = Event("locked");
            evt.RequiresAnyOmen.Add(OmenType.MemoFromAbove);

            Assert.AreEqual(0f, RoundRoller.EventWeight(evt,
                new List<OmenDefinition> { Omen(OmenType.Overtime), Omen(OmenType.QuietFloor) }));
            Assert.Greater(RoundRoller.EventWeight(evt,
                new List<OmenDefinition> { Omen(OmenType.MemoFromAbove), Omen(OmenType.QuietFloor) }), 0f);
        }

        [Test]
        public void RollEvents_ZeroMultiplierNeverRolls()
        {
            var kept = new List<OmenDefinition> { Omen(OmenType.QuietFloor), Omen(OmenType.Overtime) };
            var table = new List<RoundEventDefinition>
            {
                Event("swarm", 100f, (OmenType.QuietFloor, 0f)),
                Event("boon"),
                Event("wing"),
            };

            for (uint seed = 1; seed < 50; seed++)
            {
                List<RoundEventDefinition> rolled = RoundRoller.RollEvents(table, kept, 2, seed);
                Assert.AreEqual(2, rolled.Count);
                Assert.IsFalse(rolled.Exists(e => e.Id == "swarm"));
                Assert.AreNotEqual(rolled[0], rolled[1]);
            }
        }
    }
}
