using System.Collections;
using System.Collections.Generic;
using System.Linq;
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
            Assert.That(animator.GetCurrentAnimatorStateInfo(1).IsName("Stab"), Is.True);

            TestMatch.Match.World.DealDamage(hunter.Unit, rogue.Unit, 999999f, School.Physical, HunterKit.PiercingArrow);
            yield return new WaitForSeconds(0.3f);
            Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName("Dead"), Is.True);
        }

        [UnityTest]
        public IEnumerator TheLegsStayTogetherInTheAir()
        {
            yield return TestMatch.LoadInCombat();
            TestMatch.Match.Player.enabled = false;
            foreach (Fighter fighter in new[] { TestMatch.Match.Player.Fighter, TestMatch.Rival })
            {
                var animator = fighter.GetComponentInChildren<Animator>();
                // Without a camera on it, the bones do not move.
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                Vector3 Leg(HumanBodyBones thigh, HumanBodyBones foot) => animator.GetBoneTransform(foot).position - animator.GetBoneTransform(thigh).position;
                foreach (Vector2 way in new[] { Vector2.zero, Vector2.up, Vector2.right, Vector2.down })
                {
                    fighter.MoveInput = way;
                    yield return new WaitForSeconds(0.4f);
                    fighter.Jump();
                    yield return new WaitForSeconds(0.2f);
                    float widest = 0f;
                    for (float end = Time.time + 0.25f; Time.time < end;)
                    {
                        yield return null;
                        Assert.That(fighter.Airborne, Is.True);
                        widest = Mathf.Max(widest, Vector3.Angle(Leg(HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftFoot), Leg(HumanBodyBones.RightUpperLeg, HumanBodyBones.RightFoot)));
                    }
                    Assert.That(widest, Is.LessThan(40f), $"{animator.name} {way}");
                    yield return new WaitForSeconds(0.5f);
                }
                fighter.MoveInput = Vector2.zero;
            }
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
            foreach ((string ability, string state) in new[] { (RogueKit.DryKick, "Kick"), (RogueKit.Stab, "Stab"), (RogueKit.BlindKnuckle, "Knuckle"), (RogueKit.FinalBlow, "FinalBlow") })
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

        [UnityTest]
        public IEnumerator EveryAbilityHasItsOwnAnimation()
        {
            yield return TestMatch.LoadInCombat();
            string[] shots =
            {
                HunterKit.SteadyShot, HunterKit.PiercingArrow, HunterKit.PoisonArrow, HunterKit.ThroatShot,
                HunterKit.PrecisionShot, HunterKit.WhistlingArrow, HunterKit.ImpossibleShot
            };
            foreach (Fighter fighter in new[] { TestMatch.Match.Player.Fighter, TestMatch.Rival })
            {
                var animator = fighter.GetComponentInChildren<Animator>();
                var seen = new HashSet<int>();
                foreach (AbilityData ability in GameBalance.Current.Abilities.Where(a => a.ClassId == fighter.Unit.Class.Id))
                {
                    int? state = CharacterModel.StateOf(ability.Id);
                    Assert.That(state, Is.Not.Null, ability.Id);
                    Assert.That(seen.Add(state.Value), Is.True, ability.Id);
                    Assert.That(animator.HasState(0, state.Value) && (shots.Contains(ability.Id) || animator.HasState(1, state.Value)), Is.True, ability.Id);
                }
            }
        }

        [UnityTest]
        public IEnumerator TheStringArmStaysOutOfTheBody()
        {
            yield return TestMatch.LoadInCombat();
            TestMatch.Match.Player.enabled = false;
            Fighter hunter = TestMatch.Match.Player.Fighter, rogue = TestMatch.Rival;
            hunter.Unit.Position = new Vector3(-3f, 0.1f, -14f);
            rogue.Unit.Position = new Vector3(3f, 0.1f, -5f);
            hunter.Unit.Target = rogue.Unit;
            yield return null;
            TestMatch.Match.World.Use(hunter.Unit, hunter.Unit.Ability(HunterKit.SteadyShot));
            yield return new WaitForSeconds(1.2f);

            var animator = hunter.GetComponentInChildren<Animator>();
            Vector3 At(HumanBodyBones bone) => animator.GetBoneTransform(bone).position;
            Vector3 aim = hunter.GetComponentInChildren<Archer>().Bow.forward, right = Vector3.Cross(Vector3.up, aim).normalized;
            Vector3 hand = At(HumanBodyBones.RightHand), elbow = At(HumanBodyBones.RightLowerArm), head = At(HumanBodyBones.Head);
            // Next to the jaw, on the right side, and with the elbow behind the hand.
            Assert.That(Vector3.Dot(hand - head, right), Is.GreaterThan(0.08f));
            Assert.That(Vector3.Dot(elbow - head, right), Is.GreaterThan(0.08f));
            Assert.That(Vector3.Dot(hand - elbow, aim), Is.GreaterThan(0.1f));
            Assert.That(Vector3.Distance(hand, At(HumanBodyBones.LeftLowerArm)), Is.GreaterThan(0.3f));
            // The forearm goes on in the line of the arrow.
            Assert.That(Vector3.Angle(hand - elbow, aim), Is.LessThan(20f));
        }

        [UnityTest]
        public IEnumerator TheArcherBendsLikeAPerson()
        {
            yield return TestMatch.LoadInCombat();
            TestMatch.Match.Player.enabled = false;
            Fighter hunter = TestMatch.Match.Player.Fighter, rogue = TestMatch.Rival;
            hunter.Unit.Position = new Vector3(-3f, 0.1f, -14f);
            rogue.Unit.Position = new Vector3(3f, 0.1f, -5f);
            hunter.Unit.Target = rogue.Unit;
            var animator = hunter.GetComponentInChildren<Animator>();
            int[] joints = Enumerable.Range(0, HumanTrait.MuscleCount)
                .Where(i => new[] { "Arm Down-Up", "Arm Front-Back", "Arm Twist In-Out", "Forearm Stretch", "Forearm Twist In-Out", "Hand Down-Up", "Hand In-Out" }.Any(HumanTrait.MuscleName[i].EndsWith)).ToArray();
            var pose = new HumanPose();
            using var reader = new HumanPoseHandler(animator.avatar, animator.transform);
            yield return null;
            TestMatch.Match.World.Use(hunter.Unit, hunter.Unit.Ability(HunterKit.SteadyShot));
            float start = Time.time;
            while (Time.time - start < 2f)
            {
                yield return new WaitForSeconds(0.1f);
                reader.GetHumanPose(ref pose);
                // 1 is as far as the joint of a person goes.
                foreach (int i in joints) Assert.That(Mathf.Abs(pose.muscles[i]), Is.LessThan(1.1f), $"{HumanTrait.MuscleName[i]} at {Time.time - start:F1} s");
            }
        }

        [UnityTest]
        public IEnumerator TheBowBendsAndItsStringKeepsItsLength()
        {
            yield return TestMatch.LoadInCombat();
            TestMatch.Match.Player.enabled = false;
            Fighter hunter = TestMatch.Match.Player.Fighter, rogue = TestMatch.Rival;
            hunter.Unit.Position = new Vector3(-3f, 0.1f, -14f);
            rogue.Unit.Position = new Vector3(3f, 0.1f, -5f);
            hunter.Unit.Target = rogue.Unit;
            var bowstring = hunter.GetComponentInChildren<Archer>().Bow.GetComponentInChildren<LineRenderer>();
            float Length() => Vector3.Distance(bowstring.GetPosition(0), bowstring.GetPosition(1)) + Vector3.Distance(bowstring.GetPosition(1), bowstring.GetPosition(2));
            yield return null;
            float length = Length(), top = bowstring.GetPosition(0).y;
            TestMatch.Match.World.Use(hunter.Unit, hunter.Unit.Ability(HunterKit.SteadyShot));
            yield return new WaitForSeconds(1.2f);
            Assert.That(Length(), Is.EqualTo(length).Within(0.02f));
            Assert.That(bowstring.GetPosition(0).y, Is.LessThan(top - 0.05f));
            // And it is straight again after the shot, before it pulls for the next one.
            float straightest = 0f, start = Time.time;
            while (Time.time - start < 0.8f)
            {
                yield return null;
                straightest = Mathf.Max(straightest, bowstring.GetPosition(0).y);
            }
            Assert.That(straightest, Is.EqualTo(top).Within(0.02f));
        }

        [UnityTest]
        public IEnumerator TheHandsHoldTheirWeapons()
        {
            yield return TestMatch.LoadInCombat();
            foreach (Fighter fighter in new[] { TestMatch.Match.Player.Fighter, TestMatch.Rival })
            {
                var animator = fighter.GetComponentInChildren<Animator>();
                foreach (HumanBodyBones side in new[] { HumanBodyBones.LeftHand, HumanBodyBones.RightHand })
                {
                    Transform hand = animator.GetBoneTransform(side), weapon = hand.Find("Bow") != null ? hand.Find("Bow") : hand.Find("Dagger");
                    Transform finger = hand.Find(side.ToString().Replace("Hand", "") + "Finger11");
                    Assert.That(finger, Is.Not.Null, $"{animator.name} {side}");
                    // With a finger missing, another one is taken for the thumb and the weapon ends on the back of the hand.
                    int fingers = hand.Cast<Transform>().Count(t => t.name.Contains("Finger") || t.name.Contains("Thumb"));
                    Assert.That(fingers, Is.GreaterThanOrEqualTo(4), $"{animator.name} {side}");
                    if (weapon == null) continue;
                    // Closed: the tip comes back to the palm.
                    Transform last = finger.GetChild(0).GetChild(0);
                    Assert.That(Quaternion.Angle(hand.rotation, last.rotation), Is.GreaterThan(60f), $"{animator.name} {side}");
                    Assert.That(Vector3.Distance(weapon.position, finger.GetChild(0).position), Is.LessThan(0.2f), $"{animator.name} {side}");
                }
            }
        }

        [UnityTest]
        public IEnumerator TheHunterStaysInGuardBetweenShots()
        {
            yield return TestMatch.LoadInCombat();
            TestMatch.Match.Player.enabled = false;
            Fighter hunter = TestMatch.Match.Player.Fighter, rogue = TestMatch.Rival;
            var animator = hunter.GetComponentInChildren<Animator>();
            hunter.Unit.Position = new Vector3(-3f, 0.1f, -14f);
            rogue.Unit.Position = new Vector3(3f, 0.1f, -5f);
            hunter.Unit.Target = rogue.Unit;
            yield return null;
            TestMatch.Match.World.Use(hunter.Unit, hunter.Unit.Ability(HunterKit.SteadyShot));
            yield return new WaitForSeconds(1f);
            for (float end = Time.time + 3f; Time.time < end;)
            {
                Assert.That(animator.GetFloat("Alert"), Is.GreaterThan(0.9f));
                yield return null;
            }
        }
    }
}
