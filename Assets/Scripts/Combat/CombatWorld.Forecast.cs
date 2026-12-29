using FourPillars.Core;
using UnityEngine;

namespace FourPillars.Combat
{
    /// <summary>What an ability would do right now, with each number that takes part.</summary>
    public readonly struct DamageForecast
    {
        /// <summary>Base damage: Flat plus Coefficient times Power, for the whole ability or for each combo point.</summary>
        public readonly float Flat, Coefficient, Power, Base;
        /// <summary>With the bonuses of now, before the defenses of the target.</summary>
        public readonly float Boosted;
        /// <summary>What the target would take, or the same as Boosted without one.</summary>
        public readonly float Done;
        public readonly float Critical, CritChance, CritMultiplier;
        /// <summary>Part of the damage that the target stops with its Armor or Resistance.</summary>
        public readonly float Mitigation;
        public readonly bool HasTarget;

        internal DamageForecast(float flat, float coefficient, float power, float baseAmount, float boosted, float done, float critical, float critChance, float mitigation, bool hasTarget)
        {
            Flat = flat;
            Coefficient = coefficient;
            Power = power;
            Base = baseAmount;
            Boosted = boosted;
            Done = done;
            Critical = critical;
            CritChance = critChance;
            CritMultiplier = done > 0f ? critical / done : 0f;
            Mitigation = mitigation;
            HasTarget = hasTarget;
        }
    }

    public sealed partial class CombatWorld
    {
        // Someone without effects or defenses, to know the damage without a target.
        private CombatUnit nobody;

        /// <summary>The damage of an ability with the same formula as a real hit. It changes nothing.</summary>
        /// <param name="target">Null for none.</param>
        /// <returns>False if the ability does no damage of its own.</returns>
        public bool TryForecast(CombatUnit caster, AbilityDefinition ability, CombatUnit target, out DamageForecast forecast)
        {
            forecast = default;
            if (!ability.HasDamage) return false;
            CombatUnit source = ability.BySummon ? SummonOf(caster) ?? caster : caster;
            Effect from = ability.OverTime is DispelType type ? new Effect(ability.Id, 1f) { Harmful = true, School = ability.School, DispelType = type } : null;
            // The orders to a summon have no school, but its bite does.
            School school = ability.School == School.None ? School.Physical : ability.School;
            nobody ??= new CombatUnit("", caster.Class, 0, balance);
            DamageModifiers modifiers = ability.ModifiersOf(caster, caster.IsStealthed);
            AddBonuses(new Hit(source, target ?? nobody, ability.Id, school, from), ref modifiers);

            ability.Data.Values.TryGet(BalanceKeys.Damage, out float flat);
            ability.Data.Values.TryGet(BalanceKeys.Damage + BalanceKeys.PowerSuffix, out float coefficient);
            float baseAmount = ability.DamageOf(caster);
            DamageModifiers bare = modifiers;
            bare.Mitigation = bare.Reduction = 0f;
            float boosted = Math.Damage(baseAmount, bare), done = target == null ? boosted : Math.Damage(baseAmount, modifiers);
            DamageModifiers critical = target == null ? bare : modifiers;
            critical.Critical = true;
            float mitigation = target == null ? 0f : modifiers.Mitigation * (1f - Mathf.Clamp01(modifiers.MitigationIgnored));
            forecast = new DamageForecast(flat, coefficient, caster.Power, baseAmount, boosted, done, Math.Damage(baseAmount, critical), source.CritChance, mitigation, target != null);
            return true;
        }
    }
}
