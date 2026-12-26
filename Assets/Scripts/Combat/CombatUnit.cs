using System;
using System.Collections.Generic;
using FourPillars.Core;
using UnityEngine;

namespace FourPillars.Combat
{
    /// <summary>A cast or channel in progress.</summary>
    public sealed class Cast
    {
        public AbilityUse Use { get; internal set; }
        public AbilityDefinition Ability => Use.Ability;
        public double StartedAt { get; internal set; }
        public double EndsAt { get; internal set; }
        internal int PulsesDone;
    }

    /// <summary>State of one fighter. CombatWorld changes it; the rest of the game reads it.</summary>
    public sealed class CombatUnit
    {
        internal readonly List<Effect> effects = new List<Effect>();
        internal readonly Dictionary<string, double> cooldowns = new Dictionary<string, double>();
        internal readonly double[] schoolLocks = new double[Enum.GetValues(typeof(School)).Length];
        internal readonly DiminishingReturns diminishing;
        internal double globalCooldownEndsAt, nextAttackAt;
        internal AbilityUse queued;
        internal bool dying;

        private readonly Values stats;

        public string Name { get; }
        public ClassData Class { get; }
        public int Team { get; }

        // Set by whoever moves the unit.
        public Vector3 Position;
        public Vector3 Forward = Vector3.forward;
        /// <summary>Walking or in the air: cancels casts.</summary>
        public bool IsMoving;

        public CombatUnit Target;
        /// <summary>Turn to the target by itself when using an ability or attacking.</summary>
        public bool AutoFace = true;

        public float MaxHealth { get; }
        public float Health { get; internal set; }
        public float MaxResource { get; }
        public float Resource { get; internal set; }
        public bool IsDead { get; internal set; }
        public Cast Cast { get; internal set; }
        public IReadOnlyList<Effect> Effects => effects;

        internal CombatUnit(string name, ClassData data, int team, Balance balance)
        {
            Name = name;
            Class = data;
            Team = team;
            stats = data.Values;
            diminishing = new DiminishingReturns(balance);
            MaxHealth = Health = stats.Get(BalanceKeys.Health);
            MaxResource = Resource = stats.Get(BalanceKeys.MaxResource);
        }

        public float Power => stats.Get(BalanceKeys.Power);
        public float CritChance => stats.GetFraction(BalanceKeys.CritChance);
        public float Haste => stats.GetFraction(BalanceKeys.Haste) + Sum(e => e.HasteBonus);
        public float BaseSpeed => stats.Get(BalanceKeys.MoveSpeed);
        public float AttackRange => stats.Get(BalanceKeys.AttackRange);
        public float AttackDamage => stats.Get(BalanceKeys.AttackDamage);
        public float ResourceRegen => stats.Get(BalanceKeys.ResourceRegen) * (1f + Sum(e => e.ResourceRegenBonus));
        public float AttackInterval =>
            CombatMath.WithHaste(stats.Get(BalanceKeys.AttackInterval), Haste) / (1f + Sum(e => e.AttackSpeedBonus));

        public bool CanAct => !IsDead && !effects.Exists(e => e.Incapacitates);
        public bool CanMove => CanAct && !Has(ControlCategory.Root);

        public bool Has(ControlCategory category) => effects.Exists(e => e.Control == category);
        public bool Has(string effectId) => effects.Exists(e => e.Id == effectId);
        public Effect Find(string effectId, CombatUnit source = null) =>
            effects.Find(e => e.Id == effectId && (source == null || e.Source == source));

        /// <summary>Every number of an ability goes through here, so talents have one place to change them. Undefined is zero.</summary>
        public float Number(AbilityDefinition ability, string key) => ability.Data.Values.TryGet(key, out float value) ? value : 0f;

        public float Amount(AbilityDefinition ability, string kind) => CombatMath.BaseAmount(ability.Data, kind, Power);

        internal float Mitigation(School school) =>
            stats.GetFraction(school == School.Physical ? BalanceKeys.Armor : BalanceKeys.Resistance);

        internal float Sum(Func<Effect, float> field)
        {
            float total = 0f;
            foreach (Effect effect in effects) total += field(effect);
            return total;
        }
    }
}
