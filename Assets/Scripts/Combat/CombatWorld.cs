using System;
using System.Collections.Generic;
using FourPillars.Core;
using UnityEngine;

namespace FourPillars.Combat
{
    /// <summary>
    /// Runs a fight. It only advances with Tick, and only the server runs it for real.
    /// This part has damage, healing and effects; the others, abilities and the state that travels.
    /// </summary>
    public sealed partial class CombatWorld
    {
        // Ticks and casts that end "now" must not wait a frame because of rounding.
        private const double Epsilon = 1e-6;

        private readonly Balance balance;
        private readonly Func<float> random;
        private readonly Func<Vector3, Vector3, bool> hasLineOfSight;
        private readonly List<CombatUnit> units = new List<CombatUnit>();
        private readonly List<Zone> zones = new List<Zone>();
        private readonly List<Effect> effectBuffer = new List<Effect>();

        public CombatMath Math { get; }
        /// <summary>Up to here it is hand to hand.</summary>
        public float MeleeRange => balance.General.Get(BalanceKeys.MeleeRange);
        public double Now { get; private set; }
        public IReadOnlyList<CombatUnit> Units => units;
        public IReadOnlyList<Zone> Zones => zones;
        /// <summary>Healing removed by the Crimson Tide, as a fraction. The round sets it.</summary>
        public float Tide;
        /// <summary>Nobody can hurt anybody: before and after each round.</summary>
        public bool Truce { get; private set; }
        /// <summary>Extra range accepted, to make up for network delay.</summary>
        public float RangeTolerance;

        public event Action<CombatEvent> Happened;

        /// <param name="random">From 0 to 1. Only criticals use it.</param>
        /// <param name="hasLineOfSight">Between two points at chest height.</param>
        public CombatWorld(Balance balance, Func<float> random, Func<Vector3, Vector3, bool> hasLineOfSight)
        {
            this.balance = balance;
            this.random = random;
            this.hasLineOfSight = hasLineOfSight;
            Math = new CombatMath(balance);
            queueWindow = balance.General.Get(BalanceKeys.QueueWindow);
        }

        public CombatUnit AddUnit(string name, string classId, int team)
        {
            var unit = new CombatUnit(name, balance.Class(classId), team, balance);
            units.Add(unit);
            ClassKits.OnAdded(this, unit);
            return unit;
        }

        /// <summary>Adds something to hit: it has the health and armor of that class, does nothing and never dies.</summary>
        public CombatUnit AddDummy(string name, string classId, int team)
        {
            var unit = new CombatUnit(name, balance.Class(classId), team, balance) { IsDummy = true };
            units.Add(unit);
            return unit;
        }

        /// <summary>Adds a creature that fights for its owner and dies with it.</summary>
        public CombatUnit Summon(CombatUnit owner, string name, SummonData data)
        {
            var unit = new CombatUnit(name, owner, data, balance) { Position = owner.Position, Forward = owner.Forward };
            units.Add(unit);
            return unit;
        }

        /// <summary>The living summon of a unit, or null.</summary>
        public CombatUnit SummonOf(CombatUnit owner) => units.Find(u => u.Owner == owner && !u.IsDead && !u.dying);

        public Zone Place(Zone zone)
        {
            zone.ArmedAt = Now + zone.ArmTime;
            zone.EndsAt = (zone.Pulse != null ? zone.ArmedAt : Now) + zone.Duration;
            zones.Add(zone);
            return zone;
        }

        public void SetTruce(bool truce)
        {
            Truce = truce;
            if (!truce) return;
            foreach (CombatUnit unit in units) CancelCast(unit);
        }

        /// <summary>Changes the talents of a player, who starts over with them. For the preparation and between rounds.</summary>
        /// <param name="build">Null for none.</param>
        public void SetBuild(CombatUnit unit, TalentBuild build)
        {
            if (build != null && build.ClassId != unit.Class.Id) throw new ArgumentException($"That build is for '{build.ClassId}'.");
            if (build?.Problem() is string problem) throw new ArgumentException(problem);
            ForceBuild(unit, build);
        }

