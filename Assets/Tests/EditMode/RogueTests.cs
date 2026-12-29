using System.Linq;
using FourPillars.Combat;
using FourPillars.Core;
using FourPillars.Match;
using NUnit.Framework;
using UnityEngine;

namespace FourPillars.Tests
{
    /// <summary>Each Rogue ability and the stealth rules against a Hunter, with the real balance.</summary>
    public sealed class RogueTests
    {
        private const float Step = 0.05f;

        private CombatWorld world;
        private CombatUnit rogue, enemy;
        private bool clear;

        [SetUp]
        public void SetUp()
        {
            clear = true;
            world = new CombatWorld(GameBalance.Current, () => 1f, (from, to) => clear);
            rogue = world.AddUnit("Rogue", RogueKit.ClassId, 1);
            enemy = world.AddUnit("Enemy", HunterKit.ClassId, 2);
            enemy.Position = new Vector3(0f, 0f, 3f);
            enemy.Forward = Vector3.back;
        }

        private void Run(float seconds)
        {
            for (int i = Mathf.RoundToInt(seconds / Step); i > 0; i--) world.Tick(Step);
        }

        private CastResult Use(string id) => world.Use(rogue, rogue.Ability(id), enemy);
        private float Number(string id, string key) => rogue.Number(rogue.Ability(id), key);
        private float Lost => enemy.MaxHealth - enemy.Health;
        private float Expected(string id, float multiplier = 1f) =>
            rogue.Amount(rogue.Ability(id), BalanceKeys.Damage) * multiplier * (1f - enemy.Class.Values.GetFraction(BalanceKeys.Armor));
        private static void AreClose(float actual, float expected) => Assert.That(actual, Is.EqualTo(expected).Within(0.5f));

        [Test]
        public void HasEveryBaseAbilityOfTheBalance() => Assert.That(rogue.Abilities.Select(a => a.Id),
            Is.EquivalentTo(GameBalance.Current.Abilities.Where(a => a.ClassId == RogueKit.ClassId && a.IsBase).Select(a => a.Id)));

        [Test]
        public void StabGivesAPointAndMoreFromStealth()
        {
            Use(RogueKit.Stab);
            AreClose(Lost, Expected(RogueKit.Stab));
            Assert.That(rogue.ComboPoints, Is.EqualTo(1));
        }

        [Test]
        public void StabFromStealthHitsHarderAndReveals()
        {
            Assert.That(Use(RogueKit.Stealth), Is.EqualTo(CastResult.Started));
            Assert.That(Use(RogueKit.Stab), Is.EqualTo(CastResult.Started));
            AreClose(Lost, Expected(RogueKit.Stab, 1f + RogueKit.StabStealthBonus));
            Assert.That(rogue.ComboPoints, Is.EqualTo(3));
            Assert.That(rogue.IsStealthed, Is.False);
        }

        [Test]
        public void ComboPointsStopAtFive()
        {
            world.AddComboPoints(rogue, 9);
            Assert.That(rogue.ComboPoints, Is.EqualTo(5));
        }

        [Test]
        public void FinalBlowSpendsThePoints()
        {
            Assert.That(Use(RogueKit.FinalBlow), Is.EqualTo(CastResult.NotAllowed));
            world.AddComboPoints(rogue, 4);
            Use(RogueKit.FinalBlow);
            AreClose(Lost, Expected(RogueKit.FinalBlow, 4f));
            Assert.That(rogue.ComboPoints, Is.Zero);
        }

        [Test]
        public void LaceratingCutBleedsForItsPoints()
        {
            world.AddComboPoints(rogue, 5);
            Use(RogueKit.LaceratingCut);
            Assert.That(rogue.ComboPoints, Is.Zero);
            Assert.That(world.Dispel(enemy, DispelType.Bleed), Is.Zero);
            Run(Number(RogueKit.LaceratingCut, BalanceKeys.Duration));
            AreClose(Lost, Expected(RogueKit.LaceratingCut, 5f));
        }

        [Test]
        public void BlindKnuckleStuns()
        {
            Use(RogueKit.BlindKnuckle);
            Assert.That(enemy.CanAct, Is.False);
            Run(Number(RogueKit.BlindKnuckle, BalanceKeys.Duration));
            Assert.That(enemy.CanAct, Is.True);
        }

        [Test]
        public void DryKickInterrupts()
        {
            world.Use(enemy, enemy.Ability(HunterKit.SteadyShot), rogue);
            Use(RogueKit.DryKick);
            Assert.That(enemy.Cast, Is.Null);
            Assert.That(world.SchoolLockLeft(enemy, School.Physical), Is.GreaterThan(0f));
        }

