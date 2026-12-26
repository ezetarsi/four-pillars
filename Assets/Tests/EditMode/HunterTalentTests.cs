using System.Linq;
using FourPillars.Combat;
using FourPillars.Core;
using FourPillars.Match;
using NUnit.Framework;
using UnityEngine;

namespace FourPillars.Tests
{
    /// <summary>Each Hunter talent alone against a Rogue, with the real balance.</summary>
    public sealed class HunterTalentTests
    {
        private const float Step = 0.05f;

        private float roll;
        private CombatWorld world;
        private CombatUnit hunter, hound, enemy;

        [SetUp]
        public void SetUp()
        {
            roll = 1f;
            world = new CombatWorld(GameBalance.Current, () => roll, (from, to) => true);
            hunter = world.AddUnit("Hunter", HunterKit.ClassId, 1);
            hound = world.SummonOf(hunter);
            enemy = world.AddUnit("Enemy", RogueKit.ClassId, 2);
            enemy.Position = new Vector3(0f, 0f, 20f);
            enemy.Forward = Vector3.back;
            hound.Position = new Vector3(0f, 0f, -50f);
            // Otherwise it would count as standing still for a long time.
            hunter.IsMoving = true;
        }

        /// <returns>What the talent gives at that rank, as a fraction if it is a percentage.</returns>
        private float Learn(string talent, int rank = 0)
        {
            TalentData data = GameBalance.Current.Talent(HunterKit.ClassId, talent);
            world.ForceBuild(hunter, new TalentBuild(new ClassTalents(GameBalance.Current, HunterKit.ClassId)).With(talent, rank > 0 ? rank : data.MaxRank));
            Run(Step);
            return data.Values.Has(BalanceKeys.PerRank) ? hunter.Talent(talent) : 0f;
        }

        private void Run(float seconds)
        {
            for (int i = Mathf.RoundToInt(seconds / Step); i > 0; i--) world.Tick(Step);
        }

        private CastResult Use(string id, Vector3 point = default) => world.Use(hunter, hunter.Ability(id), enemy, point);
        private float Number(string id, string key) => hunter.Number(hunter.Ability(id), key);
        private float Lost => enemy.MaxHealth - enemy.Health;
        private float Armor => enemy.Class.Values.GetFraction(BalanceKeys.Armor);
        private float Shot(float bonus = 0f, float ignored = 0f) =>
            hunter.Amount(hunter.Ability(HunterKit.PiercingArrow), BalanceKeys.Damage) * (1f + bonus) * (1f - Armor * (1f - ignored));
        private static void AreClose(float actual, float expected) => Assert.That(actual, Is.EqualTo(expected).Within(0.5f));
        private void Mark(string id, System.Action<Effect> setup = null)
        {
            var effect = new Effect(id, 60f) { Harmful = true };
            setup?.Invoke(effect);
            world.ApplyEffect(hunter, enemy, effect);
        }

        [Test]
        public void EveryKeyAbilityIsUnlockedByItsTalent()
        {
            Assert.That(hunter.Abilities.Count, Is.EqualTo(10));
            foreach (AbilityData ability in GameBalance.Current.Abilities.Where(a => a.ClassId == HunterKit.ClassId && !a.IsBase))
            {
                Learn(ability.Id);
                Assert.That(hunter.Abilities.Select(a => a.Id), Does.Contain(ability.Id));
                Assert.That(hunter.Abilities.Count, Is.EqualTo(11));
            }
        }

        // Puntería

        [Test]
        public void SteadyHandHitsHarder()
        {
            float bonus = Learn(HunterTalents.SteadyHand) / 100f;
            Use(HunterKit.PiercingArrow);
            AreClose(Lost, Shot(bonus));
        }

        [Test]
        public void SharpSightAddsCrit()
        {
            float before = hunter.CritChance, bonus = Learn(HunterTalents.SharpSight) / 100f;
            Assert.That(hunter.CritChance, Is.EqualTo(before + bonus).Within(0.0001f));
        }

        [Test]
        public void LongArrowReachesFarther()
        {
            float bonus = Learn(HunterTalents.LongArrow);
            enemy.Position = new Vector3(0f, 0f, Number(HunterKit.PiercingArrow, BalanceKeys.Range) + bonus - 0.5f);
            Assert.That(Use(HunterKit.PiercingArrow), Is.EqualTo(CastResult.Started));
        }

        [Test]
        public void WeakSpotIgnoresArmorOfTheMarked()
        {
            float ignored = Learn(HunterTalents.WeakSpot) / 100f;
            Use(HunterKit.PiercingArrow);
            AreClose(Lost, Shot());
            Learn(HunterTalents.WeakSpot);
            enemy.Health = enemy.MaxHealth;
            Mark("mark", e => e.Marks = true);
            Use(HunterKit.PiercingArrow);
            AreClose(Lost, Shot(ignored: ignored));
        }

