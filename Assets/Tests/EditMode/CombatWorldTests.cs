using System.Collections.Generic;
using System.Linq;
using FourPillars.Combat;
using FourPillars.Core;
using FourPillars.Match;
using NUnit.Framework;
using UnityEngine;

namespace FourPillars.Tests
{
    /// <summary>Two test units fight with every general rule. Made-up numbers: balance changes do not break them.</summary>
    public sealed class CombatWorldTests
    {
        private const string Json = @"{""formato"":1,""version"":1,
            ""general"":[
                {""clave"":""enfriamiento_global"",""valor"":1.5},{""clave"":""enfriamiento_global_minimo"",""valor"":1},{""clave"":""ventana_encolado"",""valor"":0.3},
                {""clave"":""multiplicador_critico"",""valor"":150},{""clave"":""reduccion_maxima_armadura"",""valor"":60},{""clave"":""velocidad_minima"",""valor"":30},
                {""clave"":""control_segunda_vez"",""valor"":50},{""clave"":""control_tercera_vez"",""valor"":25},{""clave"":""control_reinicio"",""valor"":18}],
            ""clases"":[{""clave"":""a"",""valores"":[
                {""clave"":""vida"",""valor"":10000},{""clave"":""poder"",""valor"":100},{""clave"":""armadura"",""valor"":20},{""clave"":""resistencia"",""valor"":10},
                {""clave"":""probabilidad_critico"",""valor"":10},{""clave"":""celeridad"",""valor"":0},{""clave"":""velocidad_movimiento"",""valor"":7},
                {""clave"":""dano_ataque"",""valor"":50},{""clave"":""velocidad_ataque"",""valor"":2},{""clave"":""alcance_ataque"",""valor"":4},
                {""clave"":""recurso_maximo"",""valor"":100},{""clave"":""regeneracion_recurso"",""valor"":5}]}],
            ""talentos"":[],
            ""habilidades"":[
                {""clave"":""strike"",""clase"":""a"",""valores"":[{""clave"":""dano_poder"",""valor"":1},{""clave"":""alcance"",""valor"":30},{""clave"":""costo"",""valor"":30},{""clave"":""enfriamiento"",""valor"":6}]},
                {""clave"":""bolt"",""clase"":""a"",""valores"":[{""clave"":""dano_poder"",""valor"":2},{""clave"":""alcance"",""valor"":30},{""clave"":""lanzamiento"",""valor"":2}]},
                {""clave"":""rain"",""clase"":""a"",""valores"":[{""clave"":""dano_poder"",""valor"":6},{""clave"":""alcance"",""valor"":30},{""clave"":""duracion"",""valor"":3},{""clave"":""intervalo"",""valor"":0.5}]},
                {""clave"":""extra"",""clase"":""a"",""valores"":[{""clave"":""alcance"",""valor"":30}]}]}";

        private const float Step = 0.05f;

        private Balance balance;
        private CombatWorld world;
        private CombatUnit one, two;
        private AbilityDefinition strike, bolt, rain, extra;
        private List<CombatEvent> events;
        private float roll;
        private bool clear;

        [SetUp]
        public void SetUp()
        {
            roll = 1f;
            clear = true;
            balance = GameBalance.Parse(Json);
            world = new CombatWorld(balance, () => roll, (from, to) => clear);
            one = world.AddUnit("One", "a", 1);
            two = world.AddUnit("Two", "a", 2);
            two.Position = new Vector3(0f, 0f, 10f);
            two.Forward = Vector3.back;
            strike = Define("strike", School.Physical);
            strike.WeaponAttack = true;
            bolt = Define("bolt", School.Fire);
            rain = Define("rain", School.Physical);
            rain.Channeled = true;
            extra = Define("extra", School.None);
            extra.OffGlobalCooldown = true;
            extra.Resolve = null;
            events = new List<CombatEvent>();
            world.Happened += events.Add;
        }

        private AbilityDefinition Define(string id, School school) =>
            new AbilityDefinition(balance.Ability("a", id)) { School = school, Resolve = use => use.Hit() };

        private void Run(float seconds)
        {
            for (int i = Mathf.RoundToInt(seconds / Step); i > 0; i--) world.Tick(Step);
        }