        /// <summary>Without checking the rules of the build.</summary>
        internal void ForceBuild(CombatUnit unit, TalentBuild build)
        {
            unit.SetBuild(build);
            // Its summons use the same talents.
            foreach (CombatUnit other in units)
            {
                if (other != unit && other.Owner != unit) continue;
                other.Passives.Setup(other);
                other.Restart(balance);
            }
            unit.Passives.RoundStarted(this, unit);
        }

        /// <summary>Brings a summon back next to its owner.</summary>
        internal void Revive(CombatUnit summon)
        {
            summon.Restart(balance);
            summon.Position = summon.Owner.Position;
        }

        /// <summary>Everyone back to how they entered, for a new round. Positions stay.</summary>
        public void Restart()
        {
            zones.Clear();
            Tide = 0f;
            foreach (CombatUnit unit in units) unit.Restart(balance);
            foreach (CombatUnit unit in units)
                if (unit.Owner == null) unit.Passives.RoundStarted(this, unit);
        }

        public void Tick(float seconds)
        {
            if (IsReplica)
            {
                TickReplica(seconds);
                return;
            }
            Now += seconds;
            // By index: an ability can add a unit in the middle of a tick.
            for (int i = 0; i < units.Count; i++) TickEffects(units[i]);
            TickZones();
            // Every effect ticks before anyone dies, so two units can fall at once.
            FinishDeaths();
            for (int i = 0; i < units.Count; i++)
            {
                CombatUnit unit = units[i];
                if (unit.Owner == null) unit.Passives.Tick(this, unit);
                if (unit.IsDead) continue;
                if (unit.IsMoving) unit.LastMovedAt = Now;
                if (unit.IsDummy && !InCombat(unit)) unit.Health = unit.MaxHealth;
                unit.Resource = Mathf.Min(unit.MaxResource, unit.Resource + unit.ResourceRegen * seconds);
                if (unit.Target != null && !CanSee(unit, unit.Target)) unit.Target = null;
                TickCast(unit);
                TickQueue(unit);
                TickAutoAttack(unit);
            }
            FinishDeaths();
        }

        public float MoveSpeed(CombatUnit unit) =>
            Math.MoveSpeed(unit.BaseSpeed * (1f + unit.Sum(e => e.SpeedBonus)), unit.Sum(e => e.Slow) + FromEnemies(unit, (enemy, target) => enemy.Passives.SlowOn(enemy, target)));

        private float FromEnemies(CombatUnit target, Func<CombatUnit, CombatUnit, float> field)
        {
            float total = 0f;
            foreach (CombatUnit unit in units)
                if (unit.Owner == null && unit.Team != target.Team) total += field(unit, target);
            return total;
        }

        internal bool Roll(float chance) => random() < chance;

        /// <summary>Applies the attacker's and target's bonuses to a base amount. Returns the damage done, shields included.</summary>
        public float DealDamage(CombatUnit source, CombatUnit target, float baseAmount, School school, string id,
            DamageModifiers modifiers = default, bool trueDamage = false, Effect from = null)
        {
            if (from == null && IsSpell(school)) target = Redirect(target);
            if (target.IsDead || target.dying || Truce) return 0f;
            if (IsImmune(target, school))
            {
                Raise(CombatEventType.Immune, source, target, id);
                return 0f;
            }

            if (from == null && Parry(source, target, id)) return 0f;

            var hit = new Hit(source, target, id, school, from);
            CombatUnit player = source.Owner ?? source;
            AddBonuses(hit, ref modifiers);
            if (trueDamage) modifiers.Mitigation = 0f;
            modifiers.Critical |= random() < source.CritChance;
            float damage = Math.Damage(baseAmount, modifiers);
            if (damage <= 0f) return 0f;

            Fight(source, target);
            float left = AbsorbDamage(source, target, damage, id);
            target.Health = Mathf.Max(0f, target.Health - left);
            if (target.IsDummy && target.Health <= 0f) target.Health = target.MaxHealth;
            if (left > 0f) Raise(CombatEventType.Damage, source, target, id, left, modifiers.Critical, periodic: from != null);

            if (target.Health <= 0f) target.dying = true;
            else BreakControls(target, damage);
            player.Passives.HitDone(this, player, hit, modifiers.Critical);
            return damage;
        }

