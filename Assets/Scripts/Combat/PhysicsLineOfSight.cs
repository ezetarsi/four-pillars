using UnityEngine;

namespace FourPillars.Combat
{
    /// <summary>Line of sight against the colliders of the LoSBlocker layer.</summary>
    public static class PhysicsLineOfSight
    {
        public const string LayerName = "LoSBlocker";

        public static bool IsClear(Vector3 from, Vector3 to) =>
            !Physics.Linecast(from, to, LayerMask.GetMask(LayerName), QueryTriggerInteraction.Ignore);
    }
}
