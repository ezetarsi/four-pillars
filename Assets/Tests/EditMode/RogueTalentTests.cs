using System.Linq;
using FourPillars.Combat;
using FourPillars.Core;
using FourPillars.Match;
using NUnit.Framework;
using UnityEngine;

namespace FourPillars.Tests
{
    /// <summary>Each Rogue talent alone against a Hunter, with the real balance.</summary>
    public sealed class RogueTalentTests
    {
        private const float Step = 0.05f;

        private float roll;
        private CombatWorld world;
        private CombatUnit rogue, enemy;

        [SetUp]
        public void SetUp()
        {
            roll = 1f;
            world = new CombatWorld(GameBalance.Current, () => roll, (from, to) => true);
            rogue = world.AddUnit("Rogue", RogueKit.ClassId, 1);
            enemy = world.AddUnit("Enemy", HunterKit.ClassId, 2);
            enemy.Position = new Vector3(0f, 0f, 3f);
            enemy.Forward = Vector3.back;
            world.SummonOf(enemy).Position = new Vector3(0f, 0f, 50f);
        }

        /// <returns>What the talent gives with every point, in the unit of the balance.</returns>
        private float Learn(params string[] talents)
        {
            var build = new TalentBuild(new ClassTalents(GameBalance.Current, RogueKit.ClassId));
            foreach (string talent in talents) build.With(talent, GameBalance.Current.Talent(RogueKit.ClassId, talent).MaxRank);
            world.ForceBuild(rogue, build);
            return GameBalance.Current.Talent(RogueKit.ClassId, talents[0]).Values.Has(BalanceKeys.PerRank) ? rogue.Talent(talents[0]) : 0f;
        }

        private void Run(float seconds)
        {
            for (int i = Mathf.RoundToInt(seconds / Step); i > 0; i--) world.Tick(Step);
        }

        private CastResult Use(string id) => world.Use(rogue, rogue.Ability(id), enemy);
        private float Number(string id, string key) => rogue.Number(rogue.Ability(id), key);
        private float Base(string id) => rogue.Amount(rogue.Ability(id), BalanceKeys.Damage);
        private float Lost => enemy.MaxHealth - enemy.Health;
        private float Armor => enemy.Class.Values.GetFraction(BalanceKeys.Armor);
        private float Resistance => enemy.Class.Values.GetFraction(BalanceKeys.Resistance);
        private float Raw(CombatUnit from, CombatUnit to, School school = School.Physical) => world.DealDamage(from, to, 1000f, school, "test", trueDamage: true);
        private static void AreClose(float actual, float expected) => Assert.That(actual, Is.EqualTo(expected).Within(0.5f));
        private Effect Put(CombatUnit from, CombatUnit to, string id, System.Action<Effect> setup)
        {
            var effect = new Effect(id, 60f) { Harmful = true };
            setup(effect);
            world.ApplyEffect(from, to, effect);
            return effect;
        }
        private void Poison() => Put(rogue, enemy, "poison", e => e.DispelType = DispelType.Poison);

        [Test]
        public void EveryKeyAbilityIsUnlockedByItsTalent()
        {
            foreach (AbilityData ability in GameBalance.Current.Abilities.Where(a => a.ClassId == RogueKit.ClassId && !a.IsBase))
            {
                Learn(ability.Id);
                Assert.That(rogue.Abilities.Select(a => a.Id), Does.Contain(ability.Id));
                Assert.That(rogue.Abilities.Count, Is.EqualTo(11));
            }
        }

        // Duelista

        [Test]
        public void FencingHitsHarder()
        {
            float bonus = Learn(RogueTalents.Fencing) / 100f;
            Use(RogueKit.Stab);
            AreClose(Lost, Base(RogueKit.Stab) * (1f + bonus) * (1f - Armor));
        }

        [Test]
        public void ReflexesLowerOnlyPhysicalDamage()
        {
            float less = Learn(RogueTalents.Reflexes) / 100f;
            AreClose(Raw(enemy, rogue), 1000f * (1f + less));
            AreClose(Raw(enemy, rogue, School.Nature), 1000f);
        }

