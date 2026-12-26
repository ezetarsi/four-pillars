using System.Collections.Generic;
using System.Linq;
using FourPillars.Combat;
using UnityEngine;

namespace FourPillars.Match
{
    /// <summary>Which enemy comes next when changing target with the keyboard: from nearest to farthest.</summary>
    public static class TargetSelector
    {
        /// <returns>The next one, or null if there are no enemies.</returns>
        public static CombatUnit Next(CombatUnit unit, IEnumerable<CombatUnit> units, bool backwards = false)
        {
            List<CombatUnit> enemies = units.Where(other => CombatWorld.CanTarget(unit, other))
                .OrderBy(other => Vector3.Distance(unit.Position, other.Position)).ToList();
            if (enemies.Count == 0) return null;
            int current = enemies.IndexOf(unit.Target);
            if (current < 0) return enemies[backwards ? enemies.Count - 1 : 0];
            return enemies[(current + (backwards ? enemies.Count - 1 : 1)) % enemies.Count];
        }
    }
}
