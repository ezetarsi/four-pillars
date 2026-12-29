using System.IO;
using System.Linq;
using FourPillars.Combat;
using FourPillars.Core;
using FourPillars.Match;
using NUnit.Framework;
using UnityEngine;

namespace FourPillars.Tests
{
    /// <summary>A world that runs the fight and another that only shows it, as on two PCs.</summary>
    public sealed class SnapshotTests
    {
        private const float Step = 0.05f;

        private CombatWorld server, replica;
        private CombatUnit hunter, rogue, seenHunter, seenRogue;

        [SetUp]
        public void SetUp()
        {
            server = NewWorld(out hunter, out rogue);
            replica = NewWorld(out seenHunter, out seenRogue);
            replica.IsReplica = true;
            rogue.Position = new Vector3(0f, 0f, 20f);
            rogue.Forward = Vector3.back;
        }

        private static CombatWorld NewWorld(out CombatUnit hunter, out CombatUnit rogue)
        {
            var world = new CombatWorld(GameBalance.Current, () => 1f, (from, to) => true);
            hunter = world.AddUnit("Hunter", HunterKit.ClassId, 1);
            rogue = world.AddUnit("Rogue", RogueKit.ClassId, 2);
            return world;
        }

        private void Run(float seconds)
        {
            for (int i = Mathf.RoundToInt(seconds / Step); i > 0; i--)
            {
                server.Tick(Step);
                replica.Tick(Step);
            }
        }

        /// <returns>Bytes it took.</returns>
        private long Send(CombatUnit viewer, CombatUnit seenBy)
        {
            var stream = new MemoryStream();
            server.Write(new BinaryWriter(stream), viewer);
            stream.Position = 0;
            replica.Read(new BinaryReader(stream), seenBy);
            Assert.That(stream.Position, Is.EqualTo(stream.Length));
            return stream.Length;
        }

        [Test]
        public void CopiesUnitsEffectsAndZones()
        {
            server.Use(hunter, hunter.Ability(HunterKit.PoisonArrow), rogue);
            Run(2f);
            server.Use(hunter, hunter.Ability(HunterKit.FrostTrap), point: new Vector3(3f, 0f, 3f));
            server.AddComboPoints(rogue, 3);
            Send(rogue, seenRogue);
            Assert.That(seenRogue.Health, Is.EqualTo(rogue.Health));
            Assert.That(seenRogue.ComboPoints, Is.EqualTo(3));
            Effect poison = seenRogue.Effects.Single();
            Assert.That((poison.Id, poison.Source, poison.DispelType, poison.Harmful), Is.EqualTo((HunterKit.PoisonArrow, seenHunter, DispelType.Poison, true)));
            Assert.That(poison.EndsAt - replica.Now, Is.EqualTo(rogue.Effects.Single().EndsAt - server.Now).Within(0.001));
            Zone trap = replica.Zones.Single();
            Assert.That((trap.Id, trap.Owner, trap.Position), Is.EqualTo((HunterKit.FrostTrap, seenHunter, new Vector3(3f, 0f, 3f))));
        }

        [Test]
        public void ThePlayerKnowsItsCooldownsAndKeepsItsPlace()
        {
            server.Use(rogue, rogue.Ability(RogueKit.Sprint));
            seenRogue.Position = new Vector3(9f, 0f, 9f);
            Send(rogue, seenRogue);
            Assert.That(replica.CooldownLeft(seenRogue, RogueKit.Sprint), Is.EqualTo(server.CooldownLeft(rogue, RogueKit.Sprint)).Within(0.001f));
            Assert.That(replica.CanUse(seenRogue, seenRogue.Ability(RogueKit.Sprint)), Is.EqualTo(CastResult.OnCooldown));
            Assert.That(replica.MoveSpeed(seenRogue), Is.EqualTo(server.MoveSpeed(rogue)).Within(0.001f));
            Assert.That(seenRogue.Position, Is.EqualTo(new Vector3(9f, 0f, 9f)));
            Assert.That(seenHunter.NetPosition, Is.EqualTo(hunter.Position));
        }

        [Test]
        public void DoesNotTellWhereAStealthedEnemyIs()
        {
            server.Use(rogue, rogue.Ability(RogueKit.Stealth));
            Send(hunter, seenHunter);
            Assert.That(seenRogue.NetPosition.y, Is.LessThan(-100f));
            seenRogue.Position = seenRogue.NetPosition;
            Assert.That(CombatWorld.CanTarget(seenHunter, seenRogue), Is.False);
            Send(rogue, seenRogue);
            Assert.That(seenRogue.IsStealthed, Is.True);
        }

        [Test]
        public void ShowsCastsAndTheVeil()
        {
            var build = new TalentBuild(new ClassTalents(GameBalance.Current, RogueKit.ClassId)).With(RogueKit.MidnightVeil, 1);
            server.ForceBuild(rogue, build);
            replica.ForceBuild(seenRogue, build);
            server.Use(hunter, hunter.Ability(HunterKit.SteadyShot), rogue);
            Run(0.5f);
            Send(rogue, seenRogue);
            Assert.That(seenHunter.Cast.Ability.Id, Is.EqualTo(HunterKit.SteadyShot));
            Assert.That(seenHunter.Cast.Use.Target, Is.SameAs(seenRogue));
            server.Use(rogue, rogue.Ability(RogueKit.MidnightVeil));
            Run(Step);
            Send(rogue, seenRogue);
            Assert.That(seenRogue.Find(RogueKit.MidnightVeil).Veil, Is.SameAs(replica.Zones.Single()));
        }

        [Test]
        public void TheReplicaDoesNotFightByItself()
        {
            seenHunter.Target = seenRogue;
            seenRogue.Position = new Vector3(0f, 0f, 5f);
            for (int i = 0; i < 100; i++) replica.Tick(Step);
            Assert.That(seenRogue.Health, Is.EqualTo(seenRogue.MaxHealth));
        }

        [Test]
        public void EventsArriveTheSame()
        {
            var stream = new MemoryStream();
            var writer = new BinaryWriter(stream);
            server.Happened += e => server.Write(writer, e);
            var seen = new System.Collections.Generic.List<CombatEvent>();
            replica.Happened += seen.Add;
            float dealt = server.DealDamage(hunter, rogue, 100f, School.Physical, HunterKit.PiercingArrow);
            stream.Position = 0;
            replica.ReadEvent(new BinaryReader(stream));
            CombatEvent hit = seen.Single();
            Assert.That((hit.Type, hit.Source, hit.Target, hit.Id, hit.Amount), Is.EqualTo((CombatEventType.Damage, seenHunter, seenRogue, HunterKit.PiercingArrow, dealt)));
        }

        [Test]
        public void ABusyFightFitsInOnePacket()
        {
            for (int i = 0; i < 6; i++)
                foreach (CombatUnit unit in server.Units.ToArray())
                    server.ApplyEffect(hunter, unit, new Effect(GameBalance.Current.Abilities.ElementAt(i).Id, 30f) { Slow = 0.1f });
            Assert.That(Send(rogue, seenRogue), Is.LessThan(1200));
        }
    }
}
