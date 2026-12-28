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
        private const float OpenStance = 55f, SideStance = 95f, MaxAimAngle = 75f;
        // How far the arrow passes from the head: next to the jaw. How far back it goes depends on the arm.
        private const float AnchorSide = 0.17f, AnchorUp = -0.01f, MinAnchor = -0.12f, MaxAnchor = 0.12f;
        // The string comes back under the chin, and the whole arm goes up to the jaw at the end.
        private const float UnderChin = 0.06f, AnchorFrom = 0.7f;
        // The bow goes up a little over the target and comes down to it with the draw.
        private const float SetUpRise = 5f;
        // With the string at the jaw the back goes on opening until the shot.
        private const float ExpandSeconds = 1f, ExpandDegrees = 3f;
        // At full draw the forearm goes on in the line of the arrow, with the elbow a little higher.
        private const float ElbowRise = 4f;
        // The string hand leans to the body, more with the arm stretched, and its wrist follows the forearm more than the arrow.
        private const float FirstLean = 42f, HandLean = 18f, WristFollow = 0.7f, ForearmTwist = 0.6f;
        // The handle is round: the bow stays straight while the fist turns around it, so the wrist does not break.
        private const float FistFollow = 0.75f, MaxFistTurn = 35f;
        private static readonly Vector3 HandleCenter = new Vector3(0f, 0f, 0.04f);
        private const float RestString = 0.16f, StringTop = 0.8f, ArmStretch = 0.975f;
        // After the shot the hand goes on back, next to the face, and the elbow falls a little. The bow goes to the target, and to the left.
        private const float KickSeconds = 0.32f, KickBack = 0.09f, KickOut = 0.03f, KickUp = 1.5f, KickLeft = 3f, KickPush = 0.012f, StayBack = 0.75f, ElbowFall = 0.9f;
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
        private BowLimbs limbs;
        private Arm left, right;
        private Quaternion bowTurn;
        private Vector3 handleInFist;
        private Vector3 aim, headFront, chestTop;
        private Style style = Plain;
        private float cant, rise, lean, expanded, fallen, fullDraw = 0.6f, releasedAt = float.MinValue, handBack, handOut;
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
            limbs = new BowLimbs(bow.GetComponent<MeshFilter>(), bowstring);
            bowTurn = bow.localRotation;
            handleInFist = bow.localPosition + bowTurn * HandleCenter;
            left = new Arm(leftArm, leftForearm, leftHand, transform.forward);
            right = new Arm(rightArm, rightForearm, rightHand, transform.forward);
        }

        private void OnDestroy() => limbs?.Destroy();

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
            limbs.Release();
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
            limbs.Draw(holds ? StringAt(pull) : RestString);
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
            float pitch = Mathf.Clamp(Mathf.Asin(wanted.y) * Mathf.Rad2Deg + rise + kick * KickUp + SetUpRise * (waiting || drawing ? 1f - pull : 0f), -45f, 60f);
            Vector3 goal = Quaternion.Euler(-pitch, facing + yaw - kick * KickLeft, 0f) * Vector3.forward;
            aim = Vector3.Slerp(aim, goal, 1f - Mathf.Exp(-TurnSharpness * Time.deltaTime));

            bool pulling = waiting || drawing;
            expanded = Mathf.MoveTowards(expanded, pulling && pull >= 1f ? 1f : 0f, Time.deltaTime / (pulling ? ExpandSeconds : KickSeconds));
            fallen = Mathf.MoveTowards(fallen, pulling ? 0f : 1f, Time.deltaTime / KickSeconds);
            Vector3 side = Vector3.Cross(Vector3.up, aim).normalized, above = Vector3.Cross(aim, side);
            // Whatever the animation does with the chest and the head, they end up in the same place.
            float chestTurn = Mathf.DeltaAngle(Yaw(Vector3.Cross(rightArm.position - leftArm.position, Vector3.up)), facing + yaw + Mathf.Lerp(OpenStance, SideStance, pulling ? pull : 1f) + ExpandDegrees * expanded);
            foreach (Transform bone in new[] { spine, chest }) Turn(bone, Vector3.up, chestTurn / 2f * amount);
            // To the target and to the sides, one after the other.
            Vector3 flat = Vector3.Cross(side, Vector3.up).normalized;
            float forward = lean - rise * 0.5f - Vector3.SignedAngle(Vector3.up, Vector3.ProjectOnPlane(chest.rotation * chestTop, side), side);
            foreach (Transform bone in new[] { spine, chest }) Turn(bone, side, forward / 2f * amount);
            float sideways = -Vector3.SignedAngle(Vector3.up, Vector3.ProjectOnPlane(chest.rotation * chestTop, flat), flat);
            foreach (Transform bone in new[] { spine, chest }) Turn(bone, flat, sideways / 2f * amount);
            Turn(head, Vector3.up, Mathf.DeltaAngle(Yaw(head.rotation * headFront), Yaw(aim)) * amount);
            Turn(head, side, Vector3.SignedAngle(head.rotation * headFront, aim, side) * 0.7f * amount);

            // The arrow goes next to the jaw, to the target. The right arm says how far back, and the left one holds the bow somewhere on that line.
            Quaternion stands = Quaternion.LookRotation(aim, Quaternion.AngleAxis(-cant, aim) * above);
            Quaternion straight = Quaternion.LookRotation(aim, Quaternion.AngleAxis(Mathf.Lerp(FirstLean, HandLean, StringAt(pull) / fullDraw), aim) * above) * Quaternion.Inverse(hookRotation);
            Vector3 jaw = head.position + side * AnchorSide + above * (AnchorUp - UnderChin * (pulling ? 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(AnchorFrom, 1f, pull)) : 0f));
            jaw += aim * Mathf.Clamp(FullDraw(jaw, straight * hook, side, above), MinAnchor, MaxAnchor);
            // The elbow of the bow arm points back and down, never to the string.
            Vector3 bowElbow = -side - above;
            Quaternion holds = stands * Quaternion.Inverse(bowTurn);
            Vector3 toGrip = ToGrip(holds, stands);
            fullDraw = Along(jaw - toGrip - leftArm.position, aim, left.Length * ArmStretch);
            Vector3 up = stands * Vector3.up, bowFore = left.ForearmTo(jaw + aim * fullDraw - toGrip, bowElbow);
            float fist = Mathf.Clamp(Vector3.SignedAngle(aim, Vector3.ProjectOnPlane(bowFore, up), up) * FistFollow, -MaxFistTurn, MaxFistTurn);
            holds = Quaternion.AngleAxis(fist, up) * holds;
            toGrip = ToGrip(holds, stands);
            float full = Along(jaw - toGrip - leftArm.position, aim, left.Length * ArmStretch);
            fullDraw = Mathf.Max(RestString + 0.1f, full);
            Vector3 grip = jaw + aim * (full + KickPush * kick);
            left.Reach(grip - toGrip, bowElbow, holds, amount);
            bow.localRotation = bowTurn * Quaternion.AngleAxis(-fist * amount, Vector3.up);
            bow.localPosition = handleInFist - bow.localRotation * HandleCenter;

            // Fingers of the right hand on the string. After letting it go the hand goes on back, along the neck.
            float open = pulling ? 0f : Mathf.Max(kick, StayBack * Mathf.Clamp01(since * 2f));
            handBack = Mathf.MoveTowards(handBack, StringAt(pull) + KickBack * open, HandSpeed * Time.deltaTime);
            handOut = Mathf.MoveTowards(handOut, KickOut * open, HandSpeed / 3f * Time.deltaTime);
            Vector3 onString = grip - aim * handBack + side * handOut;
            Vector3 elbowSide = side + above * (0.5f - ElbowFall * fallen) - aim;
            // The hand turns with the forearm, and that moves the wrist: once to know where the forearm goes, and once for real.
            Vector3 fore = right.ForearmTo(onString - straight * hook, elbowSide);
            Quaternion pulls = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(aim, fore), WristFollow) * straight;
            right.Reach(onString - pulls * hook, elbowSide, pulls, amount);
        }

        /// <summary>From the wrist to the bow, with the handle in the fist.</summary>
        private Vector3 ToGrip(Quaternion hand, Quaternion bowStands) =>
            hand * Vector3.Scale(handleInFist, leftHand.lossyScale) - bowStands * Vector3.Scale(HandleCenter, bow.lossyScale);

        /// <summary>How far along the arrow the string ends, so the forearm is in line with it.</summary>
        /// <param name="toHook">From the wrist to the string.</param>
        private float FullDraw(Vector3 jaw, Vector3 toHook, Vector3 side, Vector3 above)
        {
            Vector3 shoulder = rightArm.position - (jaw - toHook);
            float across = Vector3.Dot(shoulder, side), up = Vector3.Dot(shoulder, above) - right.Fore * Mathf.Sin(ElbowRise * Mathf.Deg2Rad);
            float behind = Mathf.Sqrt(Mathf.Max(0f, right.Upper * right.Upper - across * across - up * up));
            return Vector3.Dot(shoulder, aim) - behind + right.Fore * Mathf.Cos(ElbowRise * Mathf.Deg2Rad);
        }

        /// <summary>How far to go from a point in a direction to be at a distance from the origin.</summary>
        private static float Along(Vector3 from, Vector3 direction, float distance)
        {
            float middle = Vector3.Dot(from, direction);
            return -middle + Mathf.Sqrt(Mathf.Max(0f, middle * middle - from.sqrMagnitude + distance * distance));
        }

        private static float Yaw(Vector3 direction) => Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;

        private static void Turn(Transform bone, Vector3 axis, float degrees) => bone.rotation = Quaternion.AngleAxis(degrees, axis) * bone.rotation;

        /// <summary>An arm that bends only like an arm: the elbow has one hinge, and the forearm shares the turn of the hand.</summary>
        private sealed class Arm
        {
            private readonly Transform upper, fore, hand;
            // Where each bone looks when the elbow closes, and the hand at rest, in the space of the bone.
            private readonly Vector3 upperFront, foreFront;
            private readonly Quaternion handRest;

            public readonly float Upper, Fore;
            public float Length => Upper + Fore;

            /// <summary>Has to be made with the arms at rest.</summary>
            /// <param name="front">Of the body: a hanging or open arm closes to the front.</param>
            public Arm(Transform upper, Transform fore, Transform hand, Vector3 front)
            {
                this.upper = upper;
                this.fore = fore;
                this.hand = hand;
                Upper = Vector3.Distance(upper.position, fore.position);
                Fore = Vector3.Distance(fore.position, hand.position);
                upperFront = Quaternion.Inverse(upper.rotation) * front;
                foreFront = Quaternion.Inverse(fore.rotation) * front;
                handRest = hand.localRotation;
            }

            private Vector3 Elbow(Vector3 wrist, Vector3 elbowSide, out Vector3 reached, out Vector3 outward)
            {
                Vector3 way = wrist - upper.position, along = way.normalized;
                float length = Mathf.Clamp(way.magnitude, Mathf.Abs(Upper - Fore) + 0.05f, Length * 0.995f);
                float before = (Upper * Upper + length * length - Fore * Fore) / (2f * length);
                outward = Vector3.ProjectOnPlane(elbowSide, along).normalized;
                reached = upper.position + along * length;
                return upper.position + along * before + outward * Mathf.Sqrt(Mathf.Max(0f, Upper * Upper - before * before));
            }

            /// <summary>Where the forearm would point.</summary>
            public Vector3 ForearmTo(Vector3 wrist, Vector3 elbowSide)
            {
                Vector3 elbow = Elbow(wrist, elbowSide, out Vector3 reached, out _);
                return (reached - elbow).normalized;
            }

            public void Reach(Vector3 wrist, Vector3 elbowSide, Quaternion handTurn, float amount)
            {
                Quaternion upperWas = upper.localRotation, foreWas = fore.localRotation, handWas = hand.localRotation;
                Vector3 elbow = Elbow(wrist, elbowSide, out Vector3 reached, out Vector3 outward);
                Point(upper, fore, elbow, upperFront, -outward);
                Point(fore, hand, reached, foreFront, -outward);

                Vector3 axis = (reached - elbow).normalized;
                Quaternion turn = handTurn * Quaternion.Inverse(fore.rotation * handRest);
                float twist = 2f * Mathf.Atan2(Vector3.Dot(new Vector3(turn.x, turn.y, turn.z), axis), turn.w) * Mathf.Rad2Deg;
                Turn(fore, axis, Mathf.DeltaAngle(0f, twist) * ForearmTwist);
                hand.rotation = handTurn;

                upper.localRotation = Quaternion.Slerp(upperWas, upper.localRotation, amount);
                fore.localRotation = Quaternion.Slerp(foreWas, fore.localRotation, amount);
                hand.localRotation = Quaternion.Slerp(handWas, hand.localRotation, amount);
            }

            /// <summary>Points a bone to a place, with its front as near as possible to a direction.</summary>
            private static void Point(Transform bone, Transform next, Vector3 to, Vector3 front, Vector3 goal)
            {
                bone.rotation = Quaternion.FromToRotation(next.position - bone.position, to - bone.position) * bone.rotation;
                Vector3 axis = (to - bone.position).normalized;
                Turn(bone, axis, Vector3.SignedAngle(Vector3.ProjectOnPlane(bone.rotation * front, axis), Vector3.ProjectOnPlane(goal, axis), axis));
            }
        }
    }
}
