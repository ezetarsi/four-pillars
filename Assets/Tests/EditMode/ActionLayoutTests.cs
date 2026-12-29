using System.Linq;
using FourPillars.Combat;
using FourPillars.Match;
using NUnit.Framework;

namespace FourPillars.Tests
{
    public sealed class ActionLayoutTests
    {
        private string prefix;
        private CombatUnit unit;

        [SetUp]
        public void SetUp()
        {
            prefix = PlayerBuilds.KeyPrefix;
            PlayerBuilds.KeyPrefix = "test-builds";
            ActionLayout.Clear(RogueKit.ClassId);
            unit = new CombatWorld(GameBalance.Current, () => 1f, (from, to) => true).AddUnit("Rogue", RogueKit.ClassId, 1);
        }

        [TearDown]
        public void TearDown()
        {
            ActionLayout.Clear(RogueKit.ClassId);
            PlayerBuilds.KeyPrefix = prefix;
        }

        [Test]
        public void StartsInTheOrderOfTheClass()
        {
            var bar = new ActionLayout(unit);
            Assert.That(Enumerable.Range(0, ActionLayout.SlotCount).Select(bar.At).Where(a => a != null), Is.EqualTo(unit.Abilities.Take(ActionLayout.SlotCount)));
        }

        [Test]
        public void MovingOneIsRememberedAndTheRestStaysInItsPlace()
        {
            var bar = new ActionLayout(unit);
            AbilityDefinition first = bar.At(0), third = bar.At(2), fourth = bar.At(3);
            Assert.That(bar.Take(0), Is.EqualTo(first));
            Assert.That(bar.Put(2, first), Is.EqualTo(third));
            foreach (ActionLayout one in new[] { bar, new ActionLayout(unit) })
            {
                Assert.That(one.At(0), Is.Null);
                Assert.That(one.At(2), Is.EqualTo(first));
                Assert.That(one.At(3), Is.EqualTo(fourth));
                Assert.That(Enumerable.Range(0, ActionLayout.SlotCount).Select(one.At), Has.No.Member(third));
            }
            bar.Reset();
            Assert.That(new ActionLayout(unit).At(0), Is.EqualTo(first));
        }

        [Test]
        public void TheSameOneCanBeInTwoSlots()
        {
            var bar = new ActionLayout(unit);
            AbilityDefinition first = bar.At(0);
            bar.Put(5, first);
            Assert.That(bar.At(0), Is.EqualTo(first));
            Assert.That(bar.At(5), Is.EqualTo(first));
        }
    }
}
