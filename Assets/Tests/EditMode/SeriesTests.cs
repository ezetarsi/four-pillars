using System.Linq;
using FourPillars.Combat;
using FourPillars.Core;
using FourPillars.Match;
using NUnit.Framework;
using UnityEngine;

namespace FourPillars.Tests
{
    public sealed class SeriesTests
    {
        private const float Step = 0.1f;

        private CombatWorld world;
        private CombatUnit hunter, rogue;
        private Series series;

        [SetUp]
        public void SetUp()
        {
            world = new CombatWorld(GameBalance.Current, () => 1f, (from, to) => true);
            hunter = world.AddUnit("Hunter", HunterKit.ClassId, 1);
            rogue = world.AddUnit("Rogue", RogueKit.ClassId, 2);
            rogue.Position = new Vector3(0f, 0f, 50f);
            series = new Series(world, new SeriesRules(GameBalance.Current));
        }

        private void Run(float seconds)
        {
            for (int i = Mathf.RoundToInt(seconds / Step); i > 0; i--)
            {
                world.Tick(Step);
                series.Tick(Step);
            }
        }

        private void RunTo(SeriesPhase phase)
        {
            for (int i = 0; i < 10000 && series.Phase != phase; i++) Run(Step);
            Assert.That(series.Phase, Is.EqualTo(phase));
        }

        private void Hit(CombatUnit target, float amount) =>
            world.DealDamage(target == rogue ? hunter : rogue, target, amount, School.Physical, "test", trueDamage: true);

        [Test]
        public void NobodyIsHurtBeforeTheGatesOpen()
        {
            Assert.That(series.TimeLeft, Is.EqualTo(GameBalance.Current.General.Get(BalanceKeys.PreparationTime)));
            Hit(rogue, 500f);
            Assert.That(rogue.Health, Is.EqualTo(rogue.MaxHealth));
            Assert.That(world.Use(rogue, rogue.Ability(RogueKit.Stealth)), Is.EqualTo(CastResult.Started));
            Assert.That(world.Use(hunter, hunter.Ability(HunterKit.FrostTrap)), Is.EqualTo(CastResult.NotAllowed));
            RunTo(SeriesPhase.Combat);
            Hit(rogue, 500f);
            Assert.That(rogue.Health, Is.LessThan(rogue.MaxHealth));
        }

        [Test]
        public void ReadyLeavesTheCountdown()
        {
            series.Ready();
            Assert.That(series.TimeLeft, Is.EqualTo(Series.Countdown));
        }

        [Test]
        public void TwoWinsFinishTheSeries()
        {
            for (int round = 1; round <= 2; round++)
            {
                RunTo(SeriesPhase.Combat);
                Assert.That(series.Round, Is.EqualTo(round));
                Hit(rogue, 1e6f);
                RunTo(SeriesPhase.RoundEnd);
                Assert.That(series.LastWinner, Is.EqualTo(1));
                Assert.That(series.WinsOf(1), Is.EqualTo(round));
            }
            RunTo(SeriesPhase.Finished);
            Assert.That(series.WinsOf(2), Is.Zero);
        }

        [Test]
        public void EachRoundStartsFromScratchAndOnTheOtherSide()
        {
            RunTo(SeriesPhase.Combat);
            world.Use(hunter, hunter.Ability(HunterKit.HawkEye));
            world.Use(hunter, hunter.Ability(HunterKit.FrostTrap), point: hunter.Position);
            Hit(hunter, 300f);
            Hit(rogue, 1e6f);
            RunTo(SeriesPhase.Preparation);
            Assert.That(series.SidesSwapped, Is.True);
            Assert.That(rogue.IsDead, Is.False);
            Assert.That(hunter.Health, Is.EqualTo(hunter.MaxHealth));
            Assert.That(hunter.Effects, Is.Empty);
            Assert.That(world.Zones, Is.Empty);
            Assert.That(world.CooldownLeft(hunter, HunterKit.HawkEye), Is.Zero);
        }

        [Test]
        public void TheHoundComesBackForTheNextRound()
        {
            RunTo(SeriesPhase.Combat);
            Hit(hunter, 1e6f);
            RunTo(SeriesPhase.RoundEnd);
            Assert.That(world.SummonOf(hunter), Is.Null);
            Assert.That(series.LastWinner, Is.EqualTo(2));
            RunTo(SeriesPhase.Preparation);
            Assert.That(world.SummonOf(hunter), Is.Not.Null);
            Assert.That(world.Units.Count(u => u.Owner != null), Is.EqualTo(1));
        }

        [Test]
        public void DyingTogetherRepeatsTheRound()
        {
            RunTo(SeriesPhase.Combat);
            Hit(hunter, 1e6f);
            Hit(rogue, 1e6f);
            RunTo(SeriesPhase.RoundEnd);
            Assert.That(series.LastWinner, Is.Zero);
            RunTo(SeriesPhase.Preparation);
            Assert.That(series.Round, Is.EqualTo(1));
        }

        [Test]
        public void WhenTheTimeEndsTheHealthiestWins()
        {
            RunTo(SeriesPhase.Combat);
            Hit(hunter, 300f);
            RunTo(SeriesPhase.RoundEnd);
            Assert.That(series.LastWinner, Is.EqualTo(2));
        }

        [Test]
        public void TheTideRisesWithTheRoundAndRestarts()
        {
            RunTo(SeriesPhase.Combat);
            Run(44f);
            Assert.That(world.Tide, Is.Zero);
            Run(31.2f);
            Assert.That(world.Tide, Is.EqualTo(0.1f).Within(0.0001f));
            Hit(rogue, 1e6f);
            RunTo(SeriesPhase.Preparation);
            Assert.That(world.Tide, Is.Zero);
        }
    }
}
