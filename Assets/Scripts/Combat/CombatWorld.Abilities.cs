using FourPillars.Core;
using UnityEngine;

namespace FourPillars.Combat
{
    public sealed partial class CombatWorld
    {
        private readonly float queueWindow;

        /// <summary>Asks to use an ability. On anything but Started or Queued nothing changed.</summary>
        /// <param name="target">For an enemy ability. Without it, the unit's own target.</param>
        public CastResult Use(CombatUnit caster, AbilityDefinition ability, CombatUnit target = null, Vector3 point = default)
        {
            AbilityUse use = NewUse(caster, ability, target, point);
            CastResult result = Check(use);
            if ((result == CastResult.GlobalCooldown || result == CastResult.Busy) && WaitFor(caster) <= queueWindow)
            {
                caster.queued = use;
                return CastResult.Queued;
            }
            if (result == CastResult.Started) Begin(use);
            return result;
        }

        /// <summary>What Use would answer, without using it. A wait shows as GlobalCooldown or Busy, never as Queued.</summary>
        public CastResult CanUse(CombatUnit caster, AbilityDefinition ability, CombatUnit target = null, Vector3 point = default) =>
            Check(NewUse(caster, ability, target, point));

        public float CooldownLeft(CombatUnit unit, string abilityId) =>
            unit.cooldowns.TryGetValue(abilityId, out double endsAt) ? Remaining(endsAt) : 0f;

        public float GlobalCooldownLeft(CombatUnit unit) => Remaining(unit.globalCooldownEndsAt);

        /// <summary>Seconds left of an interruption on a school.</summary>
        public float SchoolLockLeft(CombatUnit unit, School school) => Remaining(unit.schoolLocks[(int)school]);

        /// <summary>Cuts what the target is casting and locks that school. Does nothing if it is not casting.</summary>
        public bool Interrupt(CombatUnit source, CombatUnit target, float lockSeconds)
        {
            if (target.Cast == null || target.effects.Exists(e => e.ImmuneToDamage)) return false;
            AbilityDefinition ability = target.Cast.Ability;
            target.Cast = null;
            target.queued = null;
            if (ability.School != School.None)
                target.schoolLocks[(int)ability.School] = System.Math.Max(target.schoolLocks[(int)ability.School], Now + lockSeconds);
            Raise(CombatEventType.Interrupted, source, target, ability.Id, lockSeconds);
            return true;
        }

        public void CancelCast(CombatUnit unit)
        {
            unit.queued = null;
            if (unit.Cast == null) return;
            string id = unit.Cast.Ability.Id;
            unit.Cast = null;
            Raise(CombatEventType.CastCancelled, unit, unit, id);
        }

        public bool HasLineOfSight(CombatUnit from, CombatUnit to) => IsClear(from.Position, to.Position);

        /// <summary>Nothing blocks sight between two places on the floor.</summary>
        public bool IsClear(Vector3 from, Vector3 to)
        {
            Vector3 chest = Vector3.up * CombatRules.ChestHeight;
            return hasLineOfSight(from + chest, to + chest);
        }

        public static bool IsInFront(CombatUnit unit, Vector3 point) => IsInFront(unit, point, 0f);

        private static bool IsInFront(CombatUnit unit, Vector3 point, float slack)
        {
            Vector3 direction = Vector3.ProjectOnPlane(point - unit.Position, Vector3.up);
            // One on top of the other has no front.
            return direction.magnitude < CombatRules.SamePlaceDistance
                || Vector3.Angle(Vector3.ProjectOnPlane(unit.Forward, Vector3.up), direction) <= CombatRules.FrontConeDegrees / 2f + slack;
        }

        /// <summary>Looks at the target well enough to attack it.</summary>
        public static bool Faces(CombatUnit unit, CombatUnit target) => unit.AutoFace || IsInFront(unit, target.Position, unit.FrontSlack);

        public static bool IsBehind(CombatUnit unit, CombatUnit target)
        {
            Vector3 direction = Vector3.ProjectOnPlane(unit.Position - target.Position, Vector3.up);
            return direction.sqrMagnitude > 0.0001f
                && Vector3.Angle(-Vector3.ProjectOnPlane(target.Forward, Vector3.up), direction) <= CombatRules.BackConeDegrees / 2f;
        }

        private AbilityUse NewUse(CombatUnit caster, AbilityDefinition ability, CombatUnit target, Vector3 point) => new AbilityUse
        {
            World = this,
            Ability = ability,
            Caster = caster,
            Target = ability.Target == TargetKind.Self ? caster : ability.Target == TargetKind.Enemy ? target ?? caster.Target : null,
            Point = point
        };

        private float Remaining(double time) => time - Now <= Epsilon ? 0f : (float)(time - Now);

        private float WaitFor(CombatUnit unit)
        {
            float cast = unit.Cast == null ? 0f : Remaining(unit.Cast.EndsAt);
            return Mathf.Max(cast, GlobalCooldownLeft(unit));
        }

