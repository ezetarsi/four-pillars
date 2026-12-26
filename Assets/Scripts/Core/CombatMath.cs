using System;

namespace FourPillars.Core
{
    /// <summary>What changes one hit. Every field is a fraction: 0.2 is 20 %.</summary>
    public struct DamageModifiers
    {
        /// <summary>Sum of the attacker's damage bonuses, without the conditional talent ones.</summary>
        public float Bonus;
        /// <summary>Sum of the talent bonuses that depend on a condition. Capped apart, then added to Bonus.</summary>
        public float ConditionalTalentBonus;
        /// <summary>Armor or Resistance of the target, as balance.json gives it. Zero for true damage.</summary>
        public float Mitigation;
        /// <summary>Part of that mitigation the hit ignores.</summary>
        public float MitigationIgnored;
        /// <summary>Sum of the target's other damage reductions.</summary>
        public float Reduction;
        public bool Critical;
    }

    /// <summary>
    /// Combat formulas. Nothing here is random: whoever calls rolls the critical.
    /// Amounts are not rounded.
    /// </summary>
    public sealed class CombatMath
    {
        // Rules of the design manual that balance.json does not carry yet.
        public const float MaxReduction = 0.75f;
        public const float MaxConditionalTalentBonus = 0.30f;

        private readonly Values general;
        private readonly float critMultiplier, maxMitigation, minimumSpeed, globalCooldown, globalCooldownMinimum;

        public CombatMath(Balance balance)
        {
            general = balance.General;
            critMultiplier = general.GetFraction(BalanceKeys.CritMultiplier);
            maxMitigation = general.GetFraction(BalanceKeys.MaxMitigation);
            minimumSpeed = general.GetFraction(BalanceKeys.MinimumSpeed);
            globalCooldown = general.Get(BalanceKeys.GlobalCooldown);
            globalCooldownMinimum = general.Get(BalanceKeys.GlobalCooldownMinimum);
        }

        /// <summary>Flat amount plus coefficient times Power, for Damage, Healing or Absorb. For an effect over time, the total.</summary>
        public static float BaseAmount(AbilityData ability, string kind, float power)
        {
            bool hasFlat = ability.Values.TryGet(kind, out float flat);
            bool hasCoefficient = ability.Values.TryGet(kind + BalanceKeys.PowerSuffix, out float coefficient);
            if (!hasFlat && !hasCoefficient)
                throw new InvalidOperationException($"'{ability.ClassId}/{ability.Id}' has no '{kind}' in balance.json.");
            return flat + coefficient * power;
        }

        public float Damage(float baseAmount, in DamageModifiers m)
        {
            float bonus = m.Bonus + Math.Min(m.ConditionalTalentBonus, MaxConditionalTalentBonus);
            float mitigation = Math.Min(m.Mitigation, maxMitigation) * (1f - Clamp01(m.MitigationIgnored));
            float reduction = Math.Min(m.Reduction, MaxReduction);
            return Math.Max(0f, baseAmount * (1f + bonus) * Crit(m.Critical) * (1f - mitigation) * (1f - reduction));
        }

        /// <param name="tide">Healing removed by the Crimson Tide, as a fraction.</param>
        /// <param name="wound">Healing removed by wounds on the target, as a fraction.</param>
        public float Healing(float baseAmount, float bonus, bool critical, float tide, float wound) =>
            Math.Max(0f, baseAmount * (1f + bonus) * Crit(critical) * (1f - Clamp01(tide)) * (1f - Clamp01(wound)));

        /// <summary>The Crimson Tide does not reduce shields.</summary>
        public static float Absorb(float baseAmount, float bonus) => Math.Max(0f, baseAmount * (1f + bonus));

        /// <summary>Casts and auto attacks. Effects over time do not use Haste.</summary>
        public static float WithHaste(float seconds, float haste) => seconds / (1f + haste);

        public float GlobalCooldown(float haste) => Math.Max(globalCooldownMinimum, WithHaste(globalCooldown, haste));

        /// <param name="slow">Total slow on the unit, as a fraction. It never leaves less than the minimum speed.</param>
        public float MoveSpeed(float speed, float slow) => speed * Math.Max(minimumSpeed, 1f - Math.Max(0f, slow));

        /// <summary>Healing removed by the Crimson Tide, as a fraction. It grows in steps of 1 %.</summary>
        /// <param name="mode">"1v1", "2v2" or "3v3". Without numbers of its own, a mode uses the general ones.</param>
        public float Tide(string mode, float combatSeconds)
        {
            float elapsed = combatSeconds - ForMode(BalanceKeys.TideStart, mode);
            if (elapsed <= 0f) return 0f;
            return Clamp01((float)Math.Floor(elapsed * ForMode(BalanceKeys.TideRate, mode) / 60f) / 100f);
        }

        private float ForMode(string key, string mode) =>
            general.TryGet(key + "_" + mode, out float value) ? value : general.Get(key);

        private float Crit(bool critical) => critical ? critMultiplier : 1f;
        private static float Clamp01(float value) => Math.Max(0f, Math.Min(1f, value));
    }
}
