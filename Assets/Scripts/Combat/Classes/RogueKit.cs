using System.Collections.Generic;
using FourPillars.Core;
using UnityEngine;

namespace FourPillars.Combat
{
    /// <summary>Rogue (Pícaro): opens from stealth and spends combo points (Marcas).</summary>
    public static class RogueKit
    {
        public const string ClassId = "picaro";

        public const string Stab = "punalada";
        public const string FinalBlow = "golpe-final";
        public const string LaceratingCut = "corte-lacerante";
        public const string BlindKnuckle = "nudillo-ciego";
        public const string DryKick = "patada-seca";
        public const string BehindTheCurtain = "tras-el-telon";
        public const string Stealth = "sigilo";
        public const string ActOfAbsence = "acto-de-ausencia";
        public const string MistCloak = "capa-de-niebla";
        public const string Sprint = "sprint";

        // These are only in the text of each ability: balance.json has no field for them yet.
        public const float StabStealthBonus = 0.6f;
        public const int StabPoints = 1, StabStealthPoints = 2;
        public const float SprintSpeed = 0.7f;
        public const float BehindDistance = 1.5f;

        internal static IReadOnlyList<AbilityDefinition> Create(Balance balance)
        {
            AbilityDefinition New(string id) => new AbilityDefinition(balance.Ability(ClassId, id));

            AbilityDefinition stab = New(Stab);
            stab.School = School.Physical;
            stab.WeaponAttack = true;
            stab.Resolve = use =>
            {
                use.Hit(modifiers: new DamageModifiers { Bonus = use.FromStealth ? StabStealthBonus : 0f });
                use.World.AddComboPoints(use.Caster, StabPoints + (use.FromStealth ? StabStealthPoints : 0));
            };

            AbilityDefinition finalBlow = New(FinalBlow);
            finalBlow.School = School.Physical;
            finalBlow.WeaponAttack = true;
            finalBlow.Condition = HasPoints;
            finalBlow.Resolve = use => use.Hit(SpendPoints(use));

            AbilityDefinition laceratingCut = New(LaceratingCut);
            laceratingCut.School = School.Physical;
            laceratingCut.WeaponAttack = true;
            laceratingCut.Condition = HasPoints;
            laceratingCut.Resolve = use => use.Apply(new Effect(LaceratingCut, use.Number(BalanceKeys.Duration))
            {
                Harmful = true,
                DispelType = DispelType.Bleed,
                // A longer bleed keeps its damage per second.
                PeriodicDamage = use.Amount(BalanceKeys.Damage) * SpendPoints(use) * use.Number(BalanceKeys.Duration) / use.Ability.Data.Values.Get(BalanceKeys.Duration)
            });

            AbilityDefinition blindKnuckle = New(BlindKnuckle);
            blindKnuckle.School = School.Physical;
            blindKnuckle.Resolve = use => use.Apply(new Effect(BlindKnuckle, use.Number(BalanceKeys.Duration)) { Harmful = true, Control = ControlCategory.Stun });

            AbilityDefinition dryKick = New(DryKick);
            dryKick.School = School.Physical;
            dryKick.OffGlobalCooldown = true;
            dryKick.Resolve = use => use.World.Interrupt(use.Caster, use.Target, use.Number(BalanceKeys.Duration));

            AbilityDefinition behindTheCurtain = New(BehindTheCurtain);
            behindTheCurtain.OffGlobalCooldown = true;
            behindTheCurtain.Moves = true;
            behindTheCurtain.KeepsStealth = true;
            behindTheCurtain.Resolve = use =>
            {
                Vector3 back = use.Target.Position - use.Target.Forward * BehindDistance;
                // With a wall behind the target, next to it instead of inside the wall.
                use.Caster.Position = use.World.IsClear(use.Target.Position, back) ? back : use.Target.Position;
                use.Caster.Forward = use.Target.Forward;
            };

            AbilityDefinition stealth = New(Stealth);
            stealth.Target = TargetKind.Self;
            stealth.OffGlobalCooldown = true;
            stealth.Condition = use => !use.World.InCombat(use.Caster) && !use.Caster.IsStealthed;
            stealth.Resolve = use => use.Apply(NewStealth(0f));

            AbilityDefinition actOfAbsence = New(ActOfAbsence);
            actOfAbsence.Target = TargetKind.Self;
            actOfAbsence.OffGlobalCooldown = true;
            actOfAbsence.Resolve = use =>
            {
                use.World.RemoveControl(use.Caster, ControlCategory.Root);
                use.Apply(NewStealth(use.Number(BalanceKeys.Duration)));
            };

            AbilityDefinition mistCloak = New(MistCloak);
            mistCloak.Target = TargetKind.Self;
            mistCloak.OffGlobalCooldown = true;
            mistCloak.Resolve = use =>
            {
                use.World.Dispel(use.Caster, DispelType.Magic);
                use.Apply(new Effect(MistCloak, use.Number(BalanceKeys.Duration)) { ImmuneToSpells = true });
            };

            AbilityDefinition sprint = New(Sprint);
            sprint.Target = TargetKind.Self;
            sprint.OffGlobalCooldown = true;
            sprint.Resolve = use => use.Apply(new Effect(Sprint, use.Number(BalanceKeys.Duration)) { SpeedBonus = SprintSpeed });

            return new[] { stab, finalBlow, laceratingCut, blindKnuckle, dryKick, behindTheCurtain, stealth, actOfAbsence, mistCloak, sprint };
        }

        // Lasts until something ends it.
        private static Effect NewStealth(float holds) =>
            new Effect(Stealth, float.PositiveInfinity) { Stealth = true, StealthHolds = holds, SpeedBonus = CombatRules.StealthSpeed - 1f };

        private static bool HasPoints(AbilityUse use) => use.Caster.ComboPoints > 0;

        private static int SpendPoints(AbilityUse use)
        {
            int points = use.Caster.ComboPoints;
            use.World.AddComboPoints(use.Caster, -points);
            return points;
        }
    }
}
