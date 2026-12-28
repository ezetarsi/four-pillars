using System.Collections;
using System.Linq;
using FourPillars.Combat;
using FourPillars.Core;
using FourPillars.Match;
using FourPillars.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace FourPillars.Tests
{
    public sealed class HudTests
    {
        private PlayerController player;
        private CombatUnit unit, rival;
        private CombatWorld world;
        private Transform hud;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            yield return TestMatch.LoadInCombat();
            PracticeSetup match = TestMatch.Match;
            player = match.Player;
            unit = player.Fighter.Unit;
            rival = TestMatch.Rival.Unit;
            world = match.World;
            hud = Object.FindAnyObjectByType<CombatHud>().transform;
            yield return null;
        }

        private bool Shows(string text) => hud.GetComponentsInChildren<Text>().Any(t => t.enabled && t.text.Contains(text));

        private int SlotOf(string id) => unit.Abilities.ToList().FindIndex(a => a.Id == id);

        [UnityTest]
        public IEnumerator TargetFrameFollowsTheTarget()
        {
            GameObject frame = hud.Find("Target").gameObject;
            Assert.That(frame.activeSelf, Is.False);
            unit.Target = rival;
            yield return null;
            Assert.That(frame.activeSelf, Is.True);
            Assert.That(frame.GetComponentsInChildren<Text>().Any(t => t.text.StartsWith(rival.Name)), Is.True);
        }

        [UnityTest]
        public IEnumerator SaysWhyAnAbilityDidNotStart()
        {
            unit.Target = null;
            player.UseSlot(unit.Abilities.ToList().FindIndex(a => a.Target == TargetKind.Enemy));
            yield return null;
            Assert.That(Shows(HudText.Of(CastResult.NoTarget)), Is.True);
        }

        [UnityTest]
        public IEnumerator WithTheBackTurnedNothingComesOutAndItSaysWhy()
        {
            unit.Forward = Vector3.back;
            unit.Target = rival;
            player.UseSlot(SlotOf(HunterKit.PiercingArrow));
            yield return new WaitForSeconds(0.2f);
            Assert.That(Shows(HudText.Of(CastResult.NotInFront)), Is.True);
            Assert.That(world.CooldownLeft(unit, HunterKit.PiercingArrow), Is.Zero);
            Assert.That(rival.Health, Is.EqualTo(rival.MaxHealth));
            Assert.That(Vector3.Angle(unit.Forward, Vector3.back), Is.LessThan(1f));

            // Its attacks also say it, without pressing anything.
            yield return new WaitForSeconds(2f);
            Assert.That(Shows(HudText.Of(CastResult.NotInFront)), Is.True);
        }

        [UnityTest]
        public IEnumerator SlotButtonUsesTheAbility()
        {
            Button[] buttons = hud.GetComponentsInChildren<Button>();
            buttons[SlotOf(HunterKit.Retreat)].onClick.Invoke();
            yield return null;
            Assert.That(world.CooldownLeft(unit, HunterKit.Retreat), Is.GreaterThan(0f));
        }

        [UnityTest]
        public IEnumerator GroundAbilityWaitsForTheClick()
        {
            int trap = SlotOf(HunterKit.FrostTrap);
            player.UseSlot(trap);
            yield return null;
            Assert.That(player.Aiming, Is.EqualTo(unit.Abilities[trap]));
            Assert.That(world.CooldownLeft(unit, HunterKit.FrostTrap), Is.EqualTo(0f));
            player.UseSlot(trap);
            Assert.That(player.Aiming, Is.Null);
        }

        [UnityTest]
        public IEnumerator DamageShowsANumber()
        {
            float dealt = world.DealDamage(unit, rival, 123f, School.Physical, "test", default, trueDamage: true);
            yield return null;
            Assert.That(Shows(dealt.ToString("0")), Is.True);
        }

        [UnityTest]
        public IEnumerator EveryAbilityOfThePlayerHasItsIcon()
        {
            yield return null;
            foreach (AbilityDefinition ability in unit.Abilities) Assert.That(HudStyle.Icons.Find(ability.Id), Is.Not.Null, ability.Id);
        }
    }
}