        /// <summary>Everything the talents and effects of both sides change in a hit, except the critical.</summary>
        private void AddBonuses(in Hit hit, ref DamageModifiers modifiers)
        {
            CombatUnit player = hit.Source.Owner ?? hit.Source;
            player.Passives.ModifyHit(this, player, hit, ref modifiers);
            modifiers.Bonus += hit.Source.Sum(e => e.DamageBonus);
            modifiers.ConditionalTalentBonus += hit.Source.Sum(e => e.ConditionalTalentBonus);
            modifiers.Reduction += hit.Target.Sum(e => e.DamageReduction);
            if (hit.School == School.Physical) modifiers.Reduction += hit.Target.PhysicalReduction;
            modifiers.Mitigation = hit.Target.Mitigation(hit.School);
        }

        public float Heal(CombatUnit source, CombatUnit target, float baseAmount, string id)
        {
            if (target.IsDead || target.dying) return 0f;
            bool critical = random() < source.CritChance;
            float amount = Math.Healing(baseAmount, 0f, critical, Tide,
                target.Sum(e => e.HealingReduction) + FromEnemies(target, (enemy, healed) => enemy.Passives.HealingReductionOn(enemy, healed)));
            amount = Mathf.Min(amount, target.MaxHealth - target.Health);
            target.Health += amount;
            if (amount > 0f) Raise(CombatEventType.Healing, source, target, id, amount, critical);
            return amount;
        }

        /// <summary>Adds to the resource, or takes from it if negative.</summary>
        public void AddResource(CombatUnit unit, float amount) =>
            unit.Resource = Mathf.Clamp(unit.Resource + amount, 0f, unit.MaxResource);

        public void AddComboPoints(CombatUnit unit, int amount) =>
            unit.ComboPoints = Mathf.Clamp(unit.ComboPoints + amount, 0, CombatRules.MaxComboPoints);

        public bool InCombat(CombatUnit unit) => Now - unit.LastFightAt < CombatRules.LeaveCombatSeconds - Epsilon;

        /// <summary>A stealthed enemy is only seen up close and in front, unless it is marked. Nobody sees into a veil from outside.</summary>
        public static bool CanSee(CombatUnit viewer, CombatUnit other) =>
            viewer.Team == other.Team || (!other.effects.Exists(e => e.Veil != null && !e.Veil.Contains(viewer.Position)) && Notices(viewer, other));

        private static bool Notices(CombatUnit viewer, CombatUnit other) => !other.IsStealthed || other.IsRevealed
            || (Vector3.Distance(viewer.Position, other.Position) <= CombatRules.StealthSightDistance + other.DetectionBonus && IsInFront(viewer, other.Position));

