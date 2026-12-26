using FourPillars.Combat;
using UnityEngine;
using UnityEngine.AI;

namespace FourPillars.Match
{
    /// <summary>Moves a summon: next to its owner's target, or next to its owner. The attacks come from the combat engine.</summary>
    [RequireComponent(typeof(Fighter))]
    public sealed class SummonBrain : MonoBehaviour
    {
        private const float AttackDistance = 1.5f, FollowDistance = 3f;

        private Fighter fighter;
        private NavMeshPath path;

        private void Awake()
        {
            fighter = GetComponent<Fighter>();
            path = new NavMeshPath();
        }

        private void Update()
        {
            CombatUnit unit = fighter.Unit;
            if (unit == null) return;
            CombatUnit prey = unit.Owner.Target;
            unit.Target = TargetSelector.CanTarget(unit, prey) ? prey : null;

            CombatUnit goal = unit.Target ?? unit.Owner;
            float distance = unit.Target == null ? FollowDistance : AttackDistance;
            bool walk = unit.CanMove && Vector3.Distance(unit.Position, goal.Position) > distance;
            fighter.MoveInput = walk ? Vector2.up : Vector2.zero;
            if (!walk) return;

            Vector3 direction = Vector3.ProjectOnPlane(ArenaNavigation.NextStep(unit.Position, goal.Position, path) - unit.Position, Vector3.up);
            if (direction.sqrMagnitude > 0.0001f) unit.Forward = direction.normalized;
        }
    }
}
