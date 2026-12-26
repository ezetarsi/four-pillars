using FourPillars.Core;

namespace FourPillars.Combat
{
    /// <summary>One hit on its way to the target.</summary>
    internal readonly struct Hit
    {
        public readonly CombatUnit Source, Target;
        public readonly string Id;
        public readonly School School;
        /// <summary>The effect that ticked, or null on a direct hit.</summary>
        public readonly Effect From;

        public Hit(CombatUnit source, CombatUnit target, string id, School school, Effect from)
        {
            Source = source;
            Target = target;
            Id = id;
            School = school;
            From = from;
        }

        public bool IsAutoAttack => Id == CombatRules.AutoAttackId;
    }

    /// <summary>
    /// What the talents of a class do besides changing the numbers of an ability.
    /// It keeps no state: everything lives in the units. A summon uses those of its owner.
    /// </summary>
    internal class ClassPassives
    {
        /// <summary>Fixed bonuses, each time the talents change.</summary>
        public virtual void Setup(CombatUnit unit) { }

        /// <summary>At the start of each round.</summary>
        public virtual void RoundStarted(CombatWorld world, CombatUnit unit) { }

        public virtual void Tick(CombatWorld world, CombatUnit unit) { }

        /// <summary>Changes a hit made by the unit or by its summon.</summary>
        public virtual void ModifyHit(CombatWorld world, CombatUnit unit, in Hit hit, ref DamageModifiers modifiers) { }

        /// <summary>After a hit made by the unit or by its summon.</summary>
        public virtual void HitDone(CombatWorld world, CombatUnit unit, in Hit hit, bool critical) { }

        /// <summary>Slow on an enemy while something lasts, as a fraction.</summary>
        public virtual float SlowOn(CombatUnit unit, CombatUnit target) => 0f;

        /// <summary>Healing an enemy loses while something lasts, as a fraction.</summary>
        public virtual float HealingReductionOn(CombatUnit unit, CombatUnit target) => 0f;

        /// <summary>Someone removed poisons of the unit before their time.</summary>
        public virtual void PoisonDispelled(CombatWorld world, CombatUnit unit, CombatUnit by) { }
    }
}