        /// <returns>False if the target is dead or immune.</returns>
        public bool ApplyEffect(CombatUnit source, CombatUnit target, Effect effect)
        {
            if (effect.Target != null) throw new InvalidOperationException($"Effect '{effect.Id}' was already applied. Create a new one.");
            if (effect.Harmful && (effect.Control != null || IsSpell(effect.School))) target = Redirect(target);
            if (target.IsDead || target.dying || (Truce && effect.Harmful)) return false;
            if (effect.Stealth && target.effects.Exists(e => e.BlocksStealth)) return false;

            if (effect.Harmful && Parry(source, target, effect.Id)) return false;

            float duration = effect.Duration;
            bool immune = effect.Harmful && IsImmune(target, effect.School);
            if (!immune && effect.Control is ControlCategory category)
            {
                duration = target.effects.Exists(e => e.ImmuneToControl) ? 0f : target.diminishing.Apply(category, duration, Now);
                immune = duration <= 0f;
            }
            if (immune)
            {
                Raise(CombatEventType.Immune, source, target, effect.Id);
                return false;
            }

            // The new one counts for diminishing returns already, so the old one leaves without resetting them.
            Effect previous = target.Find(effect.Id, source);
            if (previous != null) Detach(previous);

            effect.Source = source;
            effect.Target = target;
            effect.StartedAt = Now;
            effect.EndsAt = Now + duration;
            effect.Active = true;
            if (effect.PeriodicDamage > 0f || effect.PeriodicHealing > 0f)
            {
                effect.TickCount = Mathf.Max(1, Mathf.FloorToInt(duration / effect.TickInterval + 0.001f));
                effect.DamagePerTick = effect.PeriodicDamage / effect.TickCount;
                effect.HealingPerTick = effect.PeriodicHealing / effect.TickCount;
            }
            target.effects.Add(effect);
            if (effect.Harmful) Fight(source, target);
            Raise(CombatEventType.EffectApplied, source, target, effect.Id, duration);

            CancelCastIfControlled(target, effect);
            return true;
        }

        /// <summary>Makes an effect last that long from now, without losing the tick on its way.</summary>
        /// <returns>False if the target does not have it.</returns>
        internal bool Renew(CombatUnit source, CombatUnit target, string id, float duration)
        {
            Effect effect = target.Find(id, source);
            if (effect == null) return false;
            effect.EndsAt = Now + duration;
            if (effect.TickCount > 0) effect.TickCount = Mathf.FloorToInt((float)(effect.EndsAt - effect.StartedAt) / effect.TickInterval + 0.001f);
            return true;
        }

        /// <summary>Drags a unit towards another one, up to its side. Walls stop it.</summary>
        internal bool Pull(CombatUnit source, CombatUnit target, float distance, float seconds, string id)
        {
            if (target.IsDead || target.dying || Truce) return false;
            if (IsImmune(target, School.Physical) || target.effects.Exists(e => e.ImmuneToControl))
            {
                Raise(CombatEventType.Immune, source, target, id);
                return false;
            }
            Vector3 way = Vector3.ProjectOnPlane(source.Position - target.Position, Vector3.up);
            float length = Mathf.Min(distance, way.magnitude - CombatRules.PullStopDistance);
            if (length > 0f) target.PendingLeap = new Leap(way.normalized * length, seconds);
            Fight(source, target);
            return true;
        }

        /// <summary>Ends the poisons and bleeds of a unit on the target, with all their damage left, and starts them over.</summary>
        internal void Detonate(CombatUnit source, CombatUnit target)
        {
            foreach (Effect effect in target.effects.FindAll(e => e.Source == source && e.IsPoisonOrBleed))
            {
                float left = effect.DamagePerTick * (effect.TickCount - effect.TicksDone);
                if (left > 0f) DealDamage(source, target, left, effect.School, effect.Id, from: effect);
                if (target.dying) return;
                if (!effect.Active) continue;
                effect.StartedAt = Now;
                effect.EndsAt = Now + effect.Duration;
                effect.TicksDone = 0;
                if (effect.PeriodicDamage > 0f) effect.TickCount = Mathf.Max(1, Mathf.FloorToInt(effect.Duration / effect.TickInterval + 0.001f));
                Raise(CombatEventType.EffectApplied, source, target, effect.Id, effect.Duration);
            }
        }

        /// <summary>Whether the target stopped a melee attack. It does it once, but with everything that attack does.</summary>
        private bool Parry(CombatUnit source, CombatUnit target, string id)
        {
            Effect guard = target.effects.Find(e => e.Parried != null);
            if (guard == null || source.Team == target.Team || !IsMelee(source, id)) return false;
            Raise(CombatEventType.Immune, source, target, id);
            if (guard.ParryUsed) return true;
            guard.ParryUsed = true;
            // Until the next tick, like a redirection.
            guard.EndsAt = System.Math.Min(guard.EndsAt, Now);
            guard.Parried(source);
            return true;
        }

