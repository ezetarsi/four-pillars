using System.Collections.Generic;
using System.Linq;
using FourPillars.Combat;
using FourPillars.Core;
using FourPillars.Match;
using NUnit.Framework;
using UnityEngine;

namespace FourPillars.Tests
{
    /// <summary>Each Hunter ability against a Rogue, with the real balance.</summary>
    public sealed class HunterTests
    {
        private const float Step = 0.05f;

        private CombatWorld world;
        private CombatUnit hunter, hound, enemy;

        [SetUp]
        public void SetUp()
        {
            world = new CombatWorld(GameBalance.Current, () => 1f, (from, to) => true);
            hunter = world.AddUnit("Hunter", HunterKit.ClassId, 1);
            hound = world.SummonOf(hunter);
            enemy = world.AddUnit("Enemy", "picaro", 2);
            enemy.Position = new Vector3(0f, 0f, 20f);
            enemy.Forward = Vector3.back;
        }

        private void Run(float seconds)
        {
            for (int i = Mathf.RoundToInt(seconds / Step); i > 0; i--) world.Tick(Step);
        }

        private CastResult Use(string id, Vector3 point = default) => world.Use(hunter, hunter.Ability(id), enemy, point);
        private float Number(string id, string key) => hunter.Number(hunter.Ability(id), key);
        private float Lost => enemy.MaxHealth - enemy.Health;
        private float Expected(string id, School school = School.Physical, float bonus = 0f) =>
            hunter.Amount(hunter.Ability(id), BalanceKeys.Damage) * (1f + bonus) *
            (1f - enemy.Class.Values.GetFraction(school == School.Physical ? BalanceKeys.Armor : BalanceKeys.Resistance));
        private static void AreClose(float actual, float expected) => Assert.That(actual, Is.EqualTo(expected).Within(0.5f));

        [Test]
        public void HasEveryBaseAbilityOfTheBalance() => Assert.That(hunter.Abilities.Select(a => a.Id),
            Is.EquivalentTo(GameBalance.Current.Abilities.Where(a => a.ClassId == HunterKit.ClassId && a.IsBase).Select(a => a.Id)));

        [Test]
        public void SteadyShotWorksWhileMovingAndGivesFocus()
        {
            world.AddResource(hunter, -60f);
            hunter.IsMoving = true;
            Assert.That(Use(HunterKit.SteadyShot), Is.EqualTo(CastResult.Started));
            Run(1.45f);
            AreClose(Lost, Expected(HunterKit.SteadyShot));
            AreClose(hunter.Resource, 40f + HunterKit.SteadyShotFocus + 1.45f * hunter.ResourceRegen);
        }

        [Test]
        public void PiercingArrowHits()
        {
            Use(HunterKit.PiercingArrow);
            AreClose(Lost, Expected(HunterKit.PiercingArrow));
        }

        [Test]
        public void PoisonArrowIsADispellablePoison()
        {
            Use(HunterKit.PoisonArrow);
            Assert.That(enemy.Effects.Single().DispelType, Is.EqualTo(DispelType.Poison));
            Run(Number(HunterKit.PoisonArrow, BalanceKeys.Duration));
            AreClose(Lost, Expected(HunterKit.PoisonArrow, School.Nature));
        }

        [Test]
        public void AttackOrderSendsTheHound()
        {
            Assert.That(Use(HunterKit.AttackOrder), Is.EqualTo(CastResult.Started));
            AreClose(Lost, Expected(HunterKit.AttackOrder));
            Assert.That(Vector3.Distance(hound.Position, enemy.Position), Is.LessThan(2f));
            AreClose(world.MoveSpeed(enemy), enemy.BaseSpeed * (1f - HunterKit.AttackOrderSlow));
            Assert.That(enemy.Effects.Single().Marks, Is.True);
        }

        [Test]
        public void AttackOrderNeedsALivingHound()
        {
            world.DealDamage(enemy, hound, 99999f, School.Physical, "test");
            Run(Step);
            Assert.That(hound.IsDead, Is.True);
            Assert.That(Use(HunterKit.AttackOrder), Is.EqualTo(CastResult.NotAllowed));
        }

