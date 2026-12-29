using System;
using System.Collections.Generic;
using System.Linq;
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

    /// <summary>A movement that is not walking.</summary>
    public readonly struct Leap
    {
        public readonly Vector3 Displacement;
        public readonly float Seconds;

        public Leap(Vector3 displacement, float seconds)
        {
            Displacement = displacement;
            Seconds = seconds;
        }
    }

    /// <summary>What makes a summon different from its owner.</summary>
    public readonly struct SummonData
    {
        /// <summary>Damage of each attack, times the owner's Power.</summary>
        public readonly float AttackPower;
        public readonly float AttackInterval;

        public SummonData(float attackPower, float attackInterval)
        {
            AttackPower = attackPower;
            AttackInterval = attackInterval;
        }
    }

    /// <summary>State of one fighter. CombatWorld changes it; the rest of the game reads it.</summary>
    public sealed class CombatUnit
    {
        internal readonly List<Effect> effects = new List<Effect>();
        internal readonly Dictionary<string, double> cooldowns = new Dictionary<string, double>();
        internal readonly double[] schoolLocks = new double[Enum.GetValues(typeof(School)).Length];
        internal DiminishingReturns diminishing;
        internal double globalCooldownEndsAt, nextAttackAt;
        internal AbilityUse queued;
        internal bool dying;

        private readonly Values stats;
        private readonly IReadOnlyList<AbilityDefinition> kit;
        private readonly float baseHealth, baseCrit, baseHaste, baseAttackRange, baseAttackInterval, baseRegen;

        // Fixed bonuses of its talents, as fractions except the range.
        internal float CritBonus, RangeBonus, SpeedBonus, HealthBonus, PhysicalReduction;
        /// <summary>Resource per second.</summary>
        internal float RegenBonus;
        /// <summary>Meters added to how far it is seen in stealth.</summary>
        internal float DetectionBonus;

        public string Name { get; }
        public ClassData Class { get; }
        /// <summary>Who summoned it. Null on a player.</summary>
        public CombatUnit Owner { get; }
        /// <summary>Only there to be hit, for practice.</summary>
        public bool IsDummy { get; internal set; }
        /// <summary>What it can use, in the order of the class.</summary>
        public IReadOnlyList<AbilityDefinition> Abilities { get; private set; }
        /// <summary>Talents of a player, or null without them.</summary>
        public TalentBuild Build { get; private set; }
        public int Team { get; }

        // Set by whoever moves the unit.
        public Vector3 Position;
        public Vector3 Forward = Vector3.forward;
        /// <summary>Walking or in the air: cancels casts.</summary>
        public bool IsMoving;
        /// <summary>A jump or pull that an ability asked for. The body takes it and makes it, stopping at walls.</summary>
        public Leap? PendingLeap;

        /// <summary>Last place and facing that came from the PC that moves it. Its body goes there.</summary>
        public Vector3 NetPosition, NetForward = Vector3.forward;
        /// <summary>When it was there, in the clock of that PC.</summary>
        public float NetTime = float.MinValue;

        public CombatUnit Target;
        /// <summary>Turns to the target by itself when attacking. Only summons: a fighter has to be looking at it.</summary>
        public bool AutoFace;
        /// <summary>Extra degrees to each side when it attacks, for one moved by another PC: here its place is a moment old.</summary>
        public float FrontSlack;

        public float MaxHealth => baseHealth * (1f + HealthBonus);
        public float Health { get; internal set; }
        public float MaxResource { get; }
        public float Resource { get; internal set; }
        /// <summary>Marcas of the Rogue, from 0 to 5.</summary>
        public int ComboPoints { get; internal set; }
        /// <summary>Last time it dealt or took damage or a harmful effect.</summary>
        public double LastFightAt { get; internal set; } = double.NegativeInfinity;
        public bool IsDead { get; internal set; }
        public double DiedAt { get; internal set; }
        /// <summary>Last time it walked, jumped or was moved.</summary>
        public double LastMovedAt { get; internal set; } = double.NegativeInfinity;
        public Cast Cast { get; internal set; }
        public IReadOnlyList<Effect> Effects => effects;

        internal CombatUnit(string name, ClassData data, int team, Balance balance)
        {
            Name = name;
            Class = data;
            Team = team;
            stats = data.Values;
            diminishing = new DiminishingReturns(balance);
            baseHealth = Health = stats.Get(BalanceKeys.Health);
            MaxResource = Resource = stats.Get(BalanceKeys.MaxResource);
            Power = stats.Get(BalanceKeys.Power);
            AttackDamage = stats.Get(BalanceKeys.AttackDamage);
            baseCrit = stats.GetFraction(BalanceKeys.CritChance);
            baseHaste = stats.GetFraction(BalanceKeys.Haste);
            baseAttackRange = stats.Get(BalanceKeys.AttackRange);
            baseAttackInterval = stats.Get(BalanceKeys.AttackInterval);
            baseRegen = stats.Get(BalanceKeys.ResourceRegen);
            kit = ClassKits.Create(balance, data.Id);
            SetBuild(null);
        }

        internal ClassPassives Passives => ClassKits.PassivesOf(Class.Id);

        internal void SetBuild(TalentBuild build)
        {
            Build = build;
            CritBonus = RangeBonus = SpeedBonus = HealthBonus = PhysicalReduction = RegenBonus = DetectionBonus = 0f;
            Passives.Setup(this);
            Abilities = kit.Where(a => a.Data.IsBase || IsUnlocked(a.Id)).ToArray();
        }

        private bool IsUnlocked(string abilityId) =>
            Build != null && Build.Talents.Slots.Any(t => t.AbilityId == abilityId && t.Field.Length == 0 && Build.Rank(t.Id) > 0);

        /// <summary>Points in one of its talents, zero if it is of another class. A summon has those of its owner.</summary>
        public int TalentRank(string talentId) => Owner != null ? Owner.TalentRank(talentId)
            : Build != null && Build.Talents.SlotOf(talentId) >= 0 ? Build.Rank(talentId) : 0;

        /// <summary>What a talent gives with its points, in the unit of the balance. Zero without it.</summary>
        public float Talent(string talentId)
        {
            int rank = TalentRank(talentId);
            return rank == 0 ? 0f : rank * (Owner ?? this).Build.Talents.Slots[(Owner ?? this).Build.Talents.SlotOf(talentId)].Values.Get(BalanceKeys.PerRank);
        }

        /// <summary>A summon. From its owner it only gets part of the health, the Armor and the Resistance.</summary>
        internal CombatUnit(string name, CombatUnit owner, SummonData data, Balance balance)
        {
            Name = name;
            Class = owner.Class;
            Owner = owner;
            AutoFace = true;
            Team = owner.Team;
            stats = owner.stats;
            diminishing = new DiminishingReturns(balance);
            baseHealth = Health = owner.MaxHealth * CombatRules.SummonHealth;
            AttackDamage = owner.Power * data.AttackPower;
            baseCrit = balance.General.GetFraction(BalanceKeys.CritChance);
            baseAttackRange = balance.General.Get(BalanceKeys.MeleeRange);
            baseAttackInterval = data.AttackInterval;
            kit = Abilities = Array.Empty<AbilityDefinition>();
        }

        internal void Restart(Balance balance)
        {
            foreach (Effect effect in effects) effect.Active = false;
            effects.Clear();
            cooldowns.Clear();
            Array.Clear(schoolLocks, 0, schoolLocks.Length);
            diminishing = new DiminishingReturns(balance);
            globalCooldownEndsAt = nextAttackAt = 0;
            queued = null;
            Cast = null;
            dying = IsDead = false;
            Health = MaxHealth;
            Resource = MaxResource;
            ComboPoints = 0;
            LastFightAt = LastMovedAt = double.NegativeInfinity;
            PendingLeap = null;
            Target = null;
        }

        public float Power { get; }
        public float AttackDamage { get; }
        public float CritChance => baseCrit + CritBonus;
        public float Haste => baseHaste + Sum(e => e.HasteBonus);
        public float BaseSpeed => stats.Get(BalanceKeys.MoveSpeed) * (1f + SpeedBonus);
        public float AttackRange => baseAttackRange + RangeBonus + Sum(e => e.RangeBonus);
        public float ResourceRegen => (baseRegen + RegenBonus) * (1f + Sum(e => e.ResourceRegenBonus));
        public float AttackInterval => CombatMath.WithHaste(baseAttackInterval, Haste) / (1f + Sum(e => e.AttackSpeedBonus));

        /// <summary>How far an ability on an enemy reaches.</summary>
        public float RangeOf(AbilityDefinition ability) =>
            Number(ability, BalanceKeys.Range) + (ability.Target == TargetKind.Enemy ? RangeBonus + Sum(e => e.RangeBonus) : 0f);

        public AbilityDefinition Ability(string id) => FindAbility(id) ?? throw new KeyNotFoundException($"{Name} does not have '{id}'.");

        /// <summary>Null if it does not have it.</summary>
        public AbilityDefinition FindAbility(string id)
        {
            foreach (AbilityDefinition ability in Abilities)
                if (ability.Id == id) return ability;
            return null;
        }

        public bool CanAct => !IsDead && !effects.Exists(e => e.Incapacitates);
        public bool CanMove => CanAct && !Has(ControlCategory.Root);

        public bool IsStealthed => effects.Exists(e => e.Stealth);
        public bool IsMarked => effects.Exists(e => e.Marks);
        public bool IsRevealed => effects.Exists(e => e.Marks || e.Reveals);
        public bool IsSlowed => effects.Exists(e => e.Slow > 0f);
        public bool IsPoisoned => effects.Exists(e => e.Harmful && e.DispelType == DispelType.Poison);
        /// <summary>Has a poison put by that unit.</summary>
        public bool IsPoisonedBy(CombatUnit source) => effects.Exists(e => e.Source == source && e.Harmful && e.DispelType == DispelType.Poison);

        public bool Has(ControlCategory category) => effects.Exists(e => e.Control == category);
        public bool Has(string effectId) => effects.Exists(e => e.Id == effectId);
        public Effect Find(string effectId, CombatUnit source = null) =>
            effects.Find(e => e.Id == effectId && (source == null || e.Source == source));

        /// <summary>Every number of an ability goes through here, so talents have one place to change them. Undefined is zero.</summary>
        public float Number(AbilityDefinition ability, string key)
        {
            ability.Data.Values.TryGet(key, out float value);
            if (Build == null) return value;
            float percent = 0f;
            foreach (TalentData talent in Build.Talents.Slots)
            {
                if (talent.AbilityId != ability.Id || talent.Field != key) continue;
                if (talent.Mode == BalanceKeys.ModeAdd) value += Talent(talent.Id);
                else if (talent.Mode == BalanceKeys.ModePercent) percent += Talent(talent.Id) / 100f;
            }
            return Mathf.Max(0f, value * (1f + percent));
        }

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
