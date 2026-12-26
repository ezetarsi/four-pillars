using System.Collections;
using FourPillars.Combat;
using FourPillars.Core;
using FourPillars.Match;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace FourPillars.Tests
{
    public sealed class CharacterModelTests
    {
        [UnityTest]
        public IEnumerator EachClassShowsItsModelAndFallsWhenItDies()
        {
            yield return TestMatch.LoadInCombat();
            Fighter hunter = TestMatch.Match.Player.Fighter, rogue = TestMatch.Rival;
            var animator = rogue.GetComponentInChildren<Animator>();
            Assert.That(hunter.GetComponentInChildren<Animator>().name, Does.StartWith("Wargen"));
            Assert.That(animator.name, Does.StartWith("Undead"));

            rogue.Unit.Target = hunter.Unit;
            hunter.Unit.Position = rogue.Unit.Position + Vector3.back * 2f;
            yield return null;
            TestMatch.Match.World.Use(rogue.Unit, rogue.Unit.Ability(RogueKit.Stab));
            yield return new WaitForSeconds(0.2f);
            Assert.That(animator.GetCurrentAnimatorStateInfo(1).IsName("Slash"), Is.True);

            TestMatch.Match.World.DealDamage(hunter.Unit, rogue.Unit, 999999f, School.Physical, HunterKit.PiercingArrow);
            yield return new WaitForSeconds(0.3f);
            Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName("Dead"), Is.True);
        }
    }
}
