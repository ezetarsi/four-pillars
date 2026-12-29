using FourPillars.Combat;
using FourPillars.Match;
using UnityEngine;

namespace FourPillars.Presentation
{
    /// <summary>The body of a training dummy: each blow makes it lean away and swing back.</summary>
    public sealed class DummyModel : MonoBehaviour
    {
        // A spring that takes about a second to stop.
        private const float Stiffness = 190f, Damping = 7f;
        private const float PushPerHit = 130f, CriticalFactor = 1.6f, MaxLean = 24f;

        private Fighter fighter;
        private CombatWorld world;
        private Vector2 lean, speed;

        private void Start()
        {
            fighter = GetComponentInParent<Fighter>();
            world = GetComponentInParent<CombatRunner>().World;
            world.Happened += Shake;
        }

        private void OnDestroy()
        {
            if (world != null) world.Happened -= Shake;
        }

        private void Shake(CombatEvent e)
        {
            if (e.Type != CombatEventType.Damage || e.Periodic || e.Target != fighter.Unit || e.Source == null) return;
            Vector3 away = Quaternion.Inverse(fighter.transform.rotation) * Vector3.ProjectOnPlane(fighter.Unit.Position - e.Source.Position, Vector3.up).normalized;
            speed += new Vector2(away.x, away.z) * (PushPerHit * (e.Critical ? CriticalFactor : 1f));
        }

        private void LateUpdate()
        {
            // Small steps: with a slow frame a spring this stiff would blow up.
            for (float left = Mathf.Min(Time.deltaTime, 0.1f); left > 0f; left -= 0.01f)
            {
                float step = Mathf.Min(left, 0.01f);
                speed += (-Stiffness * lean - Damping * speed) * step;
                lean = Vector2.ClampMagnitude(lean + speed * step, MaxLean);
            }
            transform.localRotation = Quaternion.Euler(lean.y, 0f, -lean.x);
        }
    }
}
