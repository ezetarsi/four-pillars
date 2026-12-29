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
        // From the talents
        public const string PrecisionShot = "disparo-de-precision";
        public const string WhistlingArrow = "flecha-silbante";
        public const string ImpossibleShot = "tiro-imposible";
        public const string SpikeTrap = "trampa-de-puas";
        public const string Harpoon = "arpon";
        public const string HuntingGround = "coto-de-caza";
        public const string Pounce = "abalanzarse";
        public const string Protector = "protector";
        public const string Stampede = "estampida";

        // These are only in the text of each ability: balance.json has no field for them yet.
        public const float SteadyShotFocus = 10f;
        public const float AttackOrderSlow = 0.5f;
        public const float FrostTrapArmTime = 1f, FrostTrapLife = 30f, FrostTrapRadius = 1.5f;
        public const float RetreatDistance = 12f, RetreatSeconds = 0.5f;
        public const float InstinctReduction = 0.3f, InstinctHealing = 0.15f;
        public const float HawkEyeDamage = 0.2f, HawkEyeRange = 10f;
        public const float SpikeTrapSlow = 0.4f;
        public const float HarpoonDistance = 12f, HarpoonSeconds = 0.4f;
        public const float HuntingGroundSlow = 0.3f, HuntingGroundInterval = 0.5f;
        public const float StampedeWidth = 6f;
        // How long the effect of an area lasts after leaving it, on top of the time between pulses.
        private const float AreaMargin = 0.2f;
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
            poisonArrow.OverTime = DispelType.Poison;
            poisonArrow.Resolve = use => use.Apply(new Effect(PoisonArrow, use.Number(BalanceKeys.Duration))
            {
                Harmful = true,
                School = School.Nature,
                DispelType = DispelType.Poison,
                PeriodicDamage = use.Damage,
                DamageBonus = use.Caster.Talent(HunterTalents.WeakeningPoison) / 100f
            });

            AbilityDefinition attackOrder = New(AttackOrder);
            attackOrder.OffGlobalCooldown = true;
            attackOrder.BySummon = true;
            attackOrder.Condition = HoundCanMove;
            attackOrder.Resolve = use =>
            {
                CombatUnit hound = use.World.SummonOf(use.Caster);
                hound.Position = use.Target.Position - use.Target.Forward;
                use.World.DealDamage(hound, use.Target, use.Damage, School.Physical, AttackOrder);
                use.Apply(new Effect(AttackOrder, use.Number(BalanceKeys.Duration)) { Harmful = true, Slow = AttackOrderSlow, Marks = true });
                int tracking = use.Caster.TalentRank(HunterTalents.Tracking);
                if (tracking > 0) use.Apply(new Effect(HunterTalents.Tracking, use.Caster.Talent(HunterTalents.Tracking)) { Harmful = true, BlocksStealth = true });
                float frenzy = use.Caster.Talent(HunterTalents.SharedFrenzy) / 100f;
                if (frenzy <= 0f) return;
                foreach (CombatUnit unit in new[] { use.Caster, hound })
                    use.World.ApplyEffect(use.Caster, unit, new Effect(HunterTalents.SharedFrenzy, HunterTalents.FrenzySeconds) { HasteBonus = frenzy });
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
                ArmTime = ArmTime(use.Caster),
                Triggered = victim =>
                {
                    Caught(use);
                    use.World.ApplyEffect(use.Caster, victim, new Effect(FrostTrap, use.Number(BalanceKeys.Duration))
                    {
                        Harmful = true,
                        School = School.Frost,
                        DispelType = DispelType.Magic,
                        Control = ControlCategory.Incapacitate,
                        Ended = effect => LeftTrap(use, effect.Target)
                    });
                }
            });
            frostTrap.SkipsCooldown = InHuntingGround;

            AbilityDefinition retreat = New(Retreat);
            retreat.Target = TargetKind.Self;
            retreat.OffGlobalCooldown = true;
            retreat.Moves = true;
            retreat.Resolve = use =>
            {
                use.Caster.PendingLeap = new Leap(-use.Caster.Forward * RetreatDistance, RetreatSeconds);
                float hidden = use.Caster.Talent(HunterTalents.Camouflage);
                if (hidden > 0f) use.Apply(new Effect(HunterTalents.Camouflage, hidden) { Stealth = true, SpeedBonus = CombatRules.StealthSpeed - 1f });
            };

            AbilityDefinition huntingNet = New(HuntingNet);
            huntingNet.School = School.Physical;
            huntingNet.Resolve = use =>
            {
                if (use.Apply(new Effect(HuntingNet, use.Number(BalanceKeys.Duration)) { Harmful = true, Control = ControlCategory.Root })) Caught(use);
            };

            AbilityDefinition instinct = New(SurvivalInstinct);
            instinct.Target = TargetKind.Self;
            instinct.OffGlobalCooldown = true;
            instinct.HealthHealed = InstinctHealing;
            instinct.Resolve = use =>
            {
                int antidote = use.Caster.TalentRank(HunterTalents.Antidote);
                if (antidote >= 1) use.World.Cleanse(use.Caster, DispelType.Poison);
                if (antidote >= 2) use.World.Cleanse(use.Caster, DispelType.Bleed);
                use.Apply(new Effect(SurvivalInstinct, use.Number(BalanceKeys.Duration))
                {
                    DamageReduction = InstinctReduction,
                    PeriodicHealing = use.Caster.MaxHealth * use.Ability.HealthHealed
                });
            };

            AbilityDefinition hawkEye = New(HawkEye);
            hawkEye.Target = TargetKind.Self;
            hawkEye.OffGlobalCooldown = true;
            hawkEye.Resolve = use => use.Apply(new Effect(HawkEye, use.Number(BalanceKeys.Duration)) { DamageBonus = HawkEyeDamage, RangeBonus = HawkEyeRange });

            AbilityDefinition precisionShot = New(PrecisionShot);
            precisionShot.School = School.Physical;
            precisionShot.WeaponAttack = true;
            precisionShot.Resolve = use => use.Hit();

            AbilityDefinition whistlingArrow = New(WhistlingArrow);
            whistlingArrow.School = School.Physical;
            whistlingArrow.WeaponAttack = true;
            whistlingArrow.Resolve = use => use.Apply(new Effect(WhistlingArrow, use.Number(BalanceKeys.Duration)) { Harmful = true, Control = ControlCategory.Silence });

            AbilityDefinition impossibleShot = New(ImpossibleShot);
            impossibleShot.School = School.Physical;
            impossibleShot.WeaponAttack = true;
            impossibleShot.Channeled = true;
            impossibleShot.HitModifiers = (hunter, fromStealth) => new DamageModifiers { MitigationIgnored = 1f };
            impossibleShot.Resolve = use => use.Hit();

            AbilityDefinition spikeTrap = New(SpikeTrap);
            spikeTrap.School = School.Physical;
            spikeTrap.Target = TargetKind.Ground;
            spikeTrap.OverTime = DispelType.Bleed;
            spikeTrap.SkipsCooldown = InHuntingGround;
            spikeTrap.Resolve = use => use.World.Place(NewSpikes(use));

            AbilityDefinition harpoon = New(Harpoon);
            harpoon.School = School.Physical;
            harpoon.Resolve = use =>
            {
                if (use.World.Pull(use.Caster, use.Target, HarpoonDistance, HarpoonSeconds, Harpoon)) Caught(use);
            };

            // Around the hunter: the balance gives it a radius and no range.
            AbilityDefinition huntingGround = New(HuntingGround);
            huntingGround.Target = TargetKind.Self;
            huntingGround.Resolve = use =>
            {
                foreach (string trap in new[] { FrostTrap, SpikeTrap }) use.Caster.cooldowns.Remove(trap);
                use.World.Place(new Zone(HuntingGround, use.Caster, use.Caster.Position, use.Number(BalanceKeys.Radius), use.Number(BalanceKeys.Duration))
                {
                    Interval = HuntingGroundInterval,
                    Pulse = victim =>
                    {
                        const float lasts = HuntingGroundInterval + AreaMargin;
                        if (!use.World.Renew(use.Caster, victim, HuntingGround, lasts))
                            use.World.ApplyEffect(use.Caster, victim, new Effect(HuntingGround, lasts) { Harmful = true, Slow = HuntingGroundSlow, Reveals = true });
                    }
                });
            };

            AbilityDefinition pounce = New(Pounce);
            pounce.School = School.Physical;
            pounce.OffGlobalCooldown = true;
            pounce.Condition = HoundCanMove;
            pounce.Resolve = use =>
            {
                CombatUnit hound = use.World.SummonOf(use.Caster);
                hound.Position = use.Target.Position - use.Target.Forward;
                use.Apply(new Effect(Pounce, use.Number(BalanceKeys.Duration)) { Harmful = true, Control = ControlCategory.Stun });
            };

            AbilityDefinition protector = New(Protector);
            protector.Target = TargetKind.Self;
            protector.OffGlobalCooldown = true;
            protector.Condition = use => use.World.SummonOf(use.Caster) != null;
            protector.Resolve = use => use.Apply(new Effect(Protector, use.Number(BalanceKeys.Duration)) { Redirects = true });

            AbilityDefinition stampede = New(Stampede);
            stampede.School = School.Physical;
            stampede.Resolve = Charge;

            return new[]
            {
                steadyShot, piercingArrow, poisonArrow, attackOrder, throatShot, frostTrap, retreat, huntingNet, instinct, hawkEye,
                precisionShot, whistlingArrow, impossibleShot, spikeTrap, harpoon, huntingGround, pounce, protector, stampede
            };
        }

        private static bool HoundCanMove(AbilityUse use) => use.World.SummonOf(use.Caster)?.CanMove == true;

        private static float ArmTime(CombatUnit hunter) => Mathf.Max(0f, FrostTrapArmTime + hunter.Talent(HunterTalents.HiddenTraps));

        private static bool InHuntingGround(AbilityUse use)
        {
            foreach (Zone zone in use.World.Zones)
                if (zone.Id == HuntingGround && zone.Owner == use.Caster) return true;
            return false;
        }

        /// <summary>An enemy fell in a trap, the net or the harpoon.</summary>
        private static void Caught(AbilityUse use) => use.World.AddResource(use.Caster, use.Caster.Talent(HunterTalents.Ingenuity));

        private static void LeftTrap(AbilityUse use, CombatUnit victim)
        {
            if (use.Caster.TalentRank(HunterTalents.PatientHunter) > 0)
                use.World.ApplyEffect(use.Caster, victim, new Effect(HunterTalents.PatientHunter, HunterTalents.PatientHunterSeconds) { Harmful = true });
        }

        private static Zone NewSpikes(AbilityUse use)
        {
            float interval = use.Number(BalanceKeys.Interval), duration = use.Number(BalanceKeys.Duration);
            float damage = use.Damage * interval / duration;
            return new Zone(SpikeTrap, use.Caster, use.Point, use.Number(BalanceKeys.Radius), duration)
            {
                ArmTime = ArmTime(use.Caster),
                Interval = interval,
                Pulse = victim =>
                {
                    if (!use.World.Renew(use.Caster, victim, SpikeTrap, interval + AreaMargin))
                    {
                        bool applied = use.World.ApplyEffect(use.Caster, victim, new Effect(SpikeTrap, interval + AreaMargin)
                        {
                            Harmful = true,
                            DispelType = DispelType.Bleed,
                            Slow = SpikeTrapSlow,
                            Ended = effect => LeftTrap(use, effect.Target)
                        });
                        if (applied) Caught(use);
                    }
                    use.World.DealDamage(use.Caster, victim, damage, School.Physical, SpikeTrap, from: victim.Find(SpikeTrap, use.Caster));
                }
            };
        }

        /// <summary>Hits every enemy on a line from the hunter through the target.</summary>
        private static void Charge(AbilityUse use)
        {
            Vector3 way = Vector3.ProjectOnPlane(use.Target.Position - use.Caster.Position, Vector3.up).normalized;
            float length = use.Caster.RangeOf(use.Ability);
            // A copy, because a hit can change the list.
            foreach (CombatUnit unit in new List<CombatUnit>(use.World.Units))
            {
                if (unit.Team == use.Caster.Team || unit.IsDead) continue;
                Vector3 offset = Vector3.ProjectOnPlane(unit.Position - use.Caster.Position, Vector3.up);
                float along = Vector3.Dot(offset, way);
                if (along < 0f || along > length || (offset - way * along).magnitude > StampedeWidth / 2f) continue;
                use.World.DealDamage(use.Caster, unit, use.Damage, School.Physical, Stampede);
                use.World.ApplyEffect(use.Caster, unit, new Effect(Stampede, use.Number(BalanceKeys.Duration)) { Harmful = true, Control = ControlCategory.Stun });
            }
        }
    }
}
