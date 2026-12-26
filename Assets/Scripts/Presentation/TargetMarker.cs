using FourPillars.Combat;
using FourPillars.Match;
using UnityEngine;

namespace FourPillars.Presentation
{
    /// <summary>Disc on the floor under the player's target.</summary>
    public sealed class TargetMarker : MonoBehaviour
    {
        [SerializeField] private PracticeSetup match;
        [SerializeField] private Renderer disc;

        private void LateUpdate()
        {
            CombatUnit target = match.Player == null ? null : match.Player.Fighter.Unit.Target;
            disc.enabled = target != null && !target.IsDead;
            if (disc.enabled) transform.position = target.Position;
        }
    }
}
