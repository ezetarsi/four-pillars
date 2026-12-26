using System;
using FourPillars.Core;

namespace FourPillars.Combat
{
    /// <summary>
    /// A temporary state on a unit. Percentages are fractions. Effects of the same kind add up.
    /// Applying it again from the same source replaces the previous one.
    /// </summary>
    public sealed class Effect
    {
        public readonly string Id;
        /// <summary>Seconds. Diminishing returns shorten it on a control.</summary>
        public float Duration;
        public bool Harmful;
        public DispelType DispelType = DispelType.Physical;
        public ControlCategory? Control;

        public float Slow;
        public float SpeedBonus;
        public float DamageBonus;
        /// <summary>Bonus of a talent that depends on a condition. These share a limit.</summary>
        public float ConditionalTalentBonus;
        /// <summary>Less damage taken. Negative is more.</summary>
        public float DamageReduction;
        public float HealingReduction;
        public float HasteBonus;
        public float AttackSpeedBonus;
        public float ResourceRegenBonus;
        /// <summary>Meters added to attacks and abilities on an enemy.</summary>
        public float RangeBonus;
        /// <summary>The target stays visible even in stealth.</summary>
        public bool Marks;
        /// <summary>Seen even in stealth, without being a mark.</summary>
        public bool Reveals;
        /// <summary>Cannot enter stealth.</summary>
        public bool BlocksStealth;
        /// <summary>The next harmful spell or control goes to the summon.</summary>
        public bool Redirects;
        /// <summary>Nobody outside this area can see or target the unit.</summary>
        public Zone Veil;
        /// <summary>Stops the next melee attack and runs with whoever made it.</summary>
        public Action<CombatUnit> Parried;
        internal bool ParryUsed;
        /// <summary>Hides the unit until it is hit or attacks.</summary>
        public bool Stealth;
        /// <summary>Seconds from the start in which damage does not end the stealth.</summary>
        public float StealthHolds;
        /// <summary>Damage left to absorb.</summary>
        public float Absorb;

        public bool ImmuneToDamage;
        public bool ImmuneToSpells;
        public bool ImmuneToControl;

        /// <summary>Total over the whole duration, before modifiers.</summary>
        public float PeriodicDamage, PeriodicHealing;
        public float TickInterval = CombatRules.DefaultTickInterval;
        public School School = School.Physical;

        /// <summary>Runs when it ends for any reason except the death of the unit.</summary>
        public Action<Effect> Ended;

        public CombatUnit Source { get; internal set; }
        public CombatUnit Target { get; internal set; }
        public double StartedAt { get; internal set; }
        public double EndsAt { get; internal set; }
        public bool Active { get; internal set; }

        internal int TicksDone, TickCount;
        internal float DamageSinceStart;
        /// <summary>Fixed when it starts, so renewing it does not change what each tick does.</summary>
        internal float DamagePerTick, HealingPerTick;

        /// <summary>Key of the ability or talent it comes from.</summary>
        public static string KeyOf(string id) => id.Split(PartSeparator)[0];
        /// <summary>For the second effect of the same ability: key, separator, name.</summary>
        public const char PartSeparator = '/';

        public Effect(string id, float duration)
        {
            Id = id;
            Duration = duration;
        }

        /// <summary>The unit cannot act nor move freely.</summary>
        public bool Incapacitates => Control == ControlCategory.Stun || Control == ControlCategory.Incapacitate || Control == ControlCategory.Disorient;

        internal bool IsPoisonOrBleed => Harmful && (DispelType == DispelType.Poison || DispelType == DispelType.Bleed);

        internal bool BrokenByDamage(float maxHealth)
        {
            switch (Control)
            {
                case ControlCategory.Incapacitate: return DamageSinceStart > 0f;
                case ControlCategory.Disorient: return DamageSinceStart >= maxHealth * CombatRules.DisorientBreakDamage;
                case ControlCategory.Root: return DamageSinceStart >= maxHealth * CombatRules.RootBreakDamage;
                default: return false;
            }
        }
    }
}