        private CastResult Check(AbilityUse use)
        {
            CombatUnit caster = use.Caster;
            AbilityDefinition ability = use.Ability;
            bool isSpell = ability.School != School.None && ability.School != School.Physical;
            float castTime = caster.Number(ability, BalanceKeys.CastTime);

            if (caster.IsDead || caster.dying) return CastResult.Dead;
            if (!caster.CanAct) return CastResult.Controlled;
            if (Truce && ability.Target != TargetKind.Self) return CastResult.NotAllowed;
            if (ability.Moves && !caster.CanMove) return CastResult.Rooted;
            if (isSpell && caster.Has(ControlCategory.Silence)) return CastResult.Silenced;
            if (ability.WeaponAttack && caster.Has(ControlCategory.Disarm)) return CastResult.Disarmed;
            if (ability.School != School.None && SchoolLockLeft(caster, ability.School) > 0f) return CastResult.SchoolLocked;
            if (caster.Number(ability, BalanceKeys.Cost) > caster.Resource) return CastResult.NotEnoughResource;

            CastResult target = CheckTarget(use);
            if (target != CastResult.Started) return target;
            if (ability.Condition != null && !ability.Condition(use)) return CastResult.NotAllowed;
            if (caster.IsMoving && !ability.CastWhileMoving && (ability.Channeled || castTime > 0f)) return CastResult.Moving;

            // A cooldown that ends with the wait does not stop the queue.
            float cooldown = CooldownLeft(caster, ability.Id);
            if (cooldown > 0f && (ability.OffGlobalCooldown || cooldown > WaitFor(caster))) return CastResult.OnCooldown;
            bool isInstantExtra = ability.OffGlobalCooldown && !ability.Channeled && castTime <= 0f;
            if (caster.Cast != null && !isInstantExtra) return CastResult.Busy;
            if (!ability.OffGlobalCooldown && GlobalCooldownLeft(caster) > 0f) return CastResult.GlobalCooldown;
            return CastResult.Started;
        }

        private CastResult CheckTarget(AbilityUse use)
        {
            if (use.Ability.Target == TargetKind.Self) return CastResult.Started;
            CombatUnit caster = use.Caster;
            float range = caster.RangeOf(use.Ability) + RangeTolerance;
            if (use.Ability.Target == TargetKind.Ground)
            {
                if (Vector3.Distance(caster.Position, use.Point) > range) return CastResult.OutOfRange;
                return IsClear(caster.Position, use.Point) ? CastResult.Started : CastResult.NoLineOfSight;
            }

            if (!CanTarget(caster, use.Target)) return CastResult.NoTarget;
            if (Vector3.Distance(caster.Position, use.Target.Position) > range) return CastResult.OutOfRange;
            if (!use.Ability.AnyFacing && !Faces(caster, use.Target)) return CastResult.NotInFront;
            return HasLineOfSight(caster, use.Target) ? CastResult.Started : CastResult.NoLineOfSight;
        }

        /// <summary>An enemy it can pick as a target.</summary>
        public static bool CanTarget(CombatUnit unit, CombatUnit other) => IsEnemy(unit, other) && CanSee(unit, other);

        private static bool IsEnemy(CombatUnit unit, CombatUnit other) =>
            other != null && !other.IsDead && !other.dying && other.Team != unit.Team;

        private void Begin(AbilityUse use)
        {
            CombatUnit caster = use.Caster;
            AbilityDefinition ability = use.Ability;
            use.FromStealth = caster.IsStealthed;
            if (ability.Target == TargetKind.Enemy && !ability.KeepsStealth) RemoveWhere(caster, e => e.Stealth);
            if (!ability.OffGlobalCooldown)
            {
                caster.queued = null;
                caster.globalCooldownEndsAt = Now + Math.GlobalCooldown(caster.Haste);
            }

            if (ability.Channeled)
            {
                float duration = caster.Number(ability, BalanceKeys.Duration);
                use.PulseCount = Mathf.Max(1, Mathf.RoundToInt(duration / ability.Data.Values.Get(BalanceKeys.Interval)));
                Pay(use);
                caster.Cast = new Cast { Use = use, StartedAt = Now, EndsAt = Now + duration };
                Raise(CombatEventType.CastStarted, caster, use.Target, ability.Id, duration);
                ability.ChannelStarted?.Invoke(use);
                return;
            }

            float castTime = CombatMath.WithHaste(caster.Number(ability, BalanceKeys.CastTime), caster.Haste);
            if (castTime <= 0f)
            {
                Finish(use);
                return;
            }
            caster.Cast = new Cast { Use = use, StartedAt = Now, EndsAt = Now + castTime };
            Raise(CombatEventType.CastStarted, caster, use.Target, ability.Id, castTime);
        }

        private void Finish(AbilityUse use)
        {
            Pay(use);
            Raise(CombatEventType.CastFinished, use.Caster, use.Target, use.Ability.Id);
            use.Ability.Resolve?.Invoke(use);
        }

