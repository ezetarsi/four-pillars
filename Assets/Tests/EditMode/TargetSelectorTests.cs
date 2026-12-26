using FourPillars.Combat;
using FourPillars.Match;
using NUnit.Framework;
using UnityEngine;

namespace FourPillars.Tests
{
    public sealed class TargetSelectorTests
    {
        [Test]
        public void GoesThroughEnemiesFromNearestAndBack()
        {
            var world = new CombatWorld(GameBalance.Current, () => 1f, (from, to) => true);
            CombatUnit me = world.AddUnit("Me", "cazador", 1);
            CombatUnit friend = world.AddUnit("Friend", "cazador", 1);
            CombatUnit far = world.AddUnit("Far", "picaro", 2);
            CombatUnit near = world.AddUnit("Near", "picaro", 2);
            friend.Position = Vector3.right;
            far.Position = Vector3.right * 9f;
            near.Position = Vector3.right * 3f;

            foreach (CombatUnit expected in new[] { near, far, near })
                Assert.That(me.Target = TargetSelector.Next(me, world.Units), Is.SameAs(expected));
            Assert.That(TargetSelector.Next(me, world.Units, backwards: true), Is.SameAs(far));
            Assert.That(TargetSelector.Next(me, new[] { me, friend }), Is.Null);
        }
    }
}
