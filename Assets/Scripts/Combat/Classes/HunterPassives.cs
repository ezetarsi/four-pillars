using FourPillars.Core;

namespace FourPillars.Combat
{
    /// <summary>Hunter talents with an effect of their own.</summary>
    internal sealed class HunterPassives : ClassPassives
    {
        public override void Setup(CombatUnit unit)
        {
            if (unit.Owner != null)
            {
                unit.HealthBonus = unit.Talent(HunterTalents.ThickFur) / 100f;
                unit.SpeedBonus = unit.Talent(HunterTalents.HuntingSpeed) / 100f;
                return;
            }
            unit.CritBonus = unit.Talent(HunterTalents.SharpSight) / 100f;
            unit.RangeBonus = unit.Talent(HunterTalents.LongArrow);
        }

        public override void Tick(CombatWorld world, CombatUnit unit)
        {
            int rank = unit.TalentRank(HunterTalents.Loyalty);
            if (rank == 0 || unit.IsDead) return;
            foreach (CombatUnit hound in world.Units)
                if (hound.Owner == unit && hound.IsDead && world.Now - hound.DiedAt >= HunterTalents.LoyaltySeconds(rank))
                    world.Revive(hound);
        }

        public override void ModifyHit(CombatWorld world, CombatUnit unit, in Hit hit, ref DamageModifiers modifiers)
        {
            CombatUnit target = hit.Target;
            if (hit.Source != unit)
            {
                if (target.IsSlowed || target.Has(ControlCategory.Root) || target.Has(ControlCategory.Stun))
                    modifiers.Bonus += unit.Talent(HunterTalents.Fangs) / 100f;
            }
            else
            {
                if (hit.Id == HunterKit.SteadyShot || hit.Id == HunterKit.PiercingArrow) modifiers.Bonus += unit.Talent(HunterTalents.SteadyHand) / 100f;
                if (hit.From?.DispelType == DispelType.Poison) modifiers.Bonus += unit.Talent(HunterTalents.Toxins) / 100f;
                if (world.SummonOf(unit) != null) modifiers.ConditionalTalentBonus += unit.Talent(HunterTalents.Bond) / 100f;
                if (hit.From == null && hit.School == School.Physical && IsExposed(world, unit, target))
                    modifiers.MitigationIgnored += unit.Talent(HunterTalents.WeakSpot) / 100f;
                if (world.Now - unit.LastMovedAt >= HunterTalents.CalmSeconds) modifiers.ConditionalTalentBonus += unit.Talent(HunterTalents.Calm) / 100f;
                if (target.Health < target.MaxHealth * HunterTalents.FinisherHealth) modifiers.ConditionalTalentBonus += unit.Talent(HunterTalents.Finisher) / 100f;
            }
            if (target.Find(HunterTalents.PatientHunter, unit) != null) modifiers.ConditionalTalentBonus += unit.Talent(HunterTalents.PatientHunter) / 100f;
        }

        /// <summary>Marked, rooted or in one of its traps.</summary>
        private static bool IsExposed(CombatWorld world, CombatUnit unit, CombatUnit target) => target.IsMarked || target.Has(ControlCategory.Root)
            || target.Find(HunterKit.FrostTrap, unit) != null || target.Find(HunterKit.SpikeTrap, unit) != null;
    }

    /// <summary>Keys of the Hunter talents that code asks for, and the numbers that are only in their text.</summary>
    public static class HunterTalents
    {
        // Manada
        public const string Fangs = "colmillos";
        public const string ThickFur = "pelaje-grueso";
        public const string Bond = "vinculo";
        public const string HuntingSpeed = "velocidad-de-caza";
        public const string SharedFrenzy = "frenesi-compartido";
        public const string Loyalty = "lealtad";
        public const string Tracking = "rastreo";
        // Puntería
        public const string SteadyHand = "pulso-firme";
        public const string SharpSight = "vista-aguda";
        public const string LongArrow = "flecha-larga";
        public const string WeakSpot = "punto-debil";
        public const string Calm = "calma";
        public const string Finisher = "remate";
        // Trampero
        public const string Toxins = "toxinas";
        public const string Ingenuity = "ingenio";
        public const string HiddenTraps = "trampas-ocultas";
        public const string Camouflage = "camuflaje";
        public const string WeakeningPoison = "veneno-debilitante";
        public const string Antidote = "antidoto";
        public const string PatientHunter = "cazador-paciente";

        public const float FrenzySeconds = 8f;
        public const float CalmSeconds = 2f;
        public const float FinisherHealth = 0.3f;
        public const float PatientHunterSeconds = 6f;

        /// <summary>20, 15 or 10 seconds.</summary>
        public static float LoyaltySeconds(int rank) => 25f - 5f * rank;
    }
}
