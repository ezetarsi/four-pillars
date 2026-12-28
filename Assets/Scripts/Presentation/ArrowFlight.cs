using FourPillars.Combat;
using UnityEngine;

namespace FourPillars.Presentation
{
    /// <summary>An arrow in the air, with its trail. It only shows a shot: the damage was already decided.</summary>
    [RequireComponent(typeof(TrailRenderer))]
    public sealed class ArrowFlight : MonoBehaviour
    {
        // Fast, so it arrives close to the moment of the damage.
        private const float Speed = 45f, MaxSeconds = 1.5f;
        // Both characters fight crouched, so their chest is lower than the one the rules use.
        private const float ChestHeight = 1.05f;

        [SerializeField] private GameObject body;

        private TrailRenderer trail;
        private CombatUnit target;
        private Vector3 start, goal, line;
        private float endsAt, slope;
        private bool arrived;

        /// <param name="from">Of its nock.</param>
        /// <param name="rise">Degrees over the target it leaves with. It comes down in a curve.</param>
        public void Fly(Vector3 from, CombatUnit unit, Color color, float width, float rise = 0f)
        {
            target = unit;
            goal = Chest(unit);
            start = line = from;
            slope = Mathf.Tan(rise * Mathf.Deg2Rad);
            endsAt = Time.time + MaxSeconds;
            transform.SetPositionAndRotation(from, Quaternion.LookRotation(goal - from));
            trail = GetComponent<TrailRenderer>();
            trail.startColor = color;
            color.a = 0f;
            trail.endColor = color;
            trail.widthMultiplier *= width;
            trail.Clear();
        }

        /// <summary>How long it takes to get there.</summary>
        public static float Seconds(float distance) => Mathf.Min(distance / Speed, MaxSeconds);

        public static Vector3 Chest(CombatUnit unit) => unit.Position + Vector3.up * ChestHeight;

        private void Update()
        {
            if (arrived) return;
            // One that hides or disappears does not take the arrow with it.
            Vector3 now = Chest(target);
            if (!target.IsDead && Vector3.Distance(now, goal) < Speed * Time.deltaTime) goal = now;

            Vector3 left = goal - line;
            float step = Speed * Time.deltaTime;
            if (left.magnitude > step && Time.time < endsAt)
            {
                line += left.normalized * step;
                float whole = Vector3.Distance(start, goal), done = Mathf.Clamp01(1f - Vector3.Distance(line, goal) / whole);
                Vector3 next = line + Vector3.up * (slope * whole * done * (1f - done));
                transform.SetPositionAndRotation(next, Quaternion.LookRotation(next - transform.position));
                return;
            }
            arrived = true;
            transform.position = goal;
            body.SetActive(false);
            // The trail finishes fading by itself.
            Destroy(gameObject, trail.time);
        }
    }
}