        [Test]
        public void PreciseBlowAndCatFeetAddCritAndSpeed()
        {
            float crit = rogue.CritChance, speed = rogue.BaseSpeed;
            float more = Learn(RogueTalents.PreciseBlow) / 100f;
            Assert.That(rogue.CritChance, Is.EqualTo(crit + more).Within(0.0001f));
            float faster = Learn(RogueTalents.CatFeet) / 100f;
            Assert.That(rogue.BaseSpeed, Is.EqualTo(speed * (1f + faster)).Within(0.001f));
            Assert.That(rogue.CritChance, Is.EqualTo(crit).Within(0.0001f));
        }

        [TestCase(0f, 2)]
        [TestCase(1f, 1)]
        public void OpportunismGivesAPointOnACritical(float rolled, int points)
        {
            Learn(RogueTalents.Opportunism);
            roll = rolled;
            Use(RogueKit.Stab);
            Assert.That(rogue.ComboPoints, Is.EqualTo(points));
        }

        [TestCase(4, false)]
        [TestCase(5, true)]
        public void DuelRhythmNeedsFivePoints(int points, bool gets)
        {
            float bonus = Learn(RogueTalents.DuelRhythm) / 100f, before = rogue.Haste;
            world.AddComboPoints(rogue, points);
            Use(RogueKit.FinalBlow);
            Assert.That(rogue.Haste, Is.EqualTo(before + (gets ? bonus : 0f)).Within(0.0001f));
        }

        [Test]
        public void ColdBloodComesFromCuttingACast()
        {
            float bonus = Learn(RogueTalents.ColdBlood) / 100f;
            Use(RogueKit.DryKick);
            AreClose(Raw(rogue, enemy), 1000f);
            Learn(RogueTalents.ColdBlood);
            world.Use(enemy, enemy.Ability(HunterKit.SteadyShot), rogue);
            Use(RogueKit.DryKick);
            AreClose(Raw(rogue, enemy), 1000f * (1f + bonus));
        }

        [Test]
        public void RiposteStopsOneMeleeAttackAndAnswers()
        {
            float bonus = Learn(RogueTalents.ColdBlood, RogueKit.Riposte) / 100f;
            CombatUnit hound = world.SummonOf(enemy);
            float before = hound.Health;
            Use(RogueKit.Riposte);
            AreClose(world.DealDamage(enemy, rogue, 100f, School.Physical, CombatRules.AutoAttackId, trueDamage: true), 100f);
            AreClose(world.DealDamage(hound, rogue, 100f, School.Physical, CombatRules.AutoAttackId), 0f);
            AreClose(before - hound.Health, Base(RogueKit.Riposte) * (1f + bonus) * (1f - Armor));
            Assert.That(hound.Has(ControlCategory.Disarm), Is.True);
            Run(Step);
            Assert.That(world.DealDamage(hound, rogue, 100f, School.Physical, CombatRules.AutoAttackId), Is.GreaterThan(0f));
        }

        [Test]
        public void RiposteStopsAMeleeControl()
        {
            CombatUnit other = world.AddUnit("Other", RogueKit.ClassId, 2);
            other.Position = new Vector3(0f, 0f, 2f);
            other.Forward = Vector3.back;
            Learn(RogueKit.Riposte);
            Use(RogueKit.Riposte);
            world.Use(other, other.Ability(RogueKit.BlindKnuckle), rogue);
            Assert.That((rogue.CanAct, other.Has(ControlCategory.Disarm)), Is.EqualTo((true, true)));
        }

        [Test]
        public void SteelFlurrySpeedsAttacksAndEnergy()
        {
            Learn(RogueKit.SteelFlurry);
            float interval = rogue.AttackInterval, regen = rogue.ResourceRegen;
            Use(RogueKit.SteelFlurry);
            Assert.That(rogue.AttackInterval, Is.EqualTo(interval / (1f + RogueKit.FlurryAttackSpeed)).Within(0.001f));
            Assert.That(rogue.ResourceRegen, Is.EqualTo(regen * (1f + RogueKit.FlurryRegen)).Within(0.001f));
        }

