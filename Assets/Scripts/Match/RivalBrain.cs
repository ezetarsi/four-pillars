using System.Linq;
using FourPillars.Combat;
using FourPillars.Core;
using UnityEngine;
using UnityEngine.AI;

namespace FourPillars.Match
{
    /// <summary>Plays a fighter with simple rules, for practice. It uses the same abilities as a person and sees no more than one.</summary>
    [RequireComponent(typeof(Fighter))]
    public sealed class RivalBrain : MonoBehaviour
    {
        // How fast it decides, and how long it takes to notice a cast or a control.
        private const float ThinkInterval = 0.25f, Reaction = 0.5f;
        private const float MeleeDistance = 2f, ShootDistance = 24f, SafeDistance = 16f, TooClose = 6f;
        private const float ArrivedDistance = 2f;

        // Where it looks for someone it cannot see.
        private static readonly Vector3[] SearchPoints =
        {
            Vector3.zero, new Vector3(14f, 0f, 12f), new Vector3(-14f, 0f, 12f), new Vector3(-14f, 0f, -12f), new Vector3(14f, 0f, -12f)
        };

        private Fighter fighter;
        private CombatWorld world;
        private CombatUnit unit, enemy;
        private NavMeshPath path;
        private Vector3 search;
        private int searchIndex;
        private float nextThink;

        public void Init(CombatWorld combat)
        {
            world = combat;
            fighter = GetComponent<Fighter>();
            unit = fighter.Unit;
            path = new NavMeshPath();
        }

        private void Update()
        {
            if (unit == null) return;
            if (world.Truce || unit.IsDead)
            {
                fighter.MoveInput = Vector2.zero;
                search = SearchPoints[searchIndex = 0];
                if (world.Truce && unit.Class.Id == RogueKit.ClassId) Use(RogueKit.Stealth);
                return;
            }

            enemy = FindEnemy();
            unit.Target = CombatWorld.CanTarget(unit, enemy) ? enemy : null;
            if (unit.Target != null) search = enemy.Position;
            Move();

            if (Time.time < nextThink) return;
            nextThink = Time.time + ThinkInterval;
            if (IsLongControl()) world.BreakFree(unit);
            if (unit.Class.Id == RogueKit.ClassId) ThinkAsRogue();
            else if (unit.Target != null) ThinkAsHunter();
        }

        private void Move()
        {
            if (unit.Target == null)
            {
                if (Distance(search) < ArrivedDistance) search = SearchPoints[searchIndex = (searchIndex + 1) % SearchPoints.Length];
                Walk(search);
                return;
            }

            float distance = Distance(enemy.Position);
            bool shoots = unit.Class.Id == HunterKit.ClassId;
            bool casting = unit.Cast != null && !unit.Cast.Ability.CastWhileMoving;
            if (!casting && shoots && distance < SafeDistance && (!enemy.CanMove || enemy.Effects.Any(e => e.Slow > 0f))) Flee();
            else if (!casting && (distance > (shoots ? ShootDistance : MeleeDistance) || !world.HasLineOfSight(unit, enemy))) Walk(enemy.Position);
            else
            {
                fighter.MoveInput = Vector2.zero;
                fighter.TurnTowards(enemy.Position);
            }
        }

        /// <summary>Runs away. To shoot meanwhile it jumps, turns in the air, which does not slow it down, and turns back.</summary>
        private void Flee()
        {
            bool shoot = unit.CanMove && world.HasLineOfSight(unit, enemy) && (IsReady(HunterKit.PiercingArrow) || (IsReady(HunterKit.PoisonArrow) && enemy.Find(HunterKit.PoisonArrow, unit) == null));
            if (shoot && !fighter.Airborne) fighter.Jump();
            bool turned = shoot && fighter.Airborne;
            Walk(AwayFromEnemy(), turned ? enemy.Position : (Vector3?)null);
            if (turned && CombatWorld.IsInFront(unit, enemy.Position)) nextThink = 0f;
        }

        /// <summary>It could use it right now if it looked at the enemy.</summary>
        private bool IsReady(string id)
        {
            AbilityDefinition ability = unit.Abilities.FirstOrDefault(a => a.Id == id);
            return ability != null && unit.CanAct && world.GlobalCooldownLeft(unit) <= 0f && world.CooldownLeft(unit, id) <= 0f && unit.Number(ability, BalanceKeys.Cost) <= unit.Resource;
        }

