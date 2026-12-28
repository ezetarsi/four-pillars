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
        /// <summary>What makes a shot different from the others.</summary>
        public readonly struct Style
        {
            /// <summary>Seconds of an instant shot until the arrow leaves.</summary>
            public readonly float DrawSeconds;
            /// <summary>Degrees the bow leans to the right, how far over the target it points, and how hard it kicks back.</summary>
            public readonly float Cant, Rise, Kick;
            /// <summary>Degrees the chest leans to the target.</summary>
            public readonly float Lean;

            public Style(float drawSeconds, float cant, float rise = 0f, float kick = 1f, float lean = 3f)
            {
                DrawSeconds = drawSeconds;
                Cant = cant;
                Rise = rise;
                Kick = kick;
                Lean = lean;
            }
        }

        public static readonly Style Plain = new Style(0.16f, 12f);

        // The bow stays up a moment after any shot.
        private const float HoldSeconds = 0.55f;
        // Online the end of the cast can arrive a little before the shot.
        private const float ShotDelay = 0.15f;
        private const float RaiseSeconds = 0.09f, LowerSeconds = 0.3f, TurnSharpness = 25f, StyleSharpness = 18f;
        // The chest shows its left side, like any archer: both shoulders in line with the target.
        private const float OpenStance = 50f, SideStance = 74f, MaxAimAngle = 75f;
        // Where the string hand ends, from the head: out of the chest, up, and to the target.
        private static readonly Vector3 Anchor = new Vector3(0.2f, -0.05f, 0.08f);
        private const float RestString = 0.16f, StringTop = 0.8f, ArmStretch = 0.97f;
        // After the shot the hand goes on back, past the ear, and the bow arm gives a little.
        private const float KickSeconds = 0.28f, KickBack = 0.16f, KickOut = 0.1f, KickUp = 6f, StayBack = 0.6f;
        // Meters per second of the hand when it goes for the string again.
        private const float HandSpeed = 7f;

        [SerializeField] private Transform bow;
        [SerializeField] private LineRenderer bowstring;
        [SerializeField] private GameObject nocked;
        [SerializeField] private ArrowFlight arrow;

        [Header("Filled by Four Pillars > Fit Weapons")]
        [SerializeField] private Transform[] stringFingers;
        [SerializeField] private Quaternion[] relaxed, hooked;
        [Tooltip("Where the string goes in the right hand, and how that hand points at the target.")]
        [SerializeField] private Vector3 hook;
        [SerializeField] private Quaternion hookRotation = Quaternion.identity;

        private Transform spine, chest, head;
        private Transform leftArm, leftForearm, leftHand, rightArm, rightForearm, rightHand;
        private Vector3 aim, headFront, chestTop;
        private Style style = Plain;
        private float cant, rise, lean, fullDraw = 0.6f, releasedAt = float.MinValue, handBack, handOut;
        private float weight, fingers, pull, shootAt, holdUntil, drawnAt = float.MinValue;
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
            // Before any animation the model looks ahead.
            headFront = Quaternion.Inverse(head.rotation) * transform.forward;
            chestTop = Quaternion.Inverse(chest.rotation) * transform.up;
            aim = transform.forward;
        }

        /// <summary>Keeps pulling while it casts.</summary>
        /// <param name="part">Of the cast, from 0 to 1.</param>
        public void Draw(CombatUnit enemy, float part, Style shot)
        {
            drawing = true;
            drawnAt = Time.time;
            target = enemy;
            style = shot;
            pull = Mathf.SmoothStep(0f, 1f, part * 1.5f);
        }

        /// <summary>The cast ended, with a shot or without one.</summary>
        public void StopDrawing()
        {
            if (drawing && !waiting) holdUntil = Mathf.Max(holdUntil, Time.time + ShotDelay);
            drawing = false;
        }

        public void Shoot(CombatUnit enemy, Color trail, float trailWidth, Style shot)
        {
            // Two shots at almost the same time are still two arrows.
            if (waiting) Release();
            bool ready = Time.time - drawnAt < ShotDelay && pull > 0.9f;
            target = enemy;
            style = shot;
            color = trail;
            width = trailWidth;
            waiting = true;
            if (!ready) pull = 0f;
            shootAt = ready ? Time.time : Time.time + shot.DrawSeconds;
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
            releasedAt = Time.time;
            Vector3 from = bow.TransformPoint(Vector3.back * RestString);
            Instantiate(arrow, from, Quaternion.identity).Fly(from, target, color, width, style.Rise);
        }

        /// <param name="facing">Degrees where the fighter looks.</param>
        public void Apply(float facing)
        {
            weight = Mathf.MoveTowards(weight, IsBusy ? 1f : 0f, Time.deltaTime / (IsBusy ? RaiseSeconds : LowerSeconds));
            if (weight > 0f) Pose(Mathf.SmoothStep(0f, 1f, weight), facing);

            // With the bow already in its place, so the arrow leaves from there.
            if (waiting)
            {
                pull = Mathf.MoveTowards(pull, 1f, Time.deltaTime / style.DrawSeconds);
                if (Time.time >= shootAt) Release();
            }
            bool holds = (drawing || waiting) && weight > 0.5f;
            fingers = Mathf.MoveTowards(fingers, drawing || waiting ? 1f : 0f, Time.deltaTime / RaiseSeconds);
            for (int i = 0; i < stringFingers.Length; i++) stringFingers[i].localRotation = Quaternion.Slerp(relaxed[i], hooked[i], fingers);
            nocked.SetActive(holds && bowstring.enabled);
            nocked.transform.localPosition = Vector3.back * StringAt(pull);
            bowstring.SetPosition(1, Vector3.back * (holds ? StringAt(pull) : RestString));
        }

        private float StringAt(float pulled) => Mathf.Lerp(RestString, fullDraw, pulled);

        private void Pose(float amount, float facing)
        {
            float ease = 1f - Mathf.Exp(-StyleSharpness * Time.deltaTime);
            cant = Mathf.Lerp(cant, style.Cant, ease);
            rise = Mathf.Lerp(rise, style.Rise, ease);
            lean = Mathf.Lerp(lean, style.Lean, ease);
            // Fast at first, and then it settles.
            float since = (Time.time - releasedAt) / KickSeconds;
            float kick = waiting || drawing || since > 1f ? 0f : Mathf.Sin(Mathf.Sqrt(Mathf.Max(0f, since)) * Mathf.PI) * style.Kick;

            Quaternion ahead = Quaternion.Euler(0f, facing, 0f);
            Vector3 wanted = target == null ? ahead * Vector3.forward : (ArrowFlight.Chest(target) - head.position).normalized;
            float yaw = Mathf.Clamp(Mathf.DeltaAngle(facing, Quaternion.LookRotation(wanted).eulerAngles.y), -MaxAimAngle, MaxAimAngle);
            float pitch = Mathf.Clamp(Mathf.Asin(wanted.y) * Mathf.Rad2Deg + rise + kick * KickUp, -45f, 60f);
            Vector3 goal = Quaternion.Euler(-pitch, facing + yaw, 0f) * Vector3.forward;
            aim = Vector3.Slerp(aim, goal, 1f - Mathf.Exp(-TurnSharpness * Time.deltaTime));

            Vector3 side = Vector3.Cross(Vector3.up, aim).normalized, above = Vector3.Cross(aim, side);
            // Whatever the animation does with the chest and the head, they end up in the same place.
            float chestTurn = Mathf.DeltaAngle(Yaw(Vector3.Cross(rightArm.position - leftArm.position, Vector3.up)), facing + yaw + Mathf.Lerp(OpenStance, SideStance, waiting || drawing ? pull : 1f));
            foreach (Transform bone in new[] { spine, chest }) Turn(bone, Vector3.up, chestTurn / 2f * amount);
            // To the target and to the sides, one after the other.
            Vector3 flat = Vector3.Cross(side, Vector3.up).normalized;
            float forward = lean - rise * 0.5f - Vector3.SignedAngle(Vector3.up, Vector3.ProjectOnPlane(chest.rotation * chestTop, side), side);
            foreach (Transform bone in new[] { spine, chest }) Turn(bone, side, forward / 2f * amount);
            float sideways = -Vector3.SignedAngle(Vector3.up, Vector3.ProjectOnPlane(chest.rotation * chestTop, flat), flat);
            foreach (Transform bone in new[] { spine, chest }) Turn(bone, flat, sideways / 2f * amount);
            Turn(head, Vector3.up, Mathf.DeltaAngle(Yaw(head.rotation * headFront), Yaw(aim)) * amount);
            Turn(head, side, Vector3.SignedAngle(head.rotation * headFront, aim, side) * 0.7f * amount);

            // The arrow goes from the chin to the target, out of the chest. The left arm holds the bow somewhere on that line.
            Vector3 chin = head.position + side * Anchor.x + above * Anchor.y + aim * Anchor.z;
            Quaternion stands = Quaternion.LookRotation(aim, Quaternion.AngleAxis(-cant, aim) * above);
            Quaternion leftWas = leftHand.localRotation, rightWas = rightHand.localRotation;
            Quaternion holds = stands * Quaternion.Inverse(bow.localRotation);
            Vector3 inFist = holds * Vector3.Scale(bow.localPosition, leftHand.lossyScale);
            float reach = Vector3.Distance(leftArm.position, leftForearm.position) + Vector3.Distance(leftForearm.position, leftHand.position);
            float full = Along(chin - inFist - leftArm.position, aim, reach * ArmStretch);
            fullDraw = Mathf.Max(RestString + 0.1f, full);
            Vector3 grip = chin + aim * (full - 0.05f * kick);
            Reach(leftArm, leftForearm, leftHand, grip - inFist, Vector3.down - side * 0.8f, amount);
            leftHand.rotation = holds;
            leftHand.localRotation = Quaternion.Slerp(leftWas, leftHand.localRotation, amount);

            // Fingers of the right hand on the string. After letting it go the hand flies back, with the elbow behind.
            float open = waiting || drawing ? 0f : Mathf.Max(kick, StayBack * Mathf.Clamp01(since * 2f));
            handBack = Mathf.MoveTowards(handBack, StringAt(pull) + KickBack * open, HandSpeed * Time.deltaTime);
            handOut = Mathf.MoveTowards(handOut, KickOut * open, HandSpeed / 4f * Time.deltaTime);
            Vector3 onString = grip - aim * handBack + side * handOut;
            Quaternion pulls = stands * Quaternion.Inverse(hookRotation);
            Reach(rightArm, rightForearm, rightHand, onString - pulls * hook, side * 0.75f + above * 0.45f - aim, amount);
            rightHand.rotation = pulls;
            rightHand.localRotation = Quaternion.Slerp(rightWas, rightHand.localRotation, amount);
        }

        /// <summary>How far to go from a point in a direction to be at a distance from the origin.</summary>
        private static float Along(Vector3 from, Vector3 direction, float distance)
        {
            float middle = Vector3.Dot(from, direction);
            return -middle + Mathf.Sqrt(Mathf.Max(0f, middle * middle - from.sqrMagnitude + distance * distance));
        }

        private static float Yaw(Vector3 direction) => Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;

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
