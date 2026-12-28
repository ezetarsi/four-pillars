using FourPillars.Combat;
using UnityEngine;

namespace FourPillars.Presentation
{
    /// <summary>
    /// Points the bow at the target, pulls the string and lets the arrow go, on top of whatever the legs do.
    /// The model calls it after its animation, because it writes the same bones.
    /// </summary>
    public sealed class Archer : MonoBehaviour
    {
        // An instant shot pulls the string this fast, and the bow stays up a moment after any shot.
        private const float QuickDraw = 0.13f, HoldSeconds = 0.5f;
        // Online the end of the cast can arrive a little before the shot.
        private const float ShotDelay = 0.15f;
        private const float RaiseSeconds = 0.09f, LowerSeconds = 0.3f, TurnSharpness = 25f;
        // The chest shows its left side, like any archer.
        private const float SideStance = 55f, MaxAimAngle = 75f, Straighten = 14f, Cant = 14f;
        private const float RestString = 0.16f, PullLength = 0.46f, StringTop = 0.8f;
        private const float PalmDistance = 0.1f;

        [SerializeField] private Transform bow;
        [SerializeField] private LineRenderer bowstring;
        [SerializeField] private GameObject nocked;
        [SerializeField] private ArrowFlight arrow;

        private Transform spine, chest, head;
        private Transform leftArm, leftForearm, leftHand, rightArm, rightForearm, rightHand;
        private Vector3 bowPosition, aim;
        private Quaternion bowRotation;
        private float weight, pull, shootAt, holdUntil, drawnAt = float.MinValue;
        private bool drawing, waiting;
        private CombatUnit target;
        private Color color;
        private float width;

        public Transform Bow => bow;

        /// <summary>The bow is up, or about to be.</summary>
        public bool IsBusy => drawing || waiting || Time.time < holdUntil;

        private void Awake()
        {
            var animator = GetComponent<Animator>();
            spine = animator.GetBoneTransform(HumanBodyBones.Spine);
            chest = animator.GetBoneTransform(HumanBodyBones.Chest);
            head = animator.GetBoneTransform(HumanBodyBones.Head);
            leftArm = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            leftForearm = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            leftHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
            rightArm = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            rightForearm = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            rightHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            bowPosition = bow.localPosition;
            bowRotation = bow.localRotation;
            aim = transform.forward;
        }

        /// <summary>Keeps pulling while it casts.</summary>
        /// <param name="part">Of the cast, from 0 to 1.</param>
        public void Draw(CombatUnit enemy, float part)
        {
            drawing = true;
            drawnAt = Time.time;
            target = enemy;
            pull = Mathf.SmoothStep(0.25f, 1f, part * 1.6f);
        }

        /// <summary>The cast ended, with a shot or without one.</summary>
        public void StopDrawing()
        {
            if (drawing && !waiting) holdUntil = Mathf.Max(holdUntil, Time.time + ShotDelay);
            drawing = false;
        }

        public void Shoot(CombatUnit enemy, Color trail, float trailWidth)
        {
            // Two shots at almost the same time are still two arrows.
            if (waiting) Release();
            bool ready = Time.time - drawnAt < ShotDelay && pull > 0.9f;
            target = enemy;
            color = trail;
            width = trailWidth;
            waiting = true;
            if (!ready) pull = 0f;
            shootAt = ready ? Time.time : Time.time + QuickDraw;
        }

        /// <summary>Drops everything, for example because it died.</summary>
        public void Lower()
        {
            drawing = waiting = false;
            holdUntil = 0f;
        }

        private void Release()
        {
            waiting = false;
            holdUntil = Time.time + HoldSeconds;
            Vector3 from = bow.TransformPoint(Vector3.back * RestString);
            Instantiate(arrow, from, Quaternion.identity).Fly(from, target, color, width);
        }

        /// <param name="facing">Degrees where the fighter looks.</param>
        public void Apply(float facing)
        {
            weight = Mathf.MoveTowards(weight, IsBusy ? 1f : 0f, Time.deltaTime / (IsBusy ? RaiseSeconds : LowerSeconds));
            bow.localPosition = bowPosition;
            bow.localRotation = bowRotation;
            if (weight > 0f) Pose(Mathf.SmoothStep(0f, 1f, weight), facing);

            // With the bow already in its place, so the arrow leaves from there.
            if (waiting)
            {
                pull = Mathf.MoveTowards(pull, 1f, Time.deltaTime / QuickDraw);
                if (Time.time >= shootAt) Release();
            }
            bool holds = (drawing || waiting) && weight > 0.5f;
            nocked.SetActive(holds && bowstring.enabled);
            nocked.transform.localPosition = Vector3.back * StringAt(pull);
            bowstring.SetPosition(1, Vector3.back * (holds ? StringAt(pull) : RestString));
        }