        [Test]
        public void BladeWaltzHitsFiveTimesAndIsImmune()
        {
            Learn(RogueKit.BladeWaltz);
            Assert.That(Use(RogueKit.BladeWaltz), Is.EqualTo(CastResult.Started));
            AreClose(Raw(enemy, rogue), 0f);
            Assert.That(world.Interrupt(enemy, rogue, 3f), Is.False);
            Run(Number(RogueKit.BladeWaltz, BalanceKeys.Duration) + Step);
            AreClose(Lost, Base(RogueKit.BladeWaltz) * (1f - Armor));
            AreClose(Raw(enemy, rogue), 1000f);
        }

        [Test]
        public void BladeWaltzTakesTurnsAndNeedsSomeoneNear()
        {
            CombatUnit other = world.AddUnit("Other", HunterKit.ClassId, 2);
            other.Position = new Vector3(4f, 0f, 3f);
            world.SummonOf(other).Position = new Vector3(0f, 0f, 50f);
            Learn(RogueKit.BladeWaltz);
            Use(RogueKit.BladeWaltz);
            Run(Number(RogueKit.BladeWaltz, BalanceKeys.Duration) + Step);
            float hit = Base(RogueKit.BladeWaltz) * (1f - Armor) / 5f;
            AreClose(Lost, hit * 3f);
            AreClose(other.MaxHealth - other.Health, hit * 2f);
            Learn(RogueKit.BladeWaltz);
            rogue.Position = new Vector3(0f, 0f, -30f);
            Assert.That(Use(RogueKit.BladeWaltz), Is.EqualTo(CastResult.NotAllowed));
        }

        // Penumbra

        [Test]
        public void StalkingWalksFasterInStealth()
        {
            float bonus = Learn(RogueTalents.Stalking) / 100f;
            Use(RogueKit.Stealth);
            Assert.That(world.MoveSpeed(rogue), Is.EqualTo(rogue.BaseSpeed * (CombatRules.StealthSpeed + bonus)).Within(0.01f));
        }

        [Test]
        public void SurpriseBlowNeedsStealth()
        {
            float bonus = Learn(RogueTalents.SurpriseBlow) / 100f;
            Use(RogueKit.Stealth);
            Use(RogueKit.Stab);
            AreClose(Lost, Base(RogueKit.Stab) * (1f + RogueKit.StabStealthBonus + bonus) * (1f - Armor));
        }

        [Test]
        public void PremeditationGivesPointsAtTheStartAndWhenVanishing()
        {
            int points = (int)Learn(RogueTalents.Premeditation, RogueKit.MidnightVeil);
            Assert.That(rogue.ComboPoints, Is.EqualTo(points));
            Use(RogueKit.ActOfAbsence);
            Assert.That(rogue.ComboPoints, Is.EqualTo(points * 2));
            world.Restart();
            Assert.That(rogue.ComboPoints, Is.EqualTo(points));
            Use(RogueKit.MidnightVeil);
            Assert.That(rogue.ComboPoints, Is.EqualTo(points * 2));
        }

        [Test]
        public void MasterOfDeceitIsSeenFromCloser()
        {
            float less = Learn(RogueTalents.MasterOfDeceit);
            Use(RogueKit.Stealth);
            enemy.Position = new Vector3(0f, 0f, CombatRules.StealthSightDistance + less + 0.1f);
            Assert.That(CombatWorld.CanSee(enemy, rogue), Is.False);
            enemy.Position = new Vector3(0f, 0f, CombatRules.StealthSightDistance + less - 0.1f);
            Assert.That(CombatWorld.CanSee(enemy, rogue), Is.True);
        }

        [Test]
        public void NoTraceStartsWhenStealthEnds()
        {
            float bonus = Learn(RogueTalents.NoTrace) / 100f;
            Use(RogueKit.Stealth);
            Assert.That(rogue.Has(RogueTalents.NoTrace), Is.False);
            Use(RogueKit.ActOfAbsence);
            Assert.That((rogue.IsStealthed, rogue.Has(RogueTalents.NoTrace)), Is.EqualTo((true, false)));
            Use(RogueKit.Stab);
            AreClose(Lost, Base(RogueKit.Stab) * (1f + RogueKit.StabStealthBonus + bonus) * (1f - Armor));
            Run(RogueTalents.NoTraceSeconds + Step);
            Assert.That(rogue.Has(RogueTalents.NoTrace), Is.False);
        }

        [Test]
        public void BlindingPowderDisorients()
        {
            Learn(RogueKit.BlindingPowder);
            Use(RogueKit.BlindingPowder);
            Assert.That(enemy.Has(ControlCategory.Disorient), Is.True);
        }

