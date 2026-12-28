using FourPillars.Combat;
using UnityEngine;

namespace FourPillars.Match
{
    /// <summary>Owns the fight of this scene and advances it at a fixed pace.</summary>
    public sealed class CombatRunner : MonoBehaviour
    {
        private CombatWorld world;

        public CombatWorld World => world ??= new CombatWorld(GameBalance.Current, () => Random.value, PhysicsLineOfSight.IsClear);

        // What the player asks for. On the guest of an online match the answer comes from the host.
        public CastResult Use(CombatUnit unit, AbilityDefinition ability, Vector3 point) =>
            World.IsReplica ? OnlineMatch.Current.Use(ability, unit.Target, point) : World.Use(unit, ability, point: point);

        public void BreakFree(CombatUnit unit)
        {
            if (World.IsReplica) OnlineMatch.Current.BreakFree();
            else World.BreakFree(unit);
        }

        public void CancelCast(CombatUnit unit)
        {
            if (World.IsReplica) OnlineMatch.Current.CancelCast();
            else World.CancelCast(unit);
        }

        private void FixedUpdate() => World.Tick(Time.fixedDeltaTime);
    }
}