        [Test]
        public void ThroatShotInterrupts()
        {
            CombatUnit other = world.AddUnit("Other", HunterKit.ClassId, 2);
            world.Use(other, other.Ability(HunterKit.SteadyShot), hunter);
            world.Use(hunter, hunter.Ability(HunterKit.ThroatShot), other);
            Assert.That(other.Cast, Is.Null);
            AreClose(world.SchoolLockLeft(other, School.Physical), Number(HunterKit.ThroatShot, BalanceKeys.Duration));
        }

        [Test]
        public void FrostTrapArmsAndCatchesOnlyTheFirstEnemy()
        {
            enemy.Position = new Vector3(0f, 0f, 10f);
            Assert.That(Use(HunterKit.FrostTrap, enemy.Position), Is.EqualTo(CastResult.Started));
            Run(HunterKit.FrostTrapArmTime - Step);
            Assert.That(enemy.CanAct, Is.True);
            Run(Step);
            Assert.That(enemy.Has(ControlCategory.Incapacitate), Is.True);
            Assert.That(world.Zones, Is.Empty);
        }

        [Test]
        public void FrostTrapExpiresAndHasARange()
        {
            Assert.That(Use(HunterKit.FrostTrap, new Vector3(0f, 0f, 21f)), Is.EqualTo(CastResult.OutOfRange));
            Use(HunterKit.FrostTrap, new Vector3(5f, 0f, 0f));
            Run(HunterKit.FrostTrapLife);
            Assert.That(world.Zones, Is.Empty);
        }

        [Test]
        public void RetreatLeapsBackUnlessRooted()
        {
            Assert.That(Use(HunterKit.Retreat), Is.EqualTo(CastResult.Started));
            Assert.That(hunter.PendingLeap.Value.Displacement, Is.EqualTo(Vector3.back * HunterKit.RetreatDistance));
            Run(20f);
            world.ApplyEffect(enemy, hunter, new Effect("root", 4f) { Harmful = true, Control = ControlCategory.Root });
            Assert.That(Use(HunterKit.Retreat), Is.EqualTo(CastResult.Rooted));
        }

        [Test]
        public void HuntingNetRoots()
        {
            Use(HunterKit.HuntingNet);
            Assert.That((enemy.CanAct, enemy.CanMove), Is.EqualTo((true, false)));
        }

        [Test]
        public void SurvivalInstinctHealsAndProtects()
        {
            world.DealDamage(enemy, hunter, 5000f, School.Physical, "test", trueDamage: true);
            float before = hunter.Health;
            Use(HunterKit.SurvivalInstinct);
            AreClose(world.DealDamage(enemy, hunter, 1000f, School.Physical, "test", trueDamage: true), 1000f * (1f - HunterKit.InstinctReduction));
            Run(Number(HunterKit.SurvivalInstinct, BalanceKeys.Duration));
            AreClose(hunter.Health, before - 700f + hunter.MaxHealth * HunterKit.InstinctHealing);
        }

        [Test]
        public void HawkEyeAddsRangeAndDamage()
        {
            enemy.Position = new Vector3(0f, 0f, 39f);
            Assert.That(Use(HunterKit.PiercingArrow), Is.EqualTo(CastResult.OutOfRange));
            Use(HunterKit.HawkEye);
            Assert.That(Use(HunterKit.PiercingArrow), Is.EqualTo(CastResult.Started));
            AreClose(Lost, Expected(HunterKit.PiercingArrow, bonus: HunterKit.HawkEyeDamage));
        }

        [Test]
        public void HoundAttacksAndDiesWithItsOwner()
        {
            AreClose(hound.MaxHealth, hunter.MaxHealth * CombatRules.SummonHealth);
            hound.Position = enemy.Position + Vector3.back;
            hound.Target = enemy;
            Run(Step);
            AreClose(Lost, hound.AttackDamage * (1f - enemy.Class.Values.GetFraction(BalanceKeys.Armor)));
            world.DealDamage(enemy, hunter, 99999f, School.Physical, "test");
            Run(Step);
            Assert.That((hunter.IsDead, hound.IsDead), Is.EqualTo((true, true)));
        }
    }
}
