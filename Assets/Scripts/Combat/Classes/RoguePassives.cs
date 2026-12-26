using FourPillars.Core;

namespace FourPillars.Combat
{
    /// <summary>Rogue talents with an effect of their own.</summary>
    internal sealed class RoguePassives : ClassPassives
    {
        public override void Setup(CombatUnit unit)
        {
            unit.CritBonus = unit.Talent(RogueTalents.PreciseBlow) / 100f;
            unit.SpeedBonus = unit.Talent(RogueTalents.CatFeet) / 100f;
            unit.PhysicalReduction = -unit.Talent(RogueTalents.Reflexes) / 100f;
            unit.RegenBonus = unit.Talent(RogueTalents.Metabolism);
            unit.DetectionBonus = unit.Talent(RogueTalents.MasterOfDeceit);
        }

        public override void RoundStarted(CombatWorld world, CombatUnit unit) => Premeditate(world, unit);

        public override void ModifyHit(CombatWorld world, CombatUnit unit, in Hit hit, ref DamageModifiers modifiers)
        {
            CombatUnit target = hit.Target;
            if (hit.Id == RogueKit.Stab || hit.Id == RogueKit.FinalBlow) modifiers.Bonus += unit.Talent(RogueTalents.Fencing) / 100f;
            if (hit.Id == RogueKit.FinalBlow && target.IsPoisoned) modifiers.ConditionalTalentBonus += unit.Talent(RogueTalents.Boil) / 100f;
            if (hit.From?.DispelType != DispelType.Poison && hit.From?.DispelType != DispelType.Bleed) return;
            float chemistry = unit.Talent(RogueTalents.Chemistry) / 100f;
            modifiers.Bonus += chemistry;
            if (target.Has(ControlCategory.Stun) || target.Has(ControlCategory.Silence) || target.Has(ControlCategory.Disorient))
                modifiers.ConditionalTalentBonus += chemistry;
        }

        public override void HitDone(CombatWorld world, CombatUnit unit, in Hit hit, bool critical)
        {
            if (hit.Id == RogueKit.Stab && critical)
            {
                float chance = unit.Talent(RogueTalents.Opportunism) / 100f;
                if (chance > 0f && world.Roll(chance)) world.AddComboPoints(unit, 1);
            }
            if (!hit.IsAutoAttack) return;
            float poison = unit.Talent(RogueTalents.CoatedBlades) * unit.Power;
            if (poison <= 0f || world.Renew(unit, hit.Target, RogueTalents.CoatedBlades, RogueTalents.CoatedBladesSeconds)) return;
            world.ApplyEffect(unit, hit.Target, new Effect(RogueTalents.CoatedBlades, RogueTalents.CoatedBladesSeconds)
            {
                Harmful = true,
                School = School.Nature,
                DispelType = DispelType.Poison,
                PeriodicDamage = poison
            });
        }

        public override float SlowOn(CombatUnit unit, CombatUnit target) =>
            target.IsPoisonedBy(unit) ? -unit.Talent(RogueTalents.NumbingPoison) / 100f : 0f;

        public override float HealingReductionOn(CombatUnit unit, CombatUnit target) =>
            target.IsPoisonedBy(unit) ? -unit.Talent(RogueTalents.CorrosiveToxin) / 100f : 0f;

        public override void PoisonDispelled(CombatWorld world, CombatUnit unit, CombatUnit by)
        {
            float damage = unit.Talent(RogueTalents.BlackBlood) * unit.Power;
            if (damage > 0f && by.Team != unit.Team) world.DealDamage(unit, by, damage, School.Nature, RogueTalents.BlackBlood);
        }

        internal static void Premeditate(CombatWorld world, CombatUnit unit) =>
            world.AddComboPoints(unit, (int)unit.Talent(RogueTalents.Premeditation));
    }

    /// <summary>Keys of the Rogue talents that code asks for, and the numbers that are only in their text.</summary>
    public static class RogueTalents
    {
        // Ponzoña
        public const string CoatedBlades = "filos-untados";
        public const string Chemistry = "quimica";
        public const string NumbingPoison = "veneno-entumecedor";
        public const string CorrosiveToxin = "toxina-corrosiva";
        public const string BlackBlood = "sangre-negra";
        public const string Metabolism = "metabolismo";
        public const string Boil = "hervor";
        // Duelista
        public const string Fencing = "esgrima";
        public const string Reflexes = "reflejos";
        public const string PreciseBlow = "golpe-preciso";
        public const string CatFeet = "pies-de-gato";
        public const string Opportunism = "oportunismo";
        public const string DuelRhythm = "ritmo-de-duelo";
        public const string ColdBlood = "sangre-fria";
        // Penumbra
        public const string Stalking = "acecho";
        public const string SurpriseBlow = "golpe-sorpresa";
        public const string Premeditation = "premeditacion";
        public const string MasterOfDeceit = "maestro-del-engano";
        public const string NoTrace = "sin-rastro";

        public const float CoatedBladesSeconds = 6f;
        public const float DuelRhythmSeconds = 8f;
        public const float ColdBloodSeconds = 4f;
        public const float NoTraceSeconds = 6f;
    }
}