        private int Count(CombatEventType type, string id = null) => events.Count(e => e.Type == type && (id == null || e.Id == id));
        private float Lost(CombatUnit unit) => unit.MaxHealth - unit.Health;
        private static void AreClose(float actual, float expected) => Assert.That(actual, Is.EqualTo(expected).Within(0.05f));
        private static Effect Control(ControlCategory category, float seconds, string id = "control") =>
            new Effect(id, seconds) { Harmful = true, Control = category };

        // Casting

        [Test]
        public void InstantPaysHitsAndStartsCooldowns()
        {
            Assert.That(world.Use(one, strike, two), Is.EqualTo(CastResult.Started));
            AreClose(Lost(two), 80f);
            AreClose(one.Resource, 70f);
            AreClose(world.CooldownLeft(one, "strike"), 6f);
            AreClose(world.GlobalCooldownLeft(one), 1.5f);
            Run(2f);
            AreClose(one.Resource, 80f);
            Assert.That(world.Use(one, strike, two), Is.EqualTo(CastResult.OnCooldown));
        }

        [Test]
        public void AbilityWithoutEnoughResourceDoesNotStart()
        {
            world.AddResource(one, -80f);
            Assert.That(world.Use(one, strike, two), Is.EqualTo(CastResult.NotEnoughResource));
            AreClose(Lost(two), 0f);
        }

        [Test]
        public void QueueOnlyAcceptsTheLastMomentOfTheGlobalCooldown()
        {
            world.Use(one, strike, two);
            Run(1f);
            Assert.That(world.Use(one, bolt, two), Is.EqualTo(CastResult.GlobalCooldown));
            Run(0.25f);
            Assert.That(world.Use(one, bolt, two), Is.EqualTo(CastResult.Queued));
            Assert.That(one.Cast, Is.Null);
            Run(0.25f);
            Assert.That(one.Cast.Ability, Is.SameAs(bolt));
        }

        [Test]
        public void OffGlobalCooldownAbilityWorksDuringACast()
        {
            world.Use(one, bolt, two);
            Assert.That(world.Use(one, extra, two), Is.EqualTo(CastResult.Started));
            Assert.That(one.Cast, Is.Not.Null);
        }

        [Test]
        public void CastHitsWhenItEnds()
        {
            world.Use(one, bolt, two);
            Run(1.95f);
            AreClose(Lost(two), 0f);
            Run(0.05f);
            AreClose(Lost(two), 180f);
        }

        [Test]
        public void MovingCancelsUnlessTheAbilityAllowsIt()
        {
            world.Use(one, bolt, two);
            one.IsMoving = true;
            Run(2f);
            AreClose(Lost(two), 0f);
            Assert.That(world.Use(one, bolt, two), Is.EqualTo(CastResult.Moving));
            bolt.CastWhileMoving = true;
            Assert.That(world.Use(one, bolt, two), Is.EqualTo(CastResult.Started));
            Run(2f);
            AreClose(Lost(two), 180f);
        }

        [Test]
        public void ChannelSplitsItsDamageInPulses()
        {
            world.Use(one, rain, two);
            Run(1.5f);
            AreClose(Lost(two), 240f);
            Run(1.5f);
            AreClose(Lost(two), 480f);
            Assert.That(Count(CombatEventType.ChannelPulse), Is.EqualTo(6));
            Assert.That(one.Cast, Is.Null);
        }

        [Test]
        public void InterruptionCutsAndLocksOnlyThatSchool()
        {
            world.Use(one, bolt, two);
            Run(1.5f);
            Assert.That(world.Interrupt(two, one, 3f), Is.True);
            Assert.That(world.Use(one, bolt, two), Is.EqualTo(CastResult.SchoolLocked));
            Assert.That(world.Use(one, strike, two), Is.EqualTo(CastResult.Started));
            Run(3f);
            Assert.That(world.Use(one, bolt, two), Is.EqualTo(CastResult.Started));
            Assert.That(world.Interrupt(one, two, 3f), Is.False);
        }

        // Targets