        [Test]
        public void SleeperNeedsStealthAndKeepsIt()
        {
            Learn(RogueKit.Sleeper);
            Assert.That(Use(RogueKit.Sleeper), Is.EqualTo(CastResult.NotAllowed));
            Use(RogueKit.Stealth);
            Use(RogueKit.Sleeper);
            Assert.That((enemy.Has(ControlCategory.Incapacitate), rogue.IsStealthed), Is.EqualTo((true, true)));
        }

        [Test]
        public void MidnightVeilHidesAlliesFromOutside()
        {
            CombatUnit ally = world.AddUnit("Ally", HunterKit.ClassId, 1);
            ally.Position = new Vector3(3f, 0f, 0f);
            Learn(RogueKit.MidnightVeil);
            float radius = Number(RogueKit.MidnightVeil, BalanceKeys.Radius);
            Use(RogueKit.MidnightVeil);
            Run(Step);
            Assert.That((rogue.IsStealthed, ally.IsStealthed), Is.EqualTo((true, true)));
            // Close, in front and with the rogue marked, but outside.
            enemy.Position = new Vector3(0f, 0f, radius + 0.5f);
            rogue.Position = new Vector3(0f, 0f, radius - 0.5f);
            Put(enemy, rogue, "mark", e => e.Marks = true);
            Assert.That(CombatWorld.CanTarget(enemy, rogue), Is.False);
            enemy.Position = new Vector3(0f, 0f, radius - 1.5f);
            enemy.Forward = Vector3.forward;
            Assert.That(CombatWorld.CanTarget(enemy, rogue), Is.True);
            // An attack shows it only for a moment.
            Run(world.GlobalCooldownLeft(rogue) + Step);
            rogue.Forward = Vector3.back;
            Assert.That(Use(RogueKit.Stab), Is.EqualTo(CastResult.Started));
            Assert.That(rogue.IsStealthed, Is.False);
            Run(0.4f);
            Assert.That(rogue.IsStealthed, Is.True);
            Run(Number(RogueKit.MidnightVeil, BalanceKeys.Duration));
            Assert.That((rogue.IsStealthed, ally.IsStealthed), Is.EqualTo((false, false)));
        }

        // Ponzoña

        [Test]
        public void CoatedBladesPoisonOnEachAttackAndRenew()
        {
            float total = Learn(RogueTalents.CoatedBlades) * rogue.Power;
            world.DealDamage(rogue, enemy, 100f, School.Physical, CombatRules.AutoAttackId);
            Run(3f);
            world.DealDamage(rogue, enemy, 100f, School.Physical, CombatRules.AutoAttackId);
            Assert.That(enemy.Effects.Count(e => e.Id == RogueTalents.CoatedBlades), Is.EqualTo(1));
            enemy.Health = enemy.MaxHealth;
            Run(RogueTalents.CoatedBladesSeconds + Step);
            AreClose(Lost, total * (1f - Resistance));
            Assert.That(enemy.IsPoisonedBy(rogue), Is.False);
        }

        [TestCase(false, 1f)]
        [TestCase(true, 2f)]
        public void ChemistryDoublesOnTheControlled(bool stunned, float times)
        {
            float bonus = Learn(RogueTalents.Chemistry) / 100f;
            if (stunned) Put(rogue, enemy, "stun", e => e.Control = ControlCategory.Stun);
            Put(rogue, enemy, "bleed", e =>
            {
                e.DispelType = DispelType.Bleed;
                e.PeriodicDamage = 60000f;
            });
            Run(1f + Step);
            AreClose(Lost, 1000f * (1f + bonus * times) * (1f - Armor));
        }

        [Test]
        public void NumbingPoisonAndCorrosiveToxinNeedPoison()
        {
            float slow = Learn(RogueTalents.NumbingPoison, RogueTalents.CorrosiveToxin) / 100f, wound = rogue.Talent(RogueTalents.CorrosiveToxin) / 100f;
            enemy.Health = 1000f;
            Assert.That(world.MoveSpeed(enemy), Is.EqualTo(enemy.BaseSpeed).Within(0.001f));
            AreClose(world.Heal(enemy, enemy, 1000f, "test"), 1000f);
            Poison();
            Assert.That(world.MoveSpeed(enemy), Is.EqualTo(enemy.BaseSpeed * (1f + slow)).Within(0.001f));
            AreClose(world.Heal(enemy, enemy, 1000f, "test"), 1000f * (1f + wound));
        }