        [Test]
        public void CalmNeedsStandingStill()
        {
            float bonus = Learn(HunterTalents.Calm) / 100f;
            hunter.IsMoving = false;
            Run(HunterTalents.CalmSeconds + Step);
            Use(HunterKit.PiercingArrow);
            AreClose(Lost, Shot(bonus));
            Learn(HunterTalents.Calm);
            enemy.Health = enemy.MaxHealth;
            hunter.IsMoving = true;
            Run(Step);
            Use(HunterKit.PiercingArrow);
            AreClose(Lost, Shot());
        }

        [Test]
        public void FinisherHurtsTheWeak()
        {
            float bonus = Learn(HunterTalents.Finisher) / 100f;
            float before = enemy.Health = enemy.MaxHealth * 0.29f;
            Use(HunterKit.PiercingArrow);
            AreClose(before - enemy.Health, Shot(bonus));
        }

        [Test]
        public void PrecisionShotNeedsToStandStill()
        {
            Learn(HunterKit.PrecisionShot);
            Assert.That(Use(HunterKit.PrecisionShot), Is.EqualTo(CastResult.Moving));
            hunter.IsMoving = false;
            Assert.That(Use(HunterKit.PrecisionShot), Is.EqualTo(CastResult.Started));
            Run(Number(HunterKit.PrecisionShot, BalanceKeys.CastTime));
            AreClose(Lost, hunter.Amount(hunter.Ability(HunterKit.PrecisionShot), BalanceKeys.Damage) * (1f - Armor));
        }

        [Test]
        public void WhistlingArrowSilences()
        {
            Learn(HunterKit.WhistlingArrow);
            Use(HunterKit.WhistlingArrow);
            Assert.That(enemy.Has(ControlCategory.Silence), Is.True);
        }

        [Test]
        public void ImpossibleShotIgnoresArmor()
        {
            Learn(HunterKit.ImpossibleShot);
            hunter.IsMoving = false;
            Use(HunterKit.ImpossibleShot);
            Run(Number(HunterKit.ImpossibleShot, BalanceKeys.Duration) + Step);
            AreClose(Lost, hunter.Amount(hunter.Ability(HunterKit.ImpossibleShot), BalanceKeys.Damage));
        }

        // Trampero

        [Test]
        public void ToxinsStrengthenPoison()
        {
            float bonus = Learn(HunterTalents.Toxins) / 100f;
            Use(HunterKit.PoisonArrow);
            Run(Number(HunterKit.PoisonArrow, BalanceKeys.Duration));
            AreClose(Lost, hunter.Amount(hunter.Ability(HunterKit.PoisonArrow), BalanceKeys.Damage) * (1f + bonus) * (1f - enemy.Class.Values.GetFraction(BalanceKeys.Resistance)));
        }

        [Test]
        public void IngenuityGivesFocusForEachCatch()
        {
            float focus = Learn(HunterTalents.Ingenuity);
            world.AddResource(hunter, -80f);
            float before = hunter.Resource;
            Use(HunterKit.HuntingNet);
            AreClose(hunter.Resource, before - Number(HunterKit.HuntingNet, BalanceKeys.Cost) + focus);
        }

        [Test]
        public void HiddenTrapsArmFaster()
        {
            float less = Learn(HunterTalents.HiddenTraps);
            Use(HunterKit.FrostTrap, enemy.Position);
            Run(HunterKit.FrostTrapArmTime + less + Step);
            Assert.That(enemy.Has(ControlCategory.Incapacitate), Is.True);
        }

        [Test]
        public void CamouflageHidesAfterTheLeap()
        {
            float seconds = Learn(HunterTalents.Camouflage);
            Use(HunterKit.Retreat);
            Assert.That(hunter.IsStealthed, Is.True);
            Assert.That(CombatWorld.CanSee(enemy, hunter), Is.False);
            Run(seconds + Step);
            Assert.That(hunter.IsStealthed, Is.False);
        }

        [Test]
        public void WeakeningPoisonLowersTheDamageOfTheTarget()
        {
            float less = Learn(HunterTalents.WeakeningPoison) / 100f;
            Use(HunterKit.PoisonArrow);
            AreClose(world.DealDamage(enemy, hunter, 1000f, School.Physical, "test", trueDamage: true), 1000f * (1f + less));
        }

        [Test]
        public void ReinforcedNetHoldsLonger()
        {
            float before = Number(HunterKit.HuntingNet, BalanceKeys.Duration), more = Learn("red-reforzada");
            Use(HunterKit.HuntingNet);
            Assert.That(enemy.Effects.Single().EndsAt - world.Now, Is.EqualTo(before + more).Within(0.001));
        }