        private void ThinkAsRogue()
        {
            if (unit.Target == null)
            {
                Use(RogueKit.Stealth);
                return;
            }

            float distance = Distance(enemy.Position), life = enemy.Health / enemy.MaxHealth;
            if (IsCasting()) Use(RogueKit.DryKick);
            if (unit.Has(ControlCategory.Root) && distance > MeleeDistance) Use(RogueKit.ActOfAbsence);
            if (distance > TooClose && !Use(RogueKit.BehindTheCurtain) && !unit.IsStealthed) Use(RogueKit.Sprint);

            if (!unit.IsStealthed)
            {
                if (IsCasting() && world.CooldownLeft(unit, RogueKit.DryKick) > 0f && Use(RogueKit.BlindingPowder)) return;
                if (distance <= MeleeDistance * 2f)
                {
                    Use(RogueKit.SteelFlurry);
                    if (IsMeleeNear()) Use(RogueKit.Riposte);
                    if (Use(RogueKit.BladeWaltz)) return;
                }
            }

            bool finish = unit.ComboPoints >= CombatRules.MaxComboPoints - 1 || (unit.ComboPoints > 0 && life < 0.1f);
            if (finish) Use(life > 0.3f && enemy.Find(RogueKit.LaceratingCut, unit) == null ? RogueKit.LaceratingCut : RogueKit.FinalBlow);
            else if (unit.IsStealthed || !enemy.CanAct || !Use(RogueKit.BlindKnuckle)) Use(RogueKit.Stab);
        }

        private void ThinkAsHunter()
        {
            float distance = Distance(enemy.Position);
            if (IsCasting()) Use(HunterKit.ThroatShot);
            if (unit.Health < unit.MaxHealth * 0.4f) Use(HunterKit.SurvivalInstinct);
            if (distance < TooClose)
            {
                if (enemy.CanMove && Use(HunterKit.HuntingNet)) return;
                // The leap goes backwards, so it has to be looking at the enemy.
                if ((CombatWorld.IsInFront(unit, enemy.Position) && Use(HunterKit.Retreat)) || Use(HunterKit.FrostTrap, unit.Position)) return;
            }
            if (distance < SafeDistance && Use(HunterKit.SpikeTrap, enemy.Position)) return;
            Use(HunterKit.HawkEye);
            if (IsCasting()) Use(HunterKit.WhistlingArrow);
            Use(HunterKit.AttackOrder);
            if (enemy.Find(HunterKit.PoisonArrow, unit) == null && Use(HunterKit.PoisonArrow)) return;
            // These need to stand still, so only with the enemy held or far.
            if ((!enemy.CanMove || distance > SafeDistance) && (Use(HunterKit.ImpossibleShot) || Use(HunterKit.PrecisionShot))) return;
            if (!Use(HunterKit.PiercingArrow)) Use(HunterKit.SteadyShot);
        }

        private bool Use(string id, Vector3 point = default)
        {
            // The ones from talents are not always there.
            AbilityDefinition ability = unit.Abilities.FirstOrDefault(a => a.Id == id);
            if (ability == null) return false;
            CastResult result = world.Use(unit, ability, point: point);
            return result == CastResult.Started || result == CastResult.Queued;
        }

        /// <summary>Someone who fights hand to hand is close enough to hit it.</summary>
        private bool IsMeleeNear()
        {
            foreach (CombatUnit other in world.Units)
                if (other.Team != unit.Team && !other.IsDead && other.AttackRange < TooClose && Distance(other.Position) <= other.AttackRange) return true;
            return false;
        }

        private bool IsCasting() => enemy.Cast != null && world.Now - enemy.Cast.StartedAt >= Reaction;

        private bool IsLongControl()
        {
            foreach (Effect effect in unit.Effects)
                if (effect.Incapacitates && world.Now - effect.StartedAt >= Reaction && effect.EndsAt - world.Now > 2f) return true;
            return false;
        }

        private CombatUnit FindEnemy()
        {
            foreach (CombatUnit other in world.Units)
                if (other.Team != unit.Team && other.Owner == null && !other.IsDead) return other;
            return null;
        }

        private float Distance(Vector3 point) => Vector3.ProjectOnPlane(point - unit.Position, Vector3.up).magnitude;

        private void Walk(Vector3 goal, Vector3? look = null) => fighter.WalkTowards(ArenaNavigation.NextStep(unit.Position, goal, path), look);

        /// <summary>Of the points it knows, the one farthest from the enemy that is not past it.</summary>
        private Vector3 AwayFromEnemy()
        {
            Vector3 away = (unit.Position - enemy.Position).normalized, best = unit.Position + away * SafeDistance;
            float bestScore = float.MinValue;
            foreach (Vector3 point in SearchPoints)
            {
                float score = Vector3.Dot((point - unit.Position).normalized, away) * 10f + Vector3.Distance(point, enemy.Position);
                if (Distance(point) < ArrivedDistance || score <= bestScore) continue;
                bestScore = score;
                best = point;
            }
            return best;
        }
    }
}
