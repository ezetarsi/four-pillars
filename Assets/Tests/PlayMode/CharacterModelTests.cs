using System.Collections;
using FourPillars.Combat;
using FourPillars.Core;
using FourPillars.Match;
using FourPillars.Presentation;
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
            Assert.That(animator.GetCurrentAnimatorStateInfo(1).IsName("Thrust"), Is.True);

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

        [UnityTest]
        public IEnumerator TheHunterAimsAtTheTargetAndTheArrowReachesIt()
        {
            yield return TestMatch.LoadInCombat();
            TestMatch.Match.Player.enabled = false;
            Fighter hunter = TestMatch.Match.Player.Fighter, rogue = TestMatch.Rival;
            hunter.Unit.Position = new Vector3(-3f, 0.1f, -14f);
            rogue.Unit.Position = new Vector3(3f, 0.1f, -5f);
            hunter.Unit.Target = rogue.Unit;
            yield return null;
            Assert.That(TestMatch.Match.World.Use(hunter.Unit, hunter.Unit.Ability(HunterKit.SteadyShot)), Is.EqualTo(CastResult.Started));

            ArrowFlight arrow = null;
            for (float end = Time.time + 3f; arrow == null && Time.time < end;)
            {
                yield return null;
                arrow = Object.FindAnyObjectByType<ArrowFlight>();
            }
            Assert.That(arrow, Is.Not.Null);
            Transform bow = hunter.GetComponentInChildren<Archer>().Bow;
            Assert.That(Vector3.Angle(bow.forward, ArrowFlight.Chest(rogue.Unit) - bow.position), Is.LessThan(12f));

            float nearest = float.MaxValue;
            while (arrow != null)
            {
                nearest = Mathf.Min(nearest, Vector3.Distance(arrow.transform.position, ArrowFlight.Chest(rogue.Unit)));
                yield return null;
            }
            Assert.That(nearest, Is.LessThan(0.1f));
        }

        [UnityTest]
        public IEnumerator EachStrikeOfTheRogueHasItsMove()
        {
            yield return TestMatch.LoadInCombat();
            Fighter hunter = TestMatch.Match.Player.Fighter, rogue = TestMatch.Rival;
            var animator = rogue.GetComponentInChildren<Animator>();
            foreach ((string ability, string state) in new[] { (RogueKit.DryKick, "Kick"), (RogueKit.Stab, "Thrust"), (RogueKit.BlindKnuckle, "Punch"), (RogueKit.FinalBlow, "Heavy") })
            {
                hunter.Unit.Position = rogue.Unit.Position + Vector3.back * 2f;
                rogue.Unit.Target = hunter.Unit;
                yield return null;
                Assert.That(TestMatch.Match.World.Use(rogue.Unit, rogue.Unit.Ability(ability)), Is.EqualTo(CastResult.Started), ability);
                yield return new WaitForSeconds(0.2f);
                Assert.That(animator.GetCurrentAnimatorStateInfo(1).IsName(state), Is.True, ability);
                yield return new WaitForSeconds(1.5f);
            }
        }
    }
}