        [TestCase(1, false)]
        [TestCase(2, true)]
        public void AntidoteCleansPoisonAndThenBleeds(int rank, bool bleedsToo)
        {
            Learn(HunterTalents.Antidote, rank);
            foreach (DispelType type in new[] { DispelType.Poison, DispelType.Bleed })
                world.ApplyEffect(enemy, hunter, new Effect(type.ToString(), 10f) { Harmful = true, DispelType = type });
            Use(HunterKit.SurvivalInstinct);
            Assert.That(hunter.Has(DispelType.Poison.ToString()), Is.False);
            Assert.That(hunter.Has(DispelType.Bleed.ToString()), Is.EqualTo(!bleedsToo));
        }

        [Test]
        public void PatientHunterHurtsWhoeverLeavesATrap()
        {
            float bonus = Learn(HunterTalents.PatientHunter) / 100f;
            Use(HunterKit.FrostTrap, enemy.Position);
            Run(HunterKit.FrostTrapArmTime + Step);
            Assert.That(enemy.Has(HunterTalents.PatientHunter), Is.False);
            Run(Number(HunterKit.FrostTrap, BalanceKeys.Duration));
            Assert.That(enemy.Has(HunterTalents.PatientHunter), Is.True);
            Use(HunterKit.PiercingArrow);
            AreClose(Lost, Shot(bonus));
        }

        [Test]
        public void SpikeTrapBleedsAndSlowsWhileInside()
        {
            Learn(HunterKit.SpikeTrap);
            Use(HunterKit.SpikeTrap, enemy.Position);
            Run(HunterKit.FrostTrapArmTime + Step);
            Assert.That(world.MoveSpeed(enemy), Is.EqualTo(enemy.BaseSpeed * (1f - HunterKit.SpikeTrapSlow)).Within(0.01f));
            Run(Number(HunterKit.SpikeTrap, BalanceKeys.Duration) + 0.5f);
            AreClose(Lost, hunter.Amount(hunter.Ability(HunterKit.SpikeTrap), BalanceKeys.Damage) * (1f - Armor));
            Assert.That((enemy.IsSlowed, world.Zones.Count), Is.EqualTo((false, 0)));
        }

        [Test]
        public void HarpoonPullsTheTarget()
        {
            Learn(HunterKit.Harpoon);
            Use(HunterKit.Harpoon);
            Assert.That(enemy.PendingLeap.Value.Displacement, Is.EqualTo(Vector3.back * HunterKit.HarpoonDistance));
            enemy.PendingLeap = null;
            enemy.Position = new Vector3(0f, 0f, 5f);
            Learn(HunterKit.Harpoon);
            Use(HunterKit.Harpoon);
            Assert.That(enemy.PendingLeap.Value.Displacement.magnitude, Is.EqualTo(5f - CombatRules.PullStopDistance).Within(0.001f));
        }

        [Test]
        public void HuntingGroundRevealsSlowsAndFreesTheTraps()
        {
            Learn(HunterKit.HuntingGround);
            enemy.Position = new Vector3(0f, 0f, 8f);
            world.ApplyEffect(enemy, enemy, new Effect(RogueKit.Stealth, 60f) { Stealth = true });
            Assert.That(CombatWorld.CanSee(hunter, enemy), Is.False);
            Use(HunterKit.HuntingGround);
            Run(Step);
            Assert.That(CombatWorld.CanSee(hunter, enemy), Is.True);
            Assert.That(enemy.IsMarked, Is.False);
            Assert.That(world.MoveSpeed(enemy), Is.LessThan(enemy.BaseSpeed));
            Run(1.5f);
            Use(HunterKit.FrostTrap, new Vector3(5f, 0f, 0f));
            Assert.That(world.CooldownLeft(hunter, HunterKit.FrostTrap), Is.Zero);
            Run(Number(HunterKit.HuntingGround, BalanceKeys.Duration) + 1f);
            Assert.That(enemy.IsRevealed, Is.False);
        }

        // Manada

        [Test]
        public void FangsHurtTheSlowed()
        {
            float bonus = Learn(HunterTalents.Fangs) / 100f;
            AreClose(world.DealDamage(hound, enemy, 1000f, School.Physical, "test", trueDamage: true), 1000f);
            Mark("slow", e => e.Slow = 0.5f);
            AreClose(world.DealDamage(hound, enemy, 1000f, School.Physical, "test", trueDamage: true), 1000f * (1f + bonus));
        }

