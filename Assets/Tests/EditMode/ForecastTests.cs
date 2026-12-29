using System.Collections.Generic;
using System.Linq;
using FourPillars.Combat;
using FourPillars.Core;
using FourPillars.Match;
using NUnit.Framework;
using UnityEngine;

namespace FourPillars.Tests
{
    /// <summary>What a description promises is what the ability does.</summary>
    public sealed class ForecastTests
    {
        private const float Step = 0.05f, Longest = 16f;

        private CombatWorld world;
        private CombatUnit caster, enemy;

        private static IEnumerable<TestCaseData> DamageAbilities()
        {
            foreach (string classId in new[] { HunterKit.ClassId, RogueKit.ClassId })
            {
                foreach (AbilityData ability in GameBalance.Current.Abilities.Where(a => a.ClassId == classId && new AbilityDefinition(a).HasDamage))
                    yield return new TestCaseData(classId, ability.Id).SetName($"PromisesTheDamageItDoes({ability.Id})");
            }
        }

        private void Begin(string classId, float roll = 1f)
        {
            world = new CombatWorld(GameBalance.Current, () => roll, (from, to) => true);
            caster = world.AddUnit("Caster", classId, 1);
            enemy = world.AddDummy("Dummy", RogueKit.ClassId, 2);
            enemy.Position = new Vector3(0f, 0f, classId == HunterKit.ClassId ? 14f : 3f);
            enemy.Forward = Vector3.back;
        }

        [TestCaseSource(nameof(DamageAbilities))]
        public void PromisesTheDamageItDoes(string classId, string id)
        {
            Begin(classId);
            if (!GameBalance.Current.Ability(classId, id).IsBase)
                world.ForceBuild(caster, new TalentBuild(new ClassTalents(GameBalance.Current, classId)).With(id, 1));
            if (id == RogueKit.SilentNoose) enemy.Forward = Vector3.forward;
            // Two different bonuses, one on each side.
            world.ApplyEffect(caster, caster, new Effect("test-bonus", 60f) { DamageBonus = 0.2f });
            world.ApplyEffect(caster, enemy, new Effect("test-shield", 60f) { DamageReduction = 0.1f });
            world.AddComboPoints(caster, CombatRules.MaxComboPoints);
            AbilityDefinition ability = caster.Ability(id);
            Assert.That(world.TryForecast(caster, ability, enemy, out DamageForecast forecast), Is.True);
            int points = ability.PerComboPoint ? CombatRules.MaxComboPoints : 1;

            float done = 0f;
            world.Happened += e =>
            {
                if (e.Type == CombatEventType.Damage && e.Target == enemy && Effect.KeyOf(e.Id) == id) done += e.Amount;
            };
            Assert.That(world.Use(caster, ability, enemy, enemy.Position), Is.EqualTo(CastResult.Started));
            for (float time = 0f; time < Longest; time += Step)
            {
                // Some only answer to a blow.
                if (id == RogueKit.Riposte && time < Step) world.DealDamage(enemy, caster, 10f, School.Physical, CombatRules.AutoAttackId);
                world.Tick(Step);
            }
            Assert.That(done, Is.EqualTo(forecast.Done * points).Within(1f + forecast.Done * points * 0.01f));
        }

        [Test]
        public void ACriticalOneToo()
        {
            Begin(RogueKit.ClassId, roll: 0f);
            AbilityDefinition stab = caster.Ability(RogueKit.Stab);
            world.TryForecast(caster, stab, enemy, out DamageForecast forecast);
            float health = enemy.Health;
            world.Use(caster, stab, enemy);
            Assert.That(health - enemy.Health, Is.EqualTo(forecast.Critical).Within(0.5f));
            Assert.That(forecast.Critical, Is.GreaterThan(forecast.Done));
        }

        [Test]
        public void WithoutATargetItLeavesTheDefensesOut()
        {
            Begin(RogueKit.ClassId);
            AbilityDefinition stab = caster.Ability(RogueKit.Stab);
            world.TryForecast(caster, stab, null, out DamageForecast alone);
            world.TryForecast(caster, stab, enemy, out DamageForecast aimed);
            Assert.That(alone.HasTarget, Is.False);
            Assert.That(alone.Done, Is.EqualTo(alone.Base).Within(0.01f));
            Assert.That(alone.Base, Is.EqualTo(alone.Flat + alone.Coefficient * alone.Power).Within(0.01f));
            Assert.That(aimed.Done, Is.LessThan(alone.Done));
        }

        [Test]
        public void ADummyNeverFallsAndRecovers()
        {
            Begin(RogueKit.ClassId);
            world.DealDamage(caster, enemy, enemy.MaxHealth * 3f, School.Physical, "test-blow");
            Assert.That(enemy.IsDead, Is.False);
            Assert.That(enemy.Health, Is.EqualTo(enemy.MaxHealth));
            world.DealDamage(caster, enemy, enemy.MaxHealth * 0.5f, School.Physical, "test-blow");
            Assert.That(enemy.Health, Is.LessThan(enemy.MaxHealth));
            for (float time = 0f; time < CombatRules.LeaveCombatSeconds + 1f; time += Step) world.Tick(Step);
            Assert.That(enemy.Health, Is.EqualTo(enemy.MaxHealth));
        }
    }
}
