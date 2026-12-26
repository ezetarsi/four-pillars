using FourPillars.Combat;
using UnityEngine;

namespace FourPillars.Match
{
    /// <summary>Owns the fight of this scene and advances it at a fixed pace.</summary>
    public sealed class CombatRunner : MonoBehaviour
    {
        private CombatWorld world;

        public CombatWorld World => world ??= new CombatWorld(GameBalance.Current, () => Random.value, PhysicsLineOfSight.IsClear);

        private void FixedUpdate() => World.Tick(Time.fixedDeltaTime);
    }
}
