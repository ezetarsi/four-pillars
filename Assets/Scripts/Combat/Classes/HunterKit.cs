using System.Collections.Generic;
using FourPillars.Core;
using UnityEngine;

namespace FourPillars.Combat
{
    /// <summary>Hunter (Cazador): archer that fights next to a mist hound.</summary>
    public static class HunterKit
    {
        public const string ClassId = "cazador";
        public const string HoundName = "Sabueso de niebla";

        public const string SteadyShot = "disparo-firme";
        public const string PiercingArrow = "flecha-perforante";
        public const string PoisonArrow = "flecha-ponzonosa";
        public const string AttackOrder = "orden-ataca";
        public const string ThroatShot = "disparo-al-cuello";
        public const string FrostTrap = "trampa-de-escarcha";
        public const string Retreat = "retirada";
        public const string HuntingNet = "red-de-caza";
        public const string SurvivalInstinct = "instinto-de-supervivencia";
        public const string HawkEye = "ojo-del-halcon";

        // These are only in the text of each ability: balance.json has no field for them yet.
        public const float SteadyShotFocus = 10f;
        public const float AttackOrderSlow = 0.5f;
        public const float FrostTrapArmTime = 1f, FrostTrapLife = 30f, FrostTrapRadius = 1.5f;
        public const float RetreatDistance = 12f, RetreatSeconds = 0.5f;
        public const float InstinctReduction = 0.3f, InstinctHealing = 0.15f;
        public const float HawkEyeDamage = 0.2f, HawkEyeRange = 10f;
        private static readonly SummonData Hound = new SummonData(attackPower: 0.3f, attackInterval: 2f);

        internal static void SummonHound(CombatWorld world, CombatUnit hunter) => world.Summon(hunter, HoundName, Hound);

        internal static IReadOnlyList<AbilityDefinition> Create(Balance balance)
        {
            AbilityDefinition New(string id) => new AbilityDefinition(balance.Ability(ClassId, id));

            AbilityDefinition steadyShot = New(SteadyShot);
            steadyShot.School = School.Physical;
            steadyShot.WeaponAttack = true;
            steadyShot.CastWhileMoving = true;
            steadyShot.Resolve = use =>
            {
                use.Hit();
                use.World.AddResource(use.Caster, SteadyShotFocus);
            };

            AbilityDefinition piercingArrow = New(PiercingArrow);
            piercingArrow.School = School.Physical;
            piercingArrow.WeaponAttack = true;
            piercingArrow.Resolve = use => use.Hit();

            AbilityDefinition poisonArrow = New(PoisonArrow);
            poisonArrow.School = School.Nature;
            poisonArrow.WeaponAttack = true;
            poisonArrow.Resolve = use => use.Apply(new Effect(PoisonArrow, use.Number(BalanceKeys.Duration))
            {
                Harmful = true,
                School = School.Nature,
                DispelType = DispelType.Poison,
                PeriodicDamage = use.Amount(BalanceKeys.Damage)
            });

            AbilityDefinition attackOrder = New(AttackOrder);
            attackOrder.OffGlobalCooldown = true;
            attackOrder.Condition = use => use.World.SummonOf(use.Caster)?.CanMove == true;
            attackOrder.Resolve = use =>
            {
                CombatUnit hound = use.World.SummonOf(use.Caster);
                hound.Position = use.Target.Position - use.Target.Forward;
                use.World.DealDamage(hound, use.Target, use.Amount(BalanceKeys.Damage), School.Physical, AttackOrder);
                use.Apply(new Effect(AttackOrder, use.Number(BalanceKeys.Duration)) { Harmful = true, Slow = AttackOrderSlow, Marks = true });
            };

            AbilityDefinition throatShot = New(ThroatShot);
            throatShot.School = School.Physical;
            throatShot.WeaponAttack = true;
            throatShot.OffGlobalCooldown = true;
            throatShot.Resolve = use => use.World.Interrupt(use.Caster, use.Target, use.Number(BalanceKeys.Duration));

            AbilityDefinition frostTrap = New(FrostTrap);
            frostTrap.Target = TargetKind.Ground;
            frostTrap.Resolve = use => use.World.Place(new Zone(FrostTrap, use.Caster, use.Point, FrostTrapRadius, FrostTrapLife)
            {
                ArmTime = FrostTrapArmTime,
                Triggered = victim => use.World.ApplyEffect(use.Caster, victim, new Effect(FrostTrap, use.Number(BalanceKeys.Duration))
                {
                    Harmful = true,
                    School = School.Frost,
                    DispelType = DispelType.Magic,
                    Control = ControlCategory.Incapacitate
                })
            });

            AbilityDefinition retreat = New(Retreat);
            retreat.Target = TargetKind.Self;
            retreat.OffGlobalCooldown = true;
            retreat.Moves = true;
            retreat.Resolve = use => use.Caster.PendingLeap = new Leap(-use.Caster.Forward * RetreatDistance, RetreatSeconds);

            AbilityDefinition huntingNet = New(HuntingNet);
            huntingNet.School = School.Physical;
            huntingNet.Resolve = use => use.Apply(new Effect(HuntingNet, use.Number(BalanceKeys.Duration)) { Harmful = true, Control = ControlCategory.Root });

            AbilityDefinition instinct = New(SurvivalInstinct);
            instinct.Target = TargetKind.Self;
            instinct.OffGlobalCooldown = true;
            instinct.Resolve = use => use.Apply(new Effect(SurvivalInstinct, use.Number(BalanceKeys.Duration))
            {
                DamageReduction = InstinctReduction,
                PeriodicHealing = use.Caster.MaxHealth * InstinctHealing
            });

            AbilityDefinition hawkEye = New(HawkEye);
            hawkEye.Target = TargetKind.Self;
            hawkEye.OffGlobalCooldown = true;
            hawkEye.Resolve = use => use.Apply(new Effect(HawkEye, use.Number(BalanceKeys.Duration)) { DamageBonus = HawkEyeDamage, RangeBonus = HawkEyeRange });

            return new[] { steadyShot, piercingArrow, poisonArrow, attackOrder, throatShot, frostTrap, retreat, huntingNet, instinct, hawkEye };
        }
    }
}
