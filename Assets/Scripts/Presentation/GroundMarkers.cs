using FourPillars.Combat;
using FourPillars.Core;
using FourPillars.Match;
using UnityEngine;

namespace FourPillars.Presentation
{
    /// <summary>The circle of the ability being aimed. Once it is on the ground, AbilityEffects shows it.</summary>
    public sealed class GroundMarkers : MonoBehaviour
    {
        [SerializeField] private PracticeSetup match;
        [SerializeField] private GroundDecal circle;
        [ColorUsage(false, true)] [SerializeField] private Color color, accent;
        [Tooltip("Where the ability cannot go.")]
        [ColorUsage(false, true)] [SerializeField] private Color blockedColor, blockedAccent;

        private void LateUpdate()
        {
            AbilityDefinition aiming = match.Player == null ? null : match.Player.Aiming;
            if (aiming == null)
            {
                circle.Hide();
                return;
            }
            CombatUnit me = match.Player.Fighter.Unit;
            Vector3 point = match.Player.AimPoint;
            float radius = me.Number(aiming, BalanceKeys.Radius);
            CastResult answer = match.World.CanUse(me, aiming, point: point);
            bool blocked = answer == CastResult.OutOfRange || answer == CastResult.NoLineOfSight;
            circle.Tint(blocked ? blockedColor : color, blocked ? blockedAccent : accent);
            circle.Show(point, radius > 0f ? radius : HunterKit.FrostTrapRadius);
        }
    }
}
