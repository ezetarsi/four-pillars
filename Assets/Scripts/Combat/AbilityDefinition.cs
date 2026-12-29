using System;
using FourPillars.Core;
using UnityEngine;

namespace FourPillars.Combat
{
    /// <summary>One use of an ability, as its behaviour sees it.</summary>
    public sealed class AbilityUse
    {
        public CombatWorld World { get; internal set; }
        public AbilityDefinition Ability { get; internal set; }
        public CombatUnit Caster { get; internal set; }
        /// <summary>The caster itself on a self ability. Null on a ground one.</summary>
        public CombatUnit Target { get; internal set; }
        public Vector3 Point { get; internal set; }
        /// <summary>Pulses of a channel. 1 when it is not one.</summary>
        public int PulseCount { get; internal set; } = 1;
        /// <summary>The caster was in stealth when it started.</summary>
        public bool FromStealth { get; internal set; }

        /// <summary>Who the last pulse hit, for the ones that jump around.</summary>
        internal CombatUnit LastHit;

        /// <summary>A number of this ability for this caster.</summary>
        public float Number(string key) => Caster.Number(Ability, key);

        /// <summary>Damage, healing or absorb of the whole ability.</summary>
        public float Amount(string kind) => Caster.Amount(Ability, kind);

        public float Damage => Ability.DamageOf(Caster);

        /// <summary>Hits the target with the ability's damage. In a channel, with one pulse of it.</summary>
        public float Hit(float multiplier = 1f) =>
            World.DealDamage(Caster, Target, Damage * multiplier / PulseCount, Ability.School, Ability.Id, Ability.ModifiersOf(Caster, FromStealth));

        /// <summary>Puts an effect on the target.</summary>
        public bool Apply(Effect effect) => World.ApplyEffect(Caster, Target, effect);
    }

    /// <summary>How an ability behaves. Its numbers are in balance.json.</summary>
    public sealed class AbilityDefinition
    {
        public AbilityData Data { get; }
        public string Id => Data.Id;

        public School School = School.None;
        public TargetKind Target = TargetKind.Enemy;
        public bool OffGlobalCooldown;
        public bool CastWhileMoving;
        /// <summary>Uses the duration as a channel with pulses instead of a cast time.</summary>
        public bool Channeled;
        /// <summary>Not usable while disarmed.</summary>
        public bool WeaponAttack;
        /// <summary>Moves the caster, so roots stop it.</summary>
        public bool Moves;
        /// <summary>Using it on an enemy does not reveal the caster.</summary>
        public bool KeepsStealth;
        /// <summary>On an enemy, without having to look at it.</summary>
        public bool AnyFacing;
        /// <summary>Its damage is for each combo point spent.</summary>
        public bool PerComboPoint;
        /// <summary>Its damage comes little by little, from an effect of this type.</summary>
        public DispelType? OverTime;
        /// <summary>A longer effect does more damage, not the same one more slowly.</summary>
        public bool KeepsItsRate;
        /// <summary>The summon does the damage.</summary>
        public bool BySummon;
        /// <summary>Part of its own health that it heals, as a fraction.</summary>
        public float HealthHealed;
        /// <summary>What it changes in its own hits. The second one is whether it comes from stealth.</summary>
        public Func<CombatUnit, bool, DamageModifiers> HitModifiers;
        /// <summary>Its cooldown does not start.</summary>
        public Func<AbilityUse, bool> SkipsCooldown;
        /// <summary>Extra requirement, checked before starting.</summary>
        public Func<AbilityUse, bool> Condition;
        /// <summary>Runs when a channel starts.</summary>
        public Action<AbilityUse> ChannelStarted;
        /// <summary>Runs when the cast ends, at once if instant, or on each pulse of a channel.</summary>
        public Action<AbilityUse> Resolve;

        public AbilityDefinition(AbilityData data) => Data = data;

        public bool HasDamage => Data.Values.Has(BalanceKeys.Damage) || Data.Values.Has(BalanceKeys.Damage + BalanceKeys.PowerSuffix);

        /// <summary>Of the whole ability, or for each combo point, before any bonus.</summary>
        public float DamageOf(CombatUnit caster) => caster.Amount(this, BalanceKeys.Damage)
            * (KeepsItsRate ? caster.Number(this, BalanceKeys.Duration) / Data.Values.Get(BalanceKeys.Duration) : 1f);

        internal DamageModifiers ModifiersOf(CombatUnit caster, bool fromStealth) => HitModifiers?.Invoke(caster, fromStealth) ?? default;
    }
}