        [Test]
        public void CurtainGoesBehindTheTargetAndKeepsStealth()
        {
            enemy.Position = new Vector3(0f, 0f, 20f);
            // It does not need to look at it.
            rogue.Forward = Vector3.back;
            Use(RogueKit.Stealth);
            Assert.That(Use(RogueKit.BehindTheCurtain), Is.EqualTo(CastResult.Started));
            Assert.That(rogue.Position.z, Is.EqualTo(20f + RogueKit.BehindDistance).Within(0.01f));
            Assert.That(CombatWorld.IsInFront(rogue, enemy.Position), Is.True);
            Assert.That(CombatWorld.IsInFront(enemy, rogue.Position), Is.False);
            Assert.That(rogue.IsStealthed, Is.True);
        }

        [Test]
        public void StealthNeedsToBeOutOfCombat()
        {
            Use(RogueKit.Stab);
            Assert.That(Use(RogueKit.Stealth), Is.EqualTo(CastResult.NotAllowed));
            Run(CombatRules.LeaveCombatSeconds);
            Assert.That(Use(RogueKit.Stealth), Is.EqualTo(CastResult.Started));
            AreClose(world.MoveSpeed(rogue), rogue.BaseSpeed * CombatRules.StealthSpeed);
        }

        [Test]
        public void StealthIsOnlySeenUpCloseAndInFront()
        {
            enemy.Target = rogue;
            rogue.Position = new Vector3(0f, 0f, -3f);
            Use(RogueKit.Stealth);
            Assert.That(CombatWorld.CanSee(enemy, rogue), Is.False);
            Assert.That(world.Use(enemy, enemy.Ability(HunterKit.PiercingArrow), rogue), Is.EqualTo(CastResult.NoTarget));
            Run(Step);
            Assert.That(enemy.Target, Is.Null);

            rogue.Position = Vector3.zero;
            Assert.That(CombatWorld.CanSee(enemy, rogue), Is.True);
            enemy.Forward = Vector3.forward;
            Assert.That(CombatWorld.CanSee(enemy, rogue), Is.False);
        }

        [Test]
        public void MarkedUnitIsSeenInStealth()
        {
            rogue.Position = new Vector3(0f, 0f, -20f);
            Use(RogueKit.Stealth);
            world.ApplyEffect(enemy, rogue, new Effect("mark", 4f) { Harmful = true, Marks = true });
            Assert.That(CombatWorld.CanSee(enemy, rogue), Is.True);
        }

        [Test]
        public void DamageEndsStealth()
        {
            Use(RogueKit.Stealth);
            world.DealDamage(enemy, rogue, 10f, School.Physical, "test");
            Assert.That(rogue.IsStealthed, Is.False);
        }

        [Test]
        public void ActOfAbsenceWorksInCombatFreesRootsAndHoldsAgainstDamage()
        {
            world.ApplyEffect(enemy, rogue, new Effect("root", 4f) { Harmful = true, Control = ControlCategory.Root });
            Assert.That(Use(RogueKit.ActOfAbsence), Is.EqualTo(CastResult.Started));
            Assert.That(rogue.CanMove, Is.True);
            world.DealDamage(enemy, rogue, 10f, School.Physical, "test");
            Assert.That(rogue.IsStealthed, Is.True);
            Run(Number(RogueKit.ActOfAbsence, BalanceKeys.Duration));
            world.DealDamage(enemy, rogue, 10f, School.Physical, "test");
            Assert.That(rogue.IsStealthed, Is.False);
        }

        [Test]
        public void MistCloakCleansMagicAndStopsSpells()
        {
            world.ApplyEffect(enemy, rogue, new Effect("magic", 9f) { Harmful = true, DispelType = DispelType.Magic, School = School.Frost });
            Use(RogueKit.MistCloak);
            Assert.That(rogue.Has("magic"), Is.False);
            AreClose(world.DealDamage(enemy, rogue, 100f, School.Nature, "test"), 0f);
            Assert.That(world.DealDamage(enemy, rogue, 100f, School.Physical, "test"), Is.GreaterThan(0f));
        }

        [Test]
        public void SprintSpeedsUp()
        {
            Use(RogueKit.Sprint);
            AreClose(world.MoveSpeed(rogue), rogue.BaseSpeed * (1f + RogueKit.SprintSpeed));
        }

        [Test]
        public void StealthedUnitDoesNotAutoAttack()
        {
            rogue.Target = enemy;
            Use(RogueKit.Stealth);
            Run(3f);
            AreClose(Lost, 0f);
        }
    }
}