        private void Pay(AbilityUse use)
        {
            AddResource(use.Caster, -use.Number(BalanceKeys.Cost));
            float cooldown = use.Number(BalanceKeys.Cooldown);
            if (cooldown > 0f && use.Ability.SkipsCooldown?.Invoke(use) != true) use.Caster.cooldowns[use.Ability.Id] = Now + cooldown;
        }

        private void TickCast(CombatUnit unit)
        {
            Cast cast = unit.Cast;
            if (cast == null) return;
            if (unit.IsMoving && !cast.Ability.CastWhileMoving)
            {
                CancelCast(unit);
                return;
            }

            if (cast.Ability.Channeled) TickChannel(unit, cast);
            else if (Now + Epsilon >= cast.EndsAt)
            {
                unit.Cast = null;
                if (StillValid(cast.Use)) Finish(cast.Use);
                else Raise(CombatEventType.CastCancelled, unit, cast.Use.Target, cast.Ability.Id);
            }
        }

        private void TickChannel(CombatUnit unit, Cast cast)
        {
            double interval = (cast.EndsAt - cast.StartedAt) / cast.Use.PulseCount;
            while (unit.Cast == cast && Now + Epsilon >= cast.StartedAt + (cast.PulsesDone + 1) * interval)
            {
                if (!StillValid(cast.Use))
                {
                    unit.Cast = null;
                    unit.queued = null;
                    Raise(CombatEventType.CastCancelled, unit, cast.Use.Target, cast.Ability.Id);
                    return;
                }
                cast.PulsesDone++;
                Raise(CombatEventType.ChannelPulse, unit, cast.Use.Target, cast.Ability.Id);
                cast.Ability.Resolve?.Invoke(cast.Use);
                if (cast.PulsesDone < cast.Use.PulseCount || unit.Cast != cast) continue;
                unit.Cast = null;
                Raise(CombatEventType.CastFinished, unit, cast.Use.Target, cast.Ability.Id);
            }
        }

        /// <summary>A target that died, vanished, went behind a pillar or is no longer in front makes the cast fail when it ends.</summary>
        private bool StillValid(AbilityUse use) => use.Ability.Target != TargetKind.Enemy
            || (CanTarget(use.Caster, use.Target) && (use.Ability.AnyFacing || Faces(use.Caster, use.Target)) && HasLineOfSight(use.Caster, use.Target));

        private void TickQueue(CombatUnit unit)
        {
            if (unit.queued == null || unit.Cast != null || GlobalCooldownLeft(unit) > 0f) return;
            AbilityUse use = unit.queued;
            unit.queued = null;
            if (Check(use) == CastResult.Started) Begin(use);
        }

        /// <summary>Keeps going during casts. It leaves incapacitated and disoriented targets alone so it does not free them.</summary>
        private void TickAutoAttack(CombatUnit unit)
        {
            CombatUnit target = unit.Target;
            if (Now + Epsilon < unit.nextAttackAt || !IsInReach(unit) || !Faces(unit, target)) return;
            if (unit.AutoFace && !IsInFront(unit, target.Position)) unit.Forward = Vector3.ProjectOnPlane(target.Position - unit.Position, Vector3.up).normalized;

            unit.nextAttackAt = Now + unit.AttackInterval;
            DealDamage(unit, target, unit.AttackDamage, School.Physical, CombatRules.AutoAttackId);
        }

        /// <summary>It would be attacking its target if it looked at it.</summary>
        public bool HasItsBackTurned(CombatUnit unit) => IsInReach(unit) && !Faces(unit, unit.Target);

        /// <summary>It can attack its target, wherever it looks.</summary>
        private bool IsInReach(CombatUnit unit)
        {
            CombatUnit target = unit.Target;
            if (Truce || !unit.CanAct || unit.Has(ControlCategory.Disarm) || unit.IsStealthed || !CanTarget(unit, target)) return false;
            if (target.Has(ControlCategory.Incapacitate) || target.Has(ControlCategory.Disorient)) return false;
            return InAttackRange(unit, target);
        }

        /// <summary>Near enough for its automatic attacks, and in sight.</summary>
        public bool InAttackRange(CombatUnit unit, CombatUnit target) =>
            Vector3.Distance(unit.Position, target.Position) <= unit.AttackRange + RangeTolerance && HasLineOfSight(unit, target);

        private void CancelCastIfControlled(CombatUnit unit, Effect effect)
        {
            if (effect.Incapacitates)
            {
                CancelCast(unit);
                return;
            }
            if (unit.Cast == null) return;
            School school = unit.Cast.Ability.School;
            bool silenced = effect.Control == ControlCategory.Silence && school != School.None && school != School.Physical;
            bool disarmed = effect.Control == ControlCategory.Disarm && unit.Cast.Ability.WeaponAttack;
            if (silenced || disarmed) CancelCast(unit);
        }
    }
}