        private bool IsMelee(CombatUnit source, string id)
        {
            float melee = MeleeRange;
            if (source.Owner != null || id == CombatRules.AutoAttackId) return source.AttackRange <= melee;
            foreach (AbilityDefinition ability in source.Abilities)
                if (ability.Id == Effect.KeyOf(id)) return ability.Target != TargetKind.Ground && source.Number(ability, BalanceKeys.Range) <= melee;
            return false;
        }

        private static bool IsSpell(School school) => school != School.None && school != School.Physical;

        private CombatUnit Redirect(CombatUnit target)
        {
            Effect guard = target.effects.Find(e => e.Redirects);
            CombatUnit summon = guard == null ? null : SummonOf(target);
            if (summon == null) return target;
            // Until the next tick, so everything the same ability does goes to the same place.
            guard.EndsAt = System.Math.Min(guard.EndsAt, Now);
            return summon;
        }

        public void RemoveEffect(Effect effect)
        {
            if (!effect.Active) return;
            Detach(effect);
            if (effect.Control is ControlCategory category && !effect.Target.Has(category))
                effect.Target.diminishing.EndedEarly(category, Now);
        }

        /// <summary>Removes harmful effects of one type. Bleeds and physical effects cannot be dispelled.</summary>
        /// <returns>How many it removed.</returns>
        /// <param name="by">Who removes them. The target itself if null.</param>
        public int Dispel(CombatUnit target, DispelType type, CombatUnit by = null) =>
            type == DispelType.Physical || type == DispelType.Bleed ? 0 : Cleanse(target, type, by);

        /// <summary>For the few things that also stop bleeds.</summary>
        internal int Cleanse(CombatUnit target, DispelType type, CombatUnit by = null)
        {
            List<Effect> found = target.effects.FindAll(e => e.Harmful && e.DispelType == type);
            foreach (Effect effect in found) RemoveEffect(effect);
            if (type != DispelType.Poison) return found.Count;
            var owners = new HashSet<CombatUnit>();
            foreach (Effect effect in found)
                if (owners.Add(effect.Source)) effect.Source.Passives.PoisonDispelled(this, effect.Source, by ?? target);
            return found.Count;
        }

        internal void RemoveStealth(CombatUnit unit) => RemoveWhere(unit, e => e.Stealth);

        public void RemoveControl(CombatUnit unit, ControlCategory category) => RemoveWhere(unit, e => e.Control == category);

        /// <summary>Usable while controlled: removes every control and gives a moment of immunity to them.</summary>
        public CastResult BreakFree(CombatUnit unit)
        {
            if (unit.IsDead) return CastResult.Dead;
            if (CooldownLeft(unit, CombatRules.BreakFreeId) > 0f) return CastResult.OnCooldown;
            unit.cooldowns[CombatRules.BreakFreeId] = Now + CombatRules.BreakFreeCooldown;
            RemoveWhere(unit, e => e.Control != null);
            ApplyEffect(unit, unit, new Effect(CombatRules.BreakFreeId, CombatRules.BreakFreeImmunity) { ImmuneToControl = true });
            return CastResult.Started;
        }

        private static bool IsImmune(CombatUnit target, School school) => target.effects.Exists(e =>
            e.ImmuneToDamage || (e.ImmuneToSpells && IsSpell(school)));

        private int RemoveWhere(CombatUnit unit, Predicate<Effect> match)
        {
            List<Effect> found = unit.effects.FindAll(match);
            foreach (Effect effect in found) RemoveEffect(effect);
            return found.Count;
        }

        private void Detach(Effect effect)
        {
            effect.Active = false;
            effect.Target.effects.Remove(effect);
            Raise(CombatEventType.EffectRemoved, effect.Source, effect.Target, effect.Id);
            effect.Ended?.Invoke(effect);
        }

