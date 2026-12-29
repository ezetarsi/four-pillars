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
        // From the talents
        public const string PoisonedDart = "dardo-envenenado";
        public const string SilentNoose = "lazo-mudo";
        public const string DeathBloom = "flor-de-muerte";
        public const string Riposte = "riposta";
        public const string SteelFlurry = "rafaga-de-acero";
        public const string BladeWaltz = "vals-de-cuchillas";
        public const string BlindingPowder = "polvo-cegador";
        public const string Sleeper = "somnifero";
        public const string MidnightVeil = "velo-de-medianoche";

        // These are only in the text of each ability: balance.json has no field for them yet.
        public const float StabStealthBonus = 0.6f;
        public const int StabPoints = 1, StabStealthPoints = 2;
        public const float SprintSpeed = 0.7f;
        public const float BehindDistance = 1.5f;
        public const float DartSlow = 0.5f;
        public const int DartPoints = 1;
        public const float NooseSilence = 3f;
        public const float RiposteDisarm = 3f;
        public const float FlurryAttackSpeed = 0.4f, FlurryRegen = 0.5f;
        private const float VeilInterval = 0.25f, VeilMargin = 0.1f;
        private const string NooseSilenceId = SilentNoose + "/silencio";

        internal static IReadOnlyList<AbilityDefinition> Create(Balance balance)
        {
            AbilityDefinition New(string id) => new AbilityDefinition(balance.Ability(ClassId, id));

            AbilityDefinition stab = New(Stab);
            stab.School = School.Physical;
            stab.WeaponAttack = true;
            stab.HitModifiers = (rogue, fromStealth) => !fromStealth ? default : new DamageModifiers
            {
                Bonus = StabStealthBonus,
                ConditionalTalentBonus = rogue.Talent(RogueTalents.SurpriseBlow) / 100f
            };
            stab.Resolve = use =>
            {
                use.Hit();
                use.World.AddComboPoints(use.Caster, StabPoints + (use.FromStealth ? StabStealthPoints : 0));
            };

            AbilityDefinition finalBlow = New(FinalBlow);
            finalBlow.School = School.Physical;
            finalBlow.WeaponAttack = true;
            finalBlow.PerComboPoint = true;
            finalBlow.Condition = HasPoints;
            finalBlow.Resolve = use =>
            {
                int points = SpendPoints(use);
                use.Hit(points);
                float rhythm = use.Caster.Talent(RogueTalents.DuelRhythm) / 100f;
                if (points == CombatRules.MaxComboPoints && rhythm > 0f)
                    use.World.ApplyEffect(use.Caster, use.Caster, new Effect(RogueTalents.DuelRhythm, RogueTalents.DuelRhythmSeconds) { HasteBonus = rhythm });
            };

            AbilityDefinition laceratingCut = New(LaceratingCut);
            laceratingCut.School = School.Physical;
            laceratingCut.WeaponAttack = true;
            laceratingCut.PerComboPoint = true;
            laceratingCut.OverTime = DispelType.Bleed;
            laceratingCut.KeepsItsRate = true;
            laceratingCut.Condition = HasPoints;
            laceratingCut.Resolve = use => use.Apply(new Effect(LaceratingCut, use.Number(BalanceKeys.Duration))
            {
                Harmful = true,
                DispelType = DispelType.Bleed,
                PeriodicDamage = use.Damage * SpendPoints(use)
            });

            AbilityDefinition blindKnuckle = New(BlindKnuckle);
            blindKnuckle.School = School.Physical;
            blindKnuckle.Resolve = use => use.Apply(new Effect(BlindKnuckle, use.Number(BalanceKeys.Duration)) { Harmful = true, Control = ControlCategory.Stun });

            AbilityDefinition dryKick = New(DryKick);
            dryKick.School = School.Physical;
            dryKick.OffGlobalCooldown = true;
            dryKick.Resolve = use =>
            {
                if (use.World.Interrupt(use.Caster, use.Target, use.Number(BalanceKeys.Duration))) GetColdBlood(use);
            };

            AbilityDefinition behindTheCurtain = New(BehindTheCurtain);
            behindTheCurtain.OffGlobalCooldown = true;
            behindTheCurtain.Moves = true;
            behindTheCurtain.KeepsStealth = true;
            behindTheCurtain.AnyFacing = true;
            behindTheCurtain.Resolve = use => GoBehind(use, use.Target);

            AbilityDefinition stealth = New(Stealth);
            stealth.Target = TargetKind.Self;
            stealth.OffGlobalCooldown = true;
            stealth.Condition = use => !use.World.InCombat(use.Caster) && !use.Caster.IsStealthed;
            stealth.Resolve = use => Hide(use, 0f);

            AbilityDefinition actOfAbsence = New(ActOfAbsence);
            actOfAbsence.Target = TargetKind.Self;
            actOfAbsence.OffGlobalCooldown = true;
            actOfAbsence.Resolve = use =>
            {
                use.World.RemoveControl(use.Caster, ControlCategory.Root);
                Hide(use, use.Number(BalanceKeys.Duration));
                RoguePassives.Premeditate(use.World, use.Caster);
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

            AbilityDefinition poisonedDart = New(PoisonedDart);
            poisonedDart.School = School.Nature;
            poisonedDart.Resolve = use =>
            {
                use.Hit();
                use.World.AddComboPoints(use.Caster, DartPoints);
                use.Apply(new Effect(PoisonedDart, use.Number(BalanceKeys.Duration))
                {
                    Harmful = true,
                    School = School.Nature,
                    DispelType = DispelType.Poison,
                    Slow = DartSlow
                });
            };

            AbilityDefinition silentNoose = New(SilentNoose);
            silentNoose.School = School.Physical;
            silentNoose.OverTime = DispelType.Bleed;
            silentNoose.Condition = use => use.Caster.IsStealthed || CombatWorld.IsBehind(use.Caster, use.Target);
            silentNoose.Resolve = use =>
            {
                if (use.Apply(new Effect(NooseSilenceId, NooseSilence) { Harmful = true, Control = ControlCategory.Silence })) GetColdBlood(use);
                use.Apply(new Effect(SilentNoose, use.Number(BalanceKeys.Duration))
                {
                    Harmful = true,
                    DispelType = DispelType.Bleed,
                    PeriodicDamage = use.Damage
                });
            };

            AbilityDefinition deathBloom = New(DeathBloom);
            deathBloom.School = School.Physical;
            deathBloom.Condition = HasPoisonOrBleed;
            deathBloom.Resolve = use => use.World.Detonate(use.Caster, use.Target);

            AbilityDefinition riposte = New(Riposte);
            riposte.School = School.Physical;
            riposte.WeaponAttack = true;
            riposte.Target = TargetKind.Self;
            riposte.OffGlobalCooldown = true;
            riposte.Resolve = use => use.Apply(new Effect(Riposte, use.Number(BalanceKeys.Duration))
            {
                Parried = attacker =>
                {
                    GetColdBlood(use);
                    use.World.DealDamage(use.Caster, attacker, use.Damage, School.Physical, Riposte);
                    use.World.ApplyEffect(use.Caster, attacker, new Effect(Riposte, RiposteDisarm) { Harmful = true, Control = ControlCategory.Disarm });
                }
            });

            AbilityDefinition steelFlurry = New(SteelFlurry);
            steelFlurry.Target = TargetKind.Self;
            steelFlurry.OffGlobalCooldown = true;
            steelFlurry.Resolve = use => use.Apply(new Effect(SteelFlurry, use.Number(BalanceKeys.Duration)) { AttackSpeedBonus = FlurryAttackSpeed, ResourceRegenBonus = FlurryRegen });

            AbilityDefinition bladeWaltz = New(BladeWaltz);
            bladeWaltz.School = School.Physical;
            bladeWaltz.WeaponAttack = true;
            bladeWaltz.Moves = true;
            bladeWaltz.Target = TargetKind.Self;
            bladeWaltz.Channeled = true;
            bladeWaltz.CastWhileMoving = true;
            bladeWaltz.Condition = use => NextInWaltz(use) != null;
            bladeWaltz.ChannelStarted = use =>
            {
                use.World.RemoveStealth(use.Caster);
                use.Apply(new Effect(BladeWaltz, use.Number(BalanceKeys.Duration)) { ImmuneToDamage = true, ImmuneToSpells = true, ImmuneToControl = true });
            };
            bladeWaltz.Resolve = use =>
            {
                CombatUnit next = NextInWaltz(use);
                if (next == null) return;
                use.LastHit = next;
                GoBehind(use, next);
                use.World.DealDamage(use.Caster, next, use.Damage / use.PulseCount, School.Physical, BladeWaltz);
            };

            AbilityDefinition blindingPowder = New(BlindingPowder);
            blindingPowder.School = School.Physical;
            blindingPowder.Resolve = use => use.Apply(new Effect(BlindingPowder, use.Number(BalanceKeys.Duration)) { Harmful = true, Control = ControlCategory.Disorient });

            AbilityDefinition sleeper = New(Sleeper);
            sleeper.School = School.Physical;
            sleeper.KeepsStealth = true;
            sleeper.Condition = use => use.Caster.IsStealthed;
            sleeper.Resolve = use => use.Apply(new Effect(Sleeper, use.Number(BalanceKeys.Duration)) { Harmful = true, Control = ControlCategory.Incapacitate });

            AbilityDefinition midnightVeil = New(MidnightVeil);
            midnightVeil.Target = TargetKind.Self;
            midnightVeil.Resolve = use =>
            {
                Zone veil = null;
                veil = new Zone(MidnightVeil, use.Caster, use.Caster.Position, use.Number(BalanceKeys.Radius), use.Number(BalanceKeys.Duration))
                {
                    ForAllies = true,
                    Interval = VeilInterval,
                    Pulse = ally => Cover(use, veil, ally)
                };
                use.World.Place(veil);
                Cover(use, veil, use.Caster);
                RoguePassives.Premeditate(use.World, use.Caster);
            };

            return new[]
            {
                stab, finalBlow, laceratingCut, blindKnuckle, dryKick, behindTheCurtain, stealth, actOfAbsence, mistCloak, sprint,
                poisonedDart, silentNoose, deathBloom, riposte, steelFlurry, bladeWaltz, blindingPowder, sleeper, midnightVeil
            };
        }

        private static void GoBehind(AbilityUse use, CombatUnit target)
        {
            Vector3 back = target.Position - target.Forward * BehindDistance;
            // With a wall behind the target, next to it instead of inside the wall.
            use.Caster.Position = use.World.IsClear(target.Position, back) ? back : target.Position;
            use.Caster.Forward = target.Forward;
        }

        private static void GetColdBlood(AbilityUse use)
        {
            float bonus = use.Caster.Talent(RogueTalents.ColdBlood) / 100f;
            if (bonus > 0f) use.World.ApplyEffect(use.Caster, use.Caster, new Effect(RogueTalents.ColdBlood, RogueTalents.ColdBloodSeconds) { ConditionalTalentBonus = bonus });
        }

        private static bool HasPoisonOrBleed(AbilityUse use)
        {
            foreach (Effect effect in use.Target.Effects)
                if (effect.Source == use.Caster && effect.IsPoisonOrBleed) return true;
            return false;
        }

        /// <summary>The closest enemy it can reach, better if it is not the one it just hit.</summary>
        private static CombatUnit NextInWaltz(AbilityUse use)
        {
            CombatUnit best = null;
            float bestScore = float.MaxValue, radius = use.Number(BalanceKeys.Radius);
            foreach (CombatUnit unit in use.World.Units)
            {
                float distance = Vector3.Distance(unit.Position, use.Caster.Position);
                if (distance > radius || !CombatWorld.CanTarget(use.Caster, unit) || !use.World.HasLineOfSight(use.Caster, unit)) continue;
                float score = unit == use.LastHit ? distance + radius : distance;
                if (score >= bestScore) continue;
                bestScore = score;
                best = unit;
            }
            return best;
        }

        private static void Hide(AbilityUse use, float holds)
        {
            // One stealth at a time, so the slower walk does not count twice. The veil comes back by itself.
            Effect veil = use.Caster.Find(MidnightVeil);
            if (veil != null) use.World.RemoveEffect(veil);
            // Until something ends it.
            use.Apply(new Effect(Stealth, float.PositiveInfinity) { Stealth = true, StealthHolds = holds, SpeedBonus = StealthSpeed(use.Caster), Ended = LeftStealth(use) });
            ForgetNoTrace(use.World, use.Caster);
        }

        private static void Cover(AbilityUse use, Zone veil, CombatUnit ally)
        {
            const float lasts = VeilInterval + VeilMargin;
            if (use.World.Renew(use.Caster, ally, MidnightVeil, lasts)) return;
            use.World.ApplyEffect(use.Caster, ally, new Effect(MidnightVeil, lasts)
            {
                Stealth = true,
                StealthHolds = float.PositiveInfinity,
                SpeedBonus = ally.IsStealthed ? 0f : StealthSpeed(ally),
                Veil = veil,
                Ended = LeftStealth(use)
            });
            ForgetNoTrace(use.World, ally);
        }

        private static float StealthSpeed(CombatUnit unit) => CombatRules.StealthSpeed - 1f + unit.Talent(RogueTalents.Stalking) / 100f;

        private static void ForgetNoTrace(CombatWorld world, CombatUnit unit)
        {
            Effect bonus = unit.Find(RogueTalents.NoTrace);
            if (bonus != null) world.RemoveEffect(bonus);
        }

        private static System.Action<Effect> LeftStealth(AbilityUse use) => effect =>
        {
            float bonus = use.Caster.Talent(RogueTalents.NoTrace) / 100f;
            if (bonus > 0f && effect.Target == use.Caster && !use.Caster.IsStealthed)
                use.World.ApplyEffect(use.Caster, use.Caster, new Effect(RogueTalents.NoTrace, RogueTalents.NoTraceSeconds) { ConditionalTalentBonus = bonus });
        };

        private static bool HasPoints(AbilityUse use) => use.Caster.ComboPoints > 0;

        private static int SpendPoints(AbilityUse use)
        {
            int points = use.Caster.ComboPoints;
            use.World.AddComboPoints(use.Caster, -points);
            return points;
        }
    }
}