        [Test]
        public void TargetHasToBeAnEnemyInRangeInFrontAndInSight()
        {
            Assert.That(world.Use(one, bolt), Is.EqualTo(CastResult.NoTarget));
            Assert.That(world.Use(one, bolt, one), Is.EqualTo(CastResult.NoTarget));
            two.Position = new Vector3(0f, 0f, 31f);
            Assert.That(world.Use(one, bolt, two), Is.EqualTo(CastResult.OutOfRange));
            two.Position = new Vector3(0f, 0f, -10f);
            Assert.That(world.Use(one, bolt, two), Is.EqualTo(CastResult.NotInFront));
            Assert.That(one.Forward, Is.EqualTo(Vector3.forward));
            one.Forward = Vector3.back;
            clear = false;
            Assert.That(world.Use(one, bolt, two), Is.EqualTo(CastResult.NoLineOfSight));
            clear = true;
            Assert.That(world.Use(one, bolt, two), Is.EqualTo(CastResult.Started));
        }

        [Test]
        public void AttacksStopWithTheBackTurned()
        {
            one.Target = two;
            two.Position = new Vector3(0f, 0f, 1f);
            one.Forward = Vector3.back;
            Run(5f);
            AreClose(Lost(two), 0f);
            Assert.That(world.HasItsBackTurned(one), Is.True);
            one.Forward = Vector3.forward;
            Assert.That(world.HasItsBackTurned(one), Is.False);
            Run(Step);
            Assert.That(Lost(two), Is.GreaterThan(0f));
        }

        [Test]
        public void TurningAwayLosesTheCastAndTheChannel()
        {
            world.Use(one, bolt, two);
            Run(1f);
            one.Forward = Vector3.back;
            Assert.That(one.Cast, Is.Not.Null);
            Run(1.1f);
            AreClose(Lost(two), 0f);
            Assert.That(Count(CombatEventType.CastCancelled, "bolt"), Is.EqualTo(1));

            one.Forward = Vector3.forward;
            Assert.That(world.Use(one, rain, two), Is.EqualTo(CastResult.Started));
            Run(1f);
            float lost = Lost(two);
            Assert.That(lost, Is.GreaterThan(0f));
            one.Forward = Vector3.back;
            Run(1f);
            Assert.That(one.Cast, Is.Null);
            AreClose(Lost(two), lost);
            Assert.That(Count(CombatEventType.CastCancelled, "rain"), Is.EqualTo(1));
        }

        [Test]
        public void SomeoneFromAnotherPcGetsAFewMoreDegrees()
        {
            two.Position = Quaternion.Euler(0f, 80f, 0f) * Vector3.forward * 10f;
            Assert.That(world.CanUse(one, bolt, two), Is.EqualTo(CastResult.NotInFront));
            one.FrontSlack = 30f;
            Assert.That(world.CanUse(one, bolt, two), Is.EqualTo(CastResult.Started));
        }

        [Test]
        public void FrontConeIsSixtyDegreesToEachSide()
        {
            Assert.That(CombatWorld.IsInFront(one, Quaternion.Euler(0f, 59f, 0f) * Vector3.forward), Is.True);
            Assert.That(CombatWorld.IsInFront(one, Quaternion.Euler(0f, 61f, 0f) * Vector3.forward), Is.False);
        }

        [Test]
        public void HidingBehindAPillarMakesTheCastFailAtTheEnd()
        {
            world.Use(one, bolt, two);
            Run(1f);
            clear = false;
            Run(0.5f);
            Assert.That(one.Cast, Is.Not.Null);
            Run(0.5f);
            AreClose(Lost(two), 0f);
            Assert.That(Count(CombatEventType.CastCancelled), Is.EqualTo(1));
        }

