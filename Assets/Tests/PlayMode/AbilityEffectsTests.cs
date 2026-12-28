using System.Collections;
using System.Linq;
using FourPillars.Combat;
using FourPillars.Core;
using FourPillars.Match;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace FourPillars.Tests
{
    public sealed class AbilityEffectsTests
    {
        [UnityTest]
        public IEnumerator AStatusFollowsItsTargetUntilItEnds()
        {
            yield return TestMatch.LoadInCombat();
            Fighter hunter = TestMatch.Match.Player.Fighter, rogue = TestMatch.Rival;
            CombatWorld world = TestMatch.Match.World;
            hunter.Unit.Position = rogue.Unit.Position + Vector3.back * 10f;
            hunter.Unit.Target = rogue.Unit;
            yield return null;
            Assert.That(world.Use(hunter.Unit, hunter.Unit.Ability(HunterKit.PoisonArrow), rogue.Unit), Is.EqualTo(CastResult.Started));
            yield return new WaitForSeconds(0.5f);
            rogue.Unit.Position += Vector3.right * 3f;
            yield return null;
            yield return null;
            GameObject status = GameObject.Find(HunterKit.PoisonArrow + " Status");
            Assert.That(status, Is.Not.Null);
            Assert.That(Vector3.Distance(status.transform.position, rogue.Unit.Position), Is.LessThan(0.2f));

            // Nobody says that a new round takes the effects away.
            world.Restart();
            yield return new WaitForSeconds(0.6f);
            Assert.That(GameObject.Find(HunterKit.PoisonArrow + " Status"), Is.Null);
        }

        [UnityTest]
        public IEnumerator TheEffectsOfAHiddenEnemyDoNotGiveItAway()
        {
            yield return TestMatch.LoadInCombat();
            CombatUnit hunter = TestMatch.Match.Player.Fighter.Unit, rogue = TestMatch.Rival.Unit;
            Assert.That(TestMatch.Match.World.Use(rogue, rogue.Ability(RogueKit.Stealth)), Is.EqualTo(CastResult.Started));
            yield return new WaitForSeconds(0.2f);
            Assert.That(CombatWorld.CanSee(hunter, rogue), Is.False);
            GameObject status = GameObject.Find(RogueKit.Stealth + " Status");
            Assert.That(status, Is.Not.Null);
            Assert.That(status.GetComponentsInChildren<Renderer>().All(part => part.forceRenderingOff), Is.True);
        }

        [UnityTest]
        public IEnumerator ATrapShowsItsAreaOnceWhileItIsOnTheGround()
        {
            yield return TestMatch.LoadInCombat();
            CombatUnit hunter = TestMatch.Match.Player.Fighter.Unit;
            Vector3 point = hunter.Position + Vector3.forward * 5f;
            Assert.That(TestMatch.Match.World.Use(hunter, hunter.Ability(HunterKit.FrostTrap), null, point), Is.EqualTo(CastResult.Started));
            yield return new WaitForSeconds(0.5f);
            GameObject[] areas = Object.FindObjectsByType<Transform>().Select(t => t.gameObject).Where(o => o.name == HunterKit.FrostTrap + " Travel").ToArray();
            Assert.That(areas, Has.Length.EqualTo(1));
            Assert.That(Vector3.Distance(areas[0].transform.position, point), Is.LessThan(0.2f));
            TestMatch.Match.World.Restart();
            yield return new WaitForSeconds(0.6f);
            Assert.That(areas[0] == null, Is.True);
        }
    }
}
