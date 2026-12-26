using System;
using System.Collections.Generic;
using System.Linq;
using FourPillars.Core;
using FourPillars.Match;
using NUnit.Framework;

namespace FourPillars.Tests
{
    /// <summary>The real balance.json is complete enough to play. No test repeats a number that can change on the page.</summary>
    public sealed class BalanceTests
    {
        private static Balance Balance => GameBalance.Current;

        [Test]
        public void HasEveryClass()
        {
            Assert.That(Balance.Version, Is.GreaterThan(0));
            Assert.That(Balance.Classes.Count, Is.EqualTo(12));
        }

        [TestCase("cazador")]
        [TestCase("picaro")]
        public void DuelClassHasItsNumbers(string id)
        {
            Values values = Balance.Class(id).Values;
            foreach (string key in new[] { BalanceKeys.Health, BalanceKeys.Power, BalanceKeys.Armor, BalanceKeys.Resistance,
                         BalanceKeys.CritChance, BalanceKeys.Haste, BalanceKeys.AttackDamage, BalanceKeys.AttackInterval })
                Assert.That(values.Get(key), Is.GreaterThan(0f), key);
        }

        [TestCase("cazador")]
        [TestCase("picaro")]
        public void DuelClassHasBaseAbilitiesAndThreeTrees(string id)
        {
            Assert.That(Balance.Abilities.Count(a => a.ClassId == id && a.IsBase), Is.EqualTo(10));
            Assert.That(Balance.Talents.Where(t => t.ClassId == id).GroupBy(t => t.Tree).Select(g => g.Count()),
                Is.EqualTo(new[] { 11, 11, 11 }));
        }

        [Test]
        public void TalentsPointToThingsThatExist()
        {
            foreach (TalentData talent in Balance.Talents)
            {
                if (talent.Requires.Length > 0) Assert.DoesNotThrow(() => Balance.Talent(talent.ClassId, talent.Requires));
                if (talent.AbilityId.Length > 0) Assert.DoesNotThrow(() => Balance.Ability(talent.ClassId, talent.AbilityId));
            }
        }

        [Test]
        public void UndefinedNumberIsAnErrorAndNotZero()
        {
            Values values = Balance.Ability("cazador", "retirada").Values;
            Assert.That(values.Has(BalanceKeys.Damage), Is.False);
            Assert.Throws<KeyNotFoundException>(() => values.Get(BalanceKeys.Damage));
        }

        [Test]
        public void AnotherFormatIsRejected() =>
            Assert.Throws<NotSupportedException>(() => GameBalance.Parse("{\"formato\":2,\"version\":1}"));
    }
}