        [Test]
        public void OnlyTheBlockerLayerCutsSight()
        {
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                wall.transform.position = new Vector3(500f, 0f, 5f);
                Physics.SyncTransforms();
                Vector3 from = new Vector3(500f, 0f, 0f), to = new Vector3(500f, 0f, 10f);
                Assert.That(PhysicsLineOfSight.IsClear(from, to), Is.True);
                wall.layer = LayerMask.NameToLayer(PhysicsLineOfSight.LayerName);
                Assert.That(PhysicsLineOfSight.IsClear(from, to), Is.False);
            }
            finally { Object.DestroyImmediate(wall); }
        }

        // Auto attack

        [Test]
        public void AutoAttackHitsInRangeEveryInterval()
        {
            one.Target = two;
            Run(1f);
            AreClose(Lost(two), 0f);
            two.Position = new Vector3(0f, 0f, 3f);
            Run(3f);
            AreClose(Lost(two), 80f);
        }

        [Test]
        public void AutoAttackStopsWhenDisarmedAndDoesNotFreeAnIncapacitatedTarget()
        {
            two.Position = new Vector3(0f, 0f, 3f);
            one.Target = two;
            world.ApplyEffect(two, one, Control(ControlCategory.Disarm, 3f));
            Assert.That(world.Use(one, strike, two), Is.EqualTo(CastResult.Disarmed));
            Run(2f);
            AreClose(Lost(two), 0f);
            world.ApplyEffect(one, two, Control(ControlCategory.Incapacitate, 6f));
            Run(3f);
            AreClose(Lost(two), 0f);
            Assert.That(two.CanAct, Is.False);
        }

        // Controls

        [Test]
        public void EachControlStopsWhatItShould()
        {
            world.ApplyEffect(one, two, Control(ControlCategory.Root, 4f));
            Assert.That((two.CanAct, two.CanMove), Is.EqualTo((true, false)));
            extra.Moves = true;
            Assert.That(world.Use(two, extra, one), Is.EqualTo(CastResult.Rooted));

            world.Use(two, bolt, one);
            world.ApplyEffect(one, two, Control(ControlCategory.Silence, 3f, "silence"));
            Assert.That(two.Cast, Is.Null);
            Assert.That(world.Use(two, bolt, one), Is.EqualTo(CastResult.Silenced));
            Run(1.5f);
            Assert.That(world.Use(two, strike, one), Is.EqualTo(CastResult.Started));

            world.ApplyEffect(one, two, Control(ControlCategory.Stun, 4f, "stun"));
            Assert.That(world.Use(two, strike, one), Is.EqualTo(CastResult.Controlled));
        }

        [TestCase(ControlCategory.Stun, 5000f, true)]
        [TestCase(ControlCategory.Incapacitate, 1f, false)]
        [TestCase(ControlCategory.Disorient, 799f, true)]
        [TestCase(ControlCategory.Disorient, 801f, false)]
        [TestCase(ControlCategory.Root, 1499f, true)]
        [TestCase(ControlCategory.Root, 1501f, false)]
        public void DamageBreaksSomeControls(ControlCategory category, float damage, bool holds)
        {
            world.ApplyEffect(one, two, Control(category, 4f));
            world.DealDamage(one, two, damage / 2f, School.Physical, "test", trueDamage: true);
            world.DealDamage(one, two, damage / 2f, School.Physical, "test", trueDamage: true);
            Assert.That(two.Has(category), Is.EqualTo(holds));
        }

        [Test]
        public void RepeatedControlLastsLessAndThenIsImmune()
        {
            foreach (float expected in new[] { 4f, 2f, 1f })
            {
                Assert.That(world.ApplyEffect(one, two, Control(ControlCategory.Stun, 4f)), Is.True);
                AreClose((float)(two.Effects[0].EndsAt - world.Now), expected);
                Run(expected);
                Assert.That(two.CanAct, Is.True);
            }
            Assert.That(world.ApplyEffect(one, two, Control(ControlCategory.Stun, 4f)), Is.False);
            Assert.That(Count(CombatEventType.Immune), Is.EqualTo(1));
        }

        [Test]
        public void BreakFreeRemovesEveryControlAtOnce()
        {
            world.ApplyEffect(one, two, Control(ControlCategory.Stun, 4f, "stun"));
            world.ApplyEffect(one, two, Control(ControlCategory.Root, 4f, "root"));
            Assert.That(world.BreakFree(two), Is.EqualTo(CastResult.Started));
            Assert.That(two.CanMove, Is.True);
            Assert.That(world.ApplyEffect(one, two, Control(ControlCategory.Silence, 3f)), Is.False);
            Run(1f);
            Assert.That(world.ApplyEffect(one, two, Control(ControlCategory.Silence, 3f)), Is.True);
            Assert.That(world.BreakFree(two), Is.EqualTo(CastResult.OnCooldown));
        }

        // Effects

        [Test]
        public void EffectOverTimeDealsItsTotal()
        {
            world.ApplyEffect(one, two, new Effect("poison", 12f) { Harmful = true, PeriodicDamage = 1200f, School = School.Nature, DispelType = DispelType.Poison });
            Run(6f);
            AreClose(Lost(two), 540f);
            Run(6f);
            AreClose(Lost(two), 1080f);
            Assert.That(two.Effects, Is.Empty);
        }

        [Test]
        public void SameEffectReplacesItself()
        {
            world.ApplyEffect(one, two, new Effect("slow", 4f) { Harmful = true, Slow = 0.5f });
            Run(2f);
            world.ApplyEffect(one, two, new Effect("slow", 4f) { Harmful = true, Slow = 0.5f });
            Assert.That(two.Effects.Count, Is.EqualTo(1));
            AreClose(world.MoveSpeed(two), 3.5f);
            world.ApplyEffect(one, two, new Effect("other", 4f) { Harmful = true, Slow = 0.4f });
            AreClose(world.MoveSpeed(two), 2.1f);
            Run(4f);
            AreClose(world.MoveSpeed(two), 7f);
        }

        [Test]
        public void ShieldsGoBeforeHealthOldestFirst()
        {
            world.ApplyEffect(two, two, new Effect("old", 10f) { Absorb = 100f });
            world.ApplyEffect(two, two, new Effect("new", 10f) { Absorb = 100f });
            world.DealDamage(one, two, 150f, School.Physical, "test", trueDamage: true);
            Assert.That(two.Has("old"), Is.False);
            AreClose(two.Find("new").Absorb, 50f);
            world.DealDamage(one, two, 150f, School.Physical, "test", trueDamage: true);
            AreClose(Lost(two), 100f);
        }

        [Test]
        public void SpellImmunityStopsSpellsOnly()
        {
            world.ApplyEffect(two, two, new Effect("cloak", 4f) { ImmuneToSpells = true });
            AreClose(world.DealDamage(one, two, 100f, School.Shadow, "test"), 0f);
            AreClose(world.DealDamage(one, two, 100f, School.Physical, "test"), 80f);
        }

        [Test]
        public void DispelRemovesOnlyItsType()
        {
            world.ApplyEffect(one, two, new Effect("poison", 9f) { Harmful = true, DispelType = DispelType.Poison });
            world.ApplyEffect(one, two, new Effect("bleed", 9f) { Harmful = true, DispelType = DispelType.Bleed });
            Assert.That(world.Dispel(two, DispelType.Bleed), Is.Zero);
            Assert.That(world.Dispel(two, DispelType.Poison), Is.EqualTo(1));
            Assert.That(two.Has("bleed"), Is.True);
        }

        [Test]
        public void CriticalsBonusesAndHealingUseTheFormulas()
        {
            roll = 0f;
            world.ApplyEffect(one, one, new Effect("might", 9f) { DamageBonus = 0.2f });
            world.ApplyEffect(two, two, new Effect("guard", 9f) { DamageReduction = 0.5f });
            AreClose(world.DealDamage(one, two, 1000f, School.Physical, "test"), 1000f * 1.2f * 1.5f * 0.8f * 0.5f);
            roll = 1f;
            world.Tide = 0.5f;
            AreClose(world.Heal(two, two, 100f, "test"), 50f);
        }

        // Death

        [Test]
        public void BothCanFallInTheSameTick()
        {
            world.ApplyEffect(one, two, new Effect("a", 1f) { Harmful = true, PeriodicDamage = 99999f });
            world.ApplyEffect(two, one, new Effect("b", 1f) { Harmful = true, PeriodicDamage = 99999f });
            Run(1f);
            Assert.That((one.IsDead, two.IsDead), Is.EqualTo((true, true)));
            Assert.That(Count(CombatEventType.Died), Is.EqualTo(2));
            Assert.That(world.Use(one, strike, two), Is.EqualTo(CastResult.Dead));
        }

        [Test]
        public void TwoUnitsFightToTheEnd()
        {
            two.Position = new Vector3(0f, 0f, 3f);
            one.Target = two;
            two.Target = one;
            for (int i = 0; i < 20000 && !one.IsDead && !two.IsDead; i++)
            {
                world.Use(one, strike);
                world.Use(one, bolt);
                world.Use(two, strike);
                world.Tick(Step);
            }
            Assert.That(two.IsDead, Is.True);
            Assert.That(one.IsDead, Is.False);
        }
    }
}
