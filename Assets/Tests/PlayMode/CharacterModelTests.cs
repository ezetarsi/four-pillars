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

        [UnityTest]
        public IEnumerator JumpsLandsAndStepsToTurn()
        {
            yield return TestMatch.LoadInCombat();
            TestMatch.Match.Player.enabled = false;
            foreach (Fighter fighter in new[] { TestMatch.Match.Player.Fighter, TestMatch.Rival })
            {
                var animator = fighter.GetComponentInChildren<Animator>();
                bool Shows(string state) => animator.GetCurrentAnimatorStateInfo(0).IsName(state);
                yield return new WaitForSeconds(0.3f);
                fighter.Jump();
                yield return new WaitForSeconds(0.3f);
                Assert.That(Shows("Jump"), Is.True);
                yield return new WaitForSeconds(0.55f);
                Assert.That(Shows("Land"), Is.True);
                yield return new WaitForSeconds(0.7f);
                Assert.That(Shows("Move"), Is.True);

                fighter.MoveInput = Vector2.up;
                yield return new WaitForSeconds(0.2f);
                fighter.Jump();
                yield return new WaitForSeconds(0.3f);
                Assert.That(Shows("JumpRun"), Is.True);
                yield return new WaitForSeconds(0.65f);
                Assert.That(Shows("Move"), Is.True);
                fighter.MoveInput = Vector2.zero;
                yield return new WaitForSeconds(0.2f);

                foreach (int way in new[] { 1, -1 })
                {
                    for (float end = Time.time + 0.5f; Time.time < end;)
                    {
                        fighter.Yaw += way * 180f * Time.deltaTime;
                        yield return null;
                    }
                    Assert.That(Shows(way > 0 ? "TurnRight" : "TurnLeft"), Is.True);
                }
                yield return new WaitForSeconds(0.7f);
                Assert.That(Shows("Move"), Is.True);
            }
        }
    }
}
