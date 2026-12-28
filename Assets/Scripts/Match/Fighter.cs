using System;
using System.Collections.Generic;
using FourPillars.Combat;
using FourPillars.Core;
using UnityEngine;

namespace FourPillars.Match
{
    /// <summary>
    /// Body of a combat unit: moves it around the arena. Position and facing belong to the unit,
    /// so an ability that teleports or turns it only has to change them there.
    /// The visual model is a child called "Model" and this code never touches it.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class Fighter : MonoBehaviour
    {
        private const float Gravity = 20f;
        private const float WanderChange = 0.8f;
        // Degrees per second of whatever does not turn with the mouse or the keys.
        private const float TurnSpeed = 360f;
        private const float FallLimit = -10f;
        private const float RemoteSnapDistance = 4f;
        // One moved by another PC is in the air if it went up or down this fast a moment ago.
        private const float RemoteAirSpeed = 2f, RemoteTopSeconds = 0.3f, RemoteLandSeconds = 0.06f;
        // A jump asked for a moment before landing still counts.
        private const float JumpBuffer = 0.12f;
        // In the air it keeps going where it was. From a standing jump it can only drift.
        private const float DriftFactor = 0.4f;
        // Shorter leaps stay on the ground.
        private const float ArcSeconds = 0.25f;

        private static readonly List<Fighter> All = new List<Fighter>();

        private CharacterController body;
        private CombatWorld world;
        private Vector3 spawnPoint;
        private float verticalSpeed, backFactor, jumpSpeed, nextWander, wanderYaw;
        private float jumpAskedAt = float.MinValue;
        private bool jumping, drifting;
        private Vector3 airDirection;
        private Vector3 leapVelocity;
        private float leapEndsAt, remoteAirUntil;
        private readonly MotionTrack track = new MotionTrack(RemoteSnapDistance);

        public CombatUnit Unit { get; private set; }

        /// <summary>X is lateral and Y forward, relative to where the unit looks.</summary>
        public Vector2 MoveInput;

        public float Yaw
        {
            get => Quaternion.LookRotation(Unit.Forward).eulerAngles.y;
            set => Unit.Forward = Quaternion.Euler(0f, value, 0f) * Vector3.forward;
        }

        /// <summary>Another PC moves it: here it only goes to the place that arrives in its unit.</summary>
        public bool IsRemote;
        /// <summary>On a remote one, an ability or a new round put it somewhere else, or asked for a jump.</summary>
        public event Action Relocated;
        public event Action<Leap> Leapt;

        /// <summary>Speed over the ground right now, for animations.</summary>
        public Vector3 Velocity { get; private set; }
        public bool Grounded => body.isGrounded;
        /// <summary>In a jump or a leap, not just over a step.</summary>
        public bool Airborne => IsRemote ? Time.time < remoteAirUntil : jumping || Time.time < leapEndsAt;
        /// <summary>How long the last jump or leap takes on flat ground.</summary>
        public float AirSeconds { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => All.Clear();

        /// <summary>Links the body to its unit and puts it where this object is.</summary>
        public void Init(CombatWorld combat, CombatUnit unit)
        {
            world = combat;
            Unit = unit;
            Values general = GameBalance.Current.General;
            backFactor = general.Get(BalanceKeys.BackSpeed) / general.Get(BalanceKeys.RunSpeed);
            jumpSpeed = Mathf.Sqrt(2f * Gravity * general.Get(BalanceKeys.JumpHeight));
            spawnPoint = unit.Position = transform.position;
            unit.Forward = transform.forward;
        }

        /// <summary>Puts it somewhere to start a round.</summary>
        public void PlaceAt(Vector3 position, Quaternion rotation)
        {
            spawnPoint = Unit.Position = position;
            Unit.Forward = rotation * Vector3.forward;
            MoveInput = Vector2.zero;
        }

        /// <summary>Walks to a point, for whatever the machine controls. Meanwhile it turns to it, or to what it has to look at.</summary>
        public void WalkTowards(Vector3 point, Vector3? look = null)
        {
            Vector3 direction = Vector3.ProjectOnPlane(point - Unit.Position, Vector3.up);
            bool walk = Unit.CanMove && direction.sqrMagnitude > 0.0001f;
            if (walk || look != null) TurnTowards(look ?? point);
            Vector3 local = Quaternion.Inverse(Quaternion.LookRotation(Unit.Forward)) * direction.normalized;
            MoveInput = walk ? new Vector2(local.x, local.z) : Vector2.zero;
        }

        /// <summary>Turns to a point little by little, for whatever the machine controls. Call it every frame.</summary>
        public void TurnTowards(Vector3 point)
        {
            Vector3 direction = Vector3.ProjectOnPlane(point - Unit.Position, Vector3.up);
            if (!Unit.CanAct || direction.sqrMagnitude < 0.0001f) return;
            Yaw = Mathf.MoveTowardsAngle(Yaw, Quaternion.LookRotation(direction).eulerAngles.y, TurnSpeed * Time.deltaTime);
        }

        public void Jump() => jumpAskedAt = Time.time;

        private void Awake()
        {
            body = GetComponent<CharacterController>();
            // Otherwise it loses the tiny steps of a high frame rate and moves slower.
            body.minMoveDistance = 0f;
        }

        private void OnEnable()
        {
            // Fighters walk through each other: nobody gets blocked by a body.
            foreach (Fighter other in All) Physics.IgnoreCollision(body, other.body);
            All.Add(this);
        }

        private void OnDisable() => All.Remove(this);

        private void Update()
        {
            if (Unit == null) return;
            if (IsRemote)
            {
                Follow();
                return;
            }
            if (transform.position != Unit.Position) Teleport(Unit.Position);

            if (Unit.PendingLeap is Leap leap)
            {
                Unit.PendingLeap = null;
                leapVelocity = leap.Displacement / leap.Seconds;
                leapEndsAt = Time.time + leap.Seconds;
                AirSeconds = leap.Seconds;
                if (leap.Seconds >= ArcSeconds) verticalSpeed = Gravity * leap.Seconds / 2f;
            }

            Vector3 ground = Vector3.zero;
            if (Time.time < leapEndsAt) ground = leapVelocity;
            else if (Unit.Has(ControlCategory.Disorient) && !Unit.Has(ControlCategory.Root) && !Unit.Has(ControlCategory.Stun)) ground = Wander();
            else if (Unit.CanMove) ground = jumping ? Glide() : Walk();

            bool canJump = Time.time - jumpAskedAt <= JumpBuffer && Unit.CanMove && body.isGrounded && Time.time >= leapEndsAt;
            // A small push down keeps it touching the floor.
            if (body.isGrounded && verticalSpeed < 0f) verticalSpeed = -2f;
            if (canJump)
            {
                jumpAskedAt = float.MinValue;
                verticalSpeed = jumpSpeed;
                jumping = true;
                AirSeconds = 2f * jumpSpeed / Gravity;
                drifting = ground == Vector3.zero;
                airDirection = drifting ? Vector3.zero : ground / world.MoveSpeed(Unit);
            }

            // Half of gravity before and half after, so the height does not depend on the frame rate.
            verticalSpeed -= Gravity * Time.deltaTime / 2f;
            body.Move((ground + Vector3.up * verticalSpeed) * Time.deltaTime);
            verticalSpeed -= Gravity * Time.deltaTime / 2f;
            if (jumping && body.isGrounded && verticalSpeed < 0f) jumping = false;

            if (transform.position.y < FallLimit) Teleport(spawnPoint);
            transform.rotation = Quaternion.LookRotation(Unit.Forward);
            Velocity = ground;
            Unit.Position = transform.position;
            Unit.IsMoving = ground != Vector3.zero || !body.isGrounded;
        }

        private void Follow()
        {
            if (transform.position != Unit.Position)
            {
                transform.position = Unit.NetPosition = Unit.Position;
                Unit.NetForward = Unit.Forward;
                track.Clear();
                Relocated?.Invoke();
            }
            if (Unit.PendingLeap is Leap leap)
            {
                Unit.PendingLeap = null;
                Leapt?.Invoke(leap);
            }

            if (Unit.NetTime > track.LastTime) track.Add(Unit.NetTime, Time.time, Unit.NetPosition, Unit.NetForward);
            Vector3 before = transform.position;
            if (track.TryGet(Time.time, out Vector3 position, out Vector3 forward))
            {
                transform.position = position;
                Unit.Forward = forward.normalized;
            }
            Unit.Position = transform.position;
            transform.rotation = Quaternion.LookRotation(Unit.Forward);
            Vector3 moved = Unit.Position - before;
            bool walked = Time.deltaTime > 0f && moved.magnitude <= RemoteSnapDistance;
            Velocity = walked ? Vector3.ProjectOnPlane(moved, Vector3.up) / Time.deltaTime : Vector3.zero;
            float climb = walked ? moved.y / Time.deltaTime : 0f;
            // At the top of a jump it hardly moves up or down. After falling, a short stop is already the ground.
            if (climb > RemoteAirSpeed) remoteAirUntil = Time.time + RemoteTopSeconds;
            else if (climb < -RemoteAirSpeed) remoteAirUntil = Time.time + RemoteLandSeconds;
        }

        private Vector3 Walk()
        {
            Vector2 input = Vector2.ClampMagnitude(MoveInput, 1f);
            float speed = world.MoveSpeed(Unit) * (input.y < 0f ? backFactor : 1f);
            return Quaternion.LookRotation(Unit.Forward) * new Vector3(input.x, 0f, input.y) * speed;
        }

        /// <summary>Turning in the air does not change where it goes.</summary>
        private Vector3 Glide() => drifting ? Walk() * DriftFactor : airDirection * world.MoveSpeed(Unit);

        private Vector3 Wander()
        {
            if (Time.time >= nextWander)
            {
                nextWander = Time.time + WanderChange;
                wanderYaw = UnityEngine.Random.Range(0f, 360f);
            }
            Yaw = Mathf.MoveTowardsAngle(Yaw, wanderYaw, TurnSpeed * Time.deltaTime);
            return Unit.Forward * world.MoveSpeed(Unit);
        }

        private void Teleport(Vector3 position)
        {
            leapEndsAt = 0f;
            jumping = false;
            // A character controller ignores changes to its transform while enabled.
            body.enabled = false;
            transform.position = position;
            body.enabled = true;
            foreach (Fighter other in All)
                if (other != this) Physics.IgnoreCollision(body, other.body);
            verticalSpeed = 0f;
        }
    }
}