        [Test]
        public void ThickFurAndHuntingSpeedImproveTheHound()
        {
            float health = hound.MaxHealth, speed = hound.BaseSpeed;
            float more = Learn(HunterTalents.ThickFur) / 100f;
            AreClose(hound.MaxHealth, health * (1f + more));
            AreClose(hound.Health, hound.MaxHealth);
            float faster = Learn(HunterTalents.HuntingSpeed) / 100f;
            AreClose(hound.MaxHealth, health);
            Assert.That(hound.BaseSpeed, Is.EqualTo(speed * (1f + faster)).Within(0.001f));
            Assert.That(hunter.BaseSpeed, Is.EqualTo(speed).Within(0.001f));
        }

        [Test]
        public void BondNeedsTheHoundAlive()
        {
            float bonus = Learn(HunterTalents.Bond) / 100f;
            AreClose(world.DealDamage(hunter, enemy, 1000f, School.Physical, "test", trueDamage: true), 1000f * (1f + bonus));
            world.DealDamage(enemy, hound, 1e6f, School.Physical, "test");
            Run(Step);
            AreClose(world.DealDamage(hunter, enemy, 1000f, School.Physical, "test", trueDamage: true), 1000f);
        }

        [Test]
        public void SharedFrenzySpeedsBoth()
        {
            float bonus = Learn(HunterTalents.SharedFrenzy) / 100f, before = hunter.Haste, his = hound.Haste;
            Use(HunterKit.AttackOrder);
            Assert.That(hunter.Haste, Is.EqualTo(before + bonus).Within(0.0001f));
            Assert.That(hound.Haste, Is.EqualTo(his + bonus).Within(0.0001f));
        }

        [TestCase(1, 20f)]
        [TestCase(3, 10f)]
        public void LoyaltyBringsTheHoundBack(int rank, float seconds)
        {
            Learn(HunterTalents.Loyalty, rank);
            world.DealDamage(enemy, hound, 1e6f, School.Physical, "test");
            Run(seconds - 0.2f);
            Assert.That(world.SummonOf(hunter), Is.Null);
            Run(0.4f);
            Assert.That(world.SummonOf(hunter), Is.SameAs(hound));
            AreClose(hound.Health, hound.MaxHealth);
        }

        [Test]
        public void TrackingStopsStealth()
        {
            float seconds = Learn(HunterTalents.Tracking);
            Use(HunterKit.AttackOrder);
            Assert.That(world.Use(enemy, enemy.Ability(RogueKit.ActOfAbsence)), Is.EqualTo(CastResult.Started));
            Assert.That(enemy.IsStealthed, Is.False);
            Run(seconds + Step);
            Assert.That(world.ApplyEffect(enemy, enemy, new Effect("stealth", 5f) { Stealth = true }), Is.True);
        }

        [Test]
        public void PackShortensTheOrder()
        {
            float before = Number(HunterKit.AttackOrder, BalanceKeys.Cooldown), less = Learn("jauria");
            Use(HunterKit.AttackOrder);
            Assert.That(world.CooldownLeft(hunter, HunterKit.AttackOrder), Is.EqualTo(before + less).Within(0.001f));
        }

        [Test]
        public void PounceStuns()
        {
            Learn(HunterKit.Pounce);
            Use(HunterKit.Pounce);
            Assert.That(enemy.Has(ControlCategory.Stun), Is.True);
            Assert.That(Vector3.Distance(hound.Position, enemy.Position), Is.LessThan(2f));
        }

        [Test]
        public void ProtectorSendsTheNextControlToTheHound()
        {
            Learn(HunterKit.Protector);
            Use(HunterKit.Protector);
            world.DealDamage(enemy, hunter, 100f, School.Physical, "test");
            world.ApplyEffect(enemy, hunter, new Effect("stun", 3f) { Harmful = true, Control = ControlCategory.Stun });
            Assert.That((hunter.CanAct, hound.CanAct), Is.EqualTo((true, false)));
            Run(Step);
            world.ApplyEffect(enemy, hunter, new Effect("stun", 3f) { Harmful = true, Control = ControlCategory.Stun });
            Assert.That(hunter.CanAct, Is.False);
        }

        [Test]
        public void StampedeHitsALine()
        {
            CombatUnit near = world.AddUnit("Near", RogueKit.ClassId, 2), aside = world.AddUnit("Aside", RogueKit.ClassId, 2);
            near.Position = new Vector3(2f, 0f, 10f);
            aside.Position = new Vector3(8f, 0f, 10f);
            Learn(HunterKit.Stampede);
            Use(HunterKit.Stampede);
            AreClose(Lost, hunter.Amount(hunter.Ability(HunterKit.Stampede), BalanceKeys.Damage) * (1f - Armor));
            Assert.That((enemy.CanAct, near.CanAct, aside.CanAct), Is.EqualTo((false, false, true)));
        }
    }
}
