using System;
using System.Linq;
using FourPillars.Combat;
using FourPillars.Core;
using FourPillars.Match;
using NUnit.Framework;

namespace FourPillars.Tests
{
    [TestFixture("cazador")]
    [TestFixture("picaro")]
    public sealed class TalentTests
    {
        private readonly string classId;
        private ClassTalents talents;
        private TalentBuild build;

        public TalentTests(string classId) => this.classId = classId;

        [SetUp]
        public void SetUp()
        {
            talents = new ClassTalents(GameBalance.Current, classId);
            build = new TalentBuild(talents);
        }

        private bool Parses(string code) => TalentBuild.TryParse(GameBalance.Current, code, out _, out _);

        /// <summary>Slot of a letter in the first tree.</summary>
        private static int Slot(char letter) => letter - 'A';

        private void Fill(string letters)
        {
            foreach (char letter in letters)
                while (build.Add(Slot(letter))) { }
        }

        [Test]
        public void EachTreeHasTheTemplateOfTheManual()
        {
            Assert.That(talents.Slots.Count, Is.EqualTo(33));
            for (int tree = 0; tree < 3; tree++)
                Assert.That(talents.Slots.Skip(tree * 11).Take(11).Select(t => t.MaxRank), Is.EqualTo(new[] { 5, 5, 3, 2, 5, 1, 3, 2, 3, 1, 1 }));
        }

        [Test]
        public void TheRecommendedBuildIsValidAndUsesEveryPoint()
        {
            TalentBuild first = TalentBuild.Default(talents);
            Assert.That(first.Problem(), Is.Null);
            Assert.That(first.PointsLeft, Is.Zero);
            Assert.That(new[] { first.PointsIn(0), first.PointsIn(1), first.PointsIn(2) }, Is.EqualTo(new[] { 0, 31, 19 }));
        }

        [Test]
        public void TheCodeGoesAndComesBack()
        {
            string code = TalentBuild.Default(talents).Code;
            Assert.That(code, Does.StartWith("WB1-" + classId + "-00000000000"));
            Assert.That(TalentBuild.TryParse(GameBalance.Current, " " + code + "\n", out TalentBuild parsed, out string problem), Is.True, problem);
            Assert.That(parsed.Code, Is.EqualTo(code));
        }

        [Test]
        public void BadCodesAreRejected()
        {
            string zeros = new string('0', 33), prefix = "WB1-" + classId + "-";
            Assert.That(Parses(prefix + zeros), Is.True);
            foreach (string code in new[]
                     {
                         null, "", "hola", "WB2-" + classId + "-" + zeros, "WB1-nadie-" + zeros, prefix + "0", prefix + new string('x', 33),
                         prefix + "6" + new string('0', 32), prefix + "001" + new string('0', 30), prefix + "55325132311" + "55325132311" + "00000000000"
                     })
                Assert.That(Parses(code), Is.False, code);
        }

        [Test]
        public void RowsAskForPointsBefore()
        {
            Assert.That(build.CanAdd(Slot('C')), Is.False);
            for (int i = 0; i < 5; i++) Assert.That(build.Add(Slot('A')), Is.True);
            Assert.That(build.CanAdd(Slot('A')), Is.False);
            Assert.That(build.CanAdd(Slot('C')), Is.True);
        }

        [Test]
        public void TheKeyAbilityAsksForItsTalentAtTheMaximum()
        {
            Fill("AB");
            Assert.That(build.CanAdd(Slot('E')), Is.True);
            Assert.That(build.CanAdd(Slot('F')), Is.False);
            Fill("C");
            Assert.That(build.CanAdd(Slot('F')), Is.True);
        }

        [Test]
        public void APointThatHoldsOthersCannotLeave()
        {
            Fill("A");
            build.Add(Slot('C'));
            Assert.That(build.Remove(Slot('A')), Is.False);
            Assert.That(build.Remove(Slot('C')), Is.True);
            Assert.That(build.Remove(Slot('A')), Is.True);
            Assert.That(build.Remove(Slot('K')), Is.False);
        }

        [Test]
        public void ThereAreFiftyPoints()
        {
            for (int pass = 0; pass < 3; pass++)
                for (int i = 0; i < 33; i++)
                    while (build.Add(i)) { }
            Assert.That(build.Points, Is.EqualTo(TalentBuild.MaxPoints));
        }

        [Test]
        public void ATalentChangesTheNumberOfItsAbility()
        {
            var world = new CombatWorld(GameBalance.Current, () => 1f, (from, to) => true);
            CombatUnit unit = world.AddUnit("Unit", classId, 1);
            TalentBuild first = TalentBuild.Default(talents);
            TalentData talent = talents.Slots.First(t => t.Mode == BalanceKeys.ModeAdd && first.Rank(t.Id) > 0);
            float before = unit.Number(unit.Ability(talent.AbilityId), talent.Field);
            world.SetBuild(unit, first);
            float gained = first.Rank(talent.Id) * talent.Values.Get(BalanceKeys.PerRank);
            Assert.That(unit.Talent(talent.Id), Is.EqualTo(gained));
            Assert.That(unit.Number(unit.Ability(talent.AbilityId), talent.Field), Is.EqualTo(before + gained).Within(0.001f));
        }

        [Test]
        public void ABuildOfAnotherClassIsRejected()
        {
            var world = new CombatWorld(GameBalance.Current, () => 1f, (from, to) => true);
            CombatUnit unit = world.AddUnit("Unit", classId == "cazador" ? "picaro" : "cazador", 1);
            Assert.Throws<ArgumentException>(() => world.SetBuild(unit, build));
        }

        [Test]
        public void DescriptionsLeaveOutTheIconNote() =>
            Assert.That(talents.Slots.All(t => t.Description.Length > 0 && !t.Description.Contains("Ícono")), Is.True);
    }
}