        [Test]
        public void BlackBloodHurtsWhoeverDispels()
        {
            float damage = Learn(RogueTalents.BlackBlood) * rogue.Power;
            Poison();
            Assert.That(world.Dispel(enemy, DispelType.Poison), Is.EqualTo(1));
            AreClose(Lost, damage * (1f - Resistance));
        }

        [Test]
        public void MetabolismAddsEnergy()
        {
            float before = rogue.ResourceRegen, more = Learn(RogueTalents.Metabolism);
            Assert.That(rogue.ResourceRegen, Is.EqualTo(before + more).Within(0.001f));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void BoilNeedsPoison(bool poisoned)
        {
            float bonus = Learn(RogueTalents.Boil) / 100f;
            if (poisoned) Poison();
            world.AddComboPoints(rogue, 3);
            Use(RogueKit.FinalBlow);
            AreClose(Lost, Base(RogueKit.FinalBlow) * 3f * (1f + (poisoned ? bonus : 0f)) * (1f - Armor));
        }

        [Test]
        public void PoisonedDartHitsSlowsAndGivesAPoint()
        {
            Learn(RogueKit.PoisonedDart);
            enemy.Position = new Vector3(0f, 0f, 25f);
            Use(RogueKit.PoisonedDart);
            AreClose(Lost, Base(RogueKit.PoisonedDart) * (1f - Resistance));
            Assert.That((rogue.ComboPoints, enemy.IsPoisonedBy(rogue)), Is.EqualTo((1, true)));
            Assert.That(world.MoveSpeed(enemy), Is.EqualTo(enemy.BaseSpeed * (1f - RogueKit.DartSlow)).Within(0.01f));
        }

        [Test]
        public void SilentNooseNeedsTheBackOrStealth()
        {
            Learn(RogueKit.SilentNoose, RogueTalents.ColdBlood);
            Assert.That(Use(RogueKit.SilentNoose), Is.EqualTo(CastResult.NotAllowed));
            enemy.Forward = Vector3.forward;
            Assert.That(Use(RogueKit.SilentNoose), Is.EqualTo(CastResult.Started));
            Assert.That((enemy.Has(ControlCategory.Silence), rogue.Has(RogueTalents.ColdBlood)), Is.EqualTo((true, true)));
            Run(RogueKit.NooseSilence + Step);
            Assert.That((enemy.Has(ControlCategory.Silence), enemy.Has(RogueKit.SilentNoose)), Is.EqualTo((false, true)));
            Learn(RogueKit.SilentNoose);
            enemy.Forward = Vector3.back;
            world.ApplyEffect(rogue, rogue, new Effect(RogueKit.Stealth, 9f) { Stealth = true });
            enemy.Health = enemy.MaxHealth;
            Run(9f);
            world.ApplyEffect(rogue, rogue, new Effect(RogueKit.Stealth, 9f) { Stealth = true });
            enemy.Health = enemy.MaxHealth;
            Assert.That(Use(RogueKit.SilentNoose), Is.EqualTo(CastResult.Started));
            Run(Number(RogueKit.SilentNoose, BalanceKeys.Duration) + Step);
            AreClose(Lost, Base(RogueKit.SilentNoose) * (1f - Armor));
        }

        [Test]
        public void DeathBloomBurstsWhatIsLeftAndStartsOver()
        {
            Learn(RogueKit.DeathBloom);
            Assert.That(Use(RogueKit.DeathBloom), Is.EqualTo(CastResult.NotAllowed));
            world.AddComboPoints(rogue, 5);
            Use(RogueKit.LaceratingCut);
            float total = Base(RogueKit.LaceratingCut) * 5f * (1f - Armor), duration = Number(RogueKit.LaceratingCut, BalanceKeys.Duration);
            Run(duration / 2f);
            Use(RogueKit.DeathBloom);
            AreClose(Lost, total);
            Run(duration + Step);
            AreClose(Lost, total * 2f);
        }
    }
}
