using FourPillars.Combat;
using FourPillars.Match;
using UnityEngine;

namespace FourPillars.Presentation
{
    /// <summary>Ring on the floor under the player's target.</summary>
    public sealed class TargetMarker : MonoBehaviour
    {
        [SerializeField] private PracticeSetup match;
        [SerializeField] private GroundDecal ring;
        [SerializeField] private float radius = 0.95f;

        private CombatUnit shown;

        private void LateUpdate()
        {
            CombatUnit target = match.Player == null ? null : match.Player.Fighter.Unit.Target;
            if (target != null && target.IsDead) target = null;
            if (target == null) ring.Hide();
            else
            {
                if (target != shown) ring.Open();
                ring.Show(target.Position, radius);
            }
            shown = target;
        }
    }
}