        private static float StringAt(float pulled) => RestString + PullLength * pulled;

        private void Pose(float amount, float facing)
        {
            Quaternion ahead = Quaternion.Euler(0f, facing, 0f);
            Vector3 wanted = target == null ? ahead * Vector3.forward : (ArrowFlight.Chest(target) - (leftArm.position + rightArm.position) / 2f).normalized;
            float yaw = Mathf.Clamp(Mathf.DeltaAngle(facing, Quaternion.LookRotation(wanted).eulerAngles.y), -MaxAimAngle, MaxAimAngle);
            float pitch = Mathf.Clamp(Mathf.Asin(wanted.y) * Mathf.Rad2Deg, -45f, 45f);
            Vector3 goal = Quaternion.Euler(-pitch, facing + yaw, 0f) * Vector3.forward;
            aim = Vector3.Slerp(aim, goal, 1f - Mathf.Exp(-TurnSharpness * Time.deltaTime));

            Vector3 side = Vector3.Cross(Vector3.up, aim).normalized;
            foreach (Transform bone in new[] { spine, chest })
            {
                Turn(bone, side, -Straighten / 2f * amount);
                Turn(bone, Vector3.up, (yaw + SideStance) / 2f * amount);
            }
            Turn(head, Vector3.up, -SideStance * amount);

            // Left arm straight to the target, with the bow standing in its hand.
            float reach = Vector3.Distance(leftArm.position, leftForearm.position) + Vector3.Distance(leftForearm.position, leftHand.position);
            Reach(leftArm, leftForearm, leftHand, leftArm.position + aim * reach * 0.96f, Vector3.down - side * 0.6f, amount);
            Vector3 grip = leftHand.position + (leftHand.position - leftForearm.position).normalized * PalmDistance;
            Quaternion stands = Quaternion.LookRotation(aim, Quaternion.AngleAxis(-Cant, aim) * Vector3.up);
            bow.SetPositionAndRotation(Vector3.Lerp(bow.position, grip, amount), Quaternion.Slerp(bow.rotation, stands, amount));

            // Right hand on the string, and still back for a moment after letting it go.
            Vector3 onString = bow.TransformPoint(Vector3.back * StringAt(pull));
            Reach(rightArm, rightForearm, rightHand, onString - aim * PalmDistance, side + Vector3.up * 0.35f - aim * 0.5f, amount);
        }

        private static void Turn(Transform bone, Vector3 axis, float degrees) => bone.rotation = Quaternion.AngleAxis(degrees, axis) * bone.rotation;

        /// <summary>Bends an arm so the hand gets there, with the elbow towards a side.</summary>
        private static void Reach(Transform upper, Transform fore, Transform hand, Vector3 point, Vector3 elbowSide, float amount)
        {
            Quaternion upperBefore = upper.localRotation, foreBefore = fore.localRotation;
            float a = Vector3.Distance(upper.position, fore.position), b = Vector3.Distance(fore.position, hand.position);
            Vector3 way = point - upper.position, along = way.normalized;
            float length = Mathf.Clamp(way.magnitude, Mathf.Abs(a - b) + 0.05f, (a + b) * 0.995f);
            float before = (a * a + length * length - b * b) / (2f * length);
            Vector3 outward = Vector3.ProjectOnPlane(elbowSide, along).normalized;
            Vector3 elbow = upper.position + along * before + outward * Mathf.Sqrt(Mathf.Max(0f, a * a - before * before));
            upper.rotation = Quaternion.FromToRotation(fore.position - upper.position, elbow - upper.position) * upper.rotation;
            fore.rotation = Quaternion.FromToRotation(hand.position - fore.position, upper.position + along * length - fore.position) * fore.rotation;
            upper.localRotation = Quaternion.Slerp(upperBefore, upper.localRotation, amount);
            fore.localRotation = Quaternion.Slerp(foreBefore, fore.localRotation, amount);
        }
    }
}