        /// <summary>The oldest shield goes first.</summary>
        private float AbsorbDamage(CombatUnit source, CombatUnit target, float damage, string id)
        {
            float left = damage;
            foreach (Effect shield in target.effects.FindAll(e => e.Absorb > 0f))
            {
                float used = Mathf.Min(shield.Absorb, left);
                shield.Absorb -= used;
                left -= used;
                if (shield.Absorb <= 0f) RemoveEffect(shield);
                if (left <= 0f) break;
            }
            if (left < damage) Raise(CombatEventType.Absorbed, source, target, id, damage - left);
            return left;
        }

        private void BreakControls(CombatUnit unit, float damage)
        {
            foreach (Effect effect in unit.effects) effect.DamageSinceStart += damage;
            RemoveWhere(unit, e => e.BrokenByDamage(unit.MaxHealth) || (e.Stealth && Now + Epsilon >= e.StartedAt + e.StealthHolds));
        }

        private void TickEffects(CombatUnit unit)
        {
            if (unit.IsDead) return;
            effectBuffer.Clear();
            effectBuffer.AddRange(unit.effects);
            foreach (Effect effect in effectBuffer)
            {
                while (effect.Active && effect.TicksDone < effect.TickCount
                       && Now + Epsilon >= effect.StartedAt + (effect.TicksDone + 1) * (double)effect.TickInterval)
                {
                    effect.TicksDone++;
                    if (effect.PeriodicDamage > 0f)
                        DealDamage(effect.Source, unit, effect.DamagePerTick, effect.School, effect.Id, from: effect);
                    if (effect.PeriodicHealing > 0f)
                        Heal(effect.Source, unit, effect.HealingPerTick, effect.Id);
                }
                if (effect.Active && Now + Epsilon >= effect.EndsAt) Detach(effect);
            }
        }

        private void Fight(CombatUnit source, CombatUnit target)
        {
            if (source.Team == target.Team) return;
            source.LastFightAt = target.LastFightAt = Now;
        }

        private void TickZones()
        {
            for (int i = zones.Count - 1; i >= 0; i--)
            {
                Zone zone = zones[i];
                if (!Truce && Now + Epsilon >= zone.ArmedAt && zone.Triggered != null)
                {
                    CombatUnit victim = units.Find(u => IsEnemy(zone.Owner, u) && zone.Contains(u.Position));
                    if (victim != null)
                    {
                        zones.RemoveAt(i);
                        zone.Triggered(victim);
                        continue;
                    }
                }
                if (zone.Pulse != null && !Truce) TickPulses(zone);
                if (Now + Epsilon >= zone.EndsAt) zones.RemoveAt(i);
            }
        }

        private void TickPulses(Zone zone)
        {
            int count = Mathf.FloorToInt(zone.Duration / zone.Interval + 0.001f);
            for (; zone.PulsesDone < count && Now + Epsilon >= zone.ArmedAt + zone.PulsesDone * (double)zone.Interval; zone.PulsesDone++)
            {
                // By index: a pulse can add a unit.
                for (int i = 0; i < units.Count; i++)
                {
                    CombatUnit unit = units[i];
                    if (zone.Contains(unit.Position) && (zone.ForAllies ? unit.Team == zone.Owner.Team && !unit.IsDead : IsEnemy(zone.Owner, unit))) zone.Pulse(unit);
                }
            }
        }

        private void FinishDeaths()
        {
            for (int i = 0; i < units.Count; i++)
            {
                CombatUnit unit = units[i];
                if (!unit.dying) continue;
                unit.dying = false;
                unit.IsDead = true;
                unit.DiedAt = Now;
                unit.Cast = null;
                unit.queued = null;
                foreach (Effect effect in unit.effects) effect.Active = false;
                unit.effects.Clear();
                Raise(CombatEventType.Died, null, unit, null);
                // Summons come after their owner in the list, so this same pass gets to them.
                foreach (CombatUnit summon in units)
                    if (summon.Owner == unit && !summon.IsDead) summon.dying = true;
            }
        }

        private void Raise(CombatEventType type, CombatUnit source, CombatUnit target, string id, float amount = 0f, bool critical = false, bool periodic = false) =>
            Happened?.Invoke(new CombatEvent(type, Now, source, target, id, amount, critical, periodic));
    }
}
