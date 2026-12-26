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
        private const float FallLimit = -10f;
        private const float RemoteSmoothing = 18f, RemoteSnapDistance = 4f;

        private static readonly List<Fighter> All = new List<Fighter>();

        private CharacterController body;
        private CombatWorld world;
        private Vector3 spawnPoint;
        private float verticalSpeed, backFactor, jumpSpeed, nextWander, wanderYaw;
        private bool jumpAsked;
        private Vector3 leapVelocity;
        private float leapEndsAt;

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

        /// <summary>Turns to a point and walks to it, for whatever the machine controls.</summary>
        public void WalkTowards(Vector3 point)
        {
            Vector3 direction = Vector3.ProjectOnPlane(point - Unit.Position, Vector3.up);
            bool walk = Unit.CanMove && direction.sqrMagnitude > 0.0001f;
            MoveInput = walk ? Vector2.up : Vector2.zero;
            if (walk) Unit.Forward = direction.normalized;
        }

        public void Jump() => jumpAsked = true;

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
            }

            Vector3 ground = Vector3.zero;
            if (Time.time < leapEndsAt) ground = leapVelocity;
            else if (Unit.Has(ControlCategory.Disorient) && !Unit.Has(ControlCategory.Root) && !Unit.Has(ControlCategory.Stun)) ground = Wander();
            else if (Unit.CanMove) ground = Walk();

            bool canJump = jumpAsked && Unit.CanMove && body.isGrounded;
            jumpAsked = false;
            // A small push down keeps it touching the floor.
            if (body.isGrounded && verticalSpeed < 0f) verticalSpeed = -2f;
            if (canJump) verticalSpeed = jumpSpeed;

            // Half of gravity before and half after, so the height does not depend on the frame rate.
            verticalSpeed -= Gravity * Time.deltaTime / 2f;
            body.Move((ground + Vector3.up * verticalSpeed) * Time.deltaTime);
            verticalSpeed -= Gravity * Time.deltaTime / 2f;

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
                Relocated?.Invoke();
            }
            if (Unit.PendingLeap is Leap leap)
            {
                Unit.PendingLeap = null;
                Leapt?.Invoke(leap);
            }

            Vector3 before = transform.position;
            float step = 1f - Mathf.Exp(-RemoteSmoothing * Time.deltaTime);
            bool far = Vector3.Distance(before, Unit.NetPosition) > RemoteSnapDistance;
            transform.position = far ? Unit.NetPosition : Vector3.Lerp(before, Unit.NetPosition, step);
            Unit.Position = transform.position;
            Unit.Forward = Vector3.Slerp(Unit.Forward, Unit.NetForward, step).normalized;
            transform.rotation = Quaternion.LookRotation(Unit.Forward);
            Velocity = far || Time.deltaTime <= 0f ? Vector3.zero : Vector3.ProjectOnPlane(Unit.Position - before, Vector3.up) / Time.deltaTime;
        }

        private Vector3 Walk()
        {
            Vector2 input = Vector2.ClampMagnitude(MoveInput, 1f);
            float speed = world.MoveSpeed(Unit) * (input.y < 0f ? backFactor : 1f);
            return Quaternion.LookRotation(Unit.Forward) * new Vector3(input.x, 0f, input.y) * speed;
        }

        private Vector3 Wander()
        {
            if (Time.time >= nextWander)
            {
                nextWander = Time.time + WanderChange;
                wanderYaw = UnityEngine.Random.Range(0f, 360f);
            }
            Yaw = wanderYaw;
            return Unit.Forward * world.MoveSpeed(Unit);
        }

        private void Teleport(Vector3 position)
        {
            leapEndsAt = 0f;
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
