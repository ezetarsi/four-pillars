using System;
using FourPillars.Combat;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FourPillars.Match
{
    /// <summary>Turns keyboard and mouse into orders for the player's own fighter. Before the fighter moves, so an order shows in the same frame.</summary>
    [RequireComponent(typeof(Fighter)), DefaultExecutionOrder(-10)]
    public sealed class PlayerController : MonoBehaviour
    {
        private const float TurnSpeed = 180f;
        private const float ClickDistance = 100f;
        // A click this close to an enemy also counts.
        private const float ClickRadius = 0.4f;

        /// <summary>The fighter of whoever is playing on this PC, or null.</summary>
        public static PlayerController Local { get; private set; }

        private CombatRunner runner;
        private GameControls controls;
        private readonly MousePress leftPress = new MousePress(), rightPress = new MousePress();
        private bool autoRun;

        public Fighter Fighter { get; private set; }
        public GameControls Controls => controls;
        /// <summary>What each slot has.</summary>
        public ActionLayout Bar { get; private set; }
        /// <summary>The interface answers which unit has something of its own on the screen there, like its name.</summary>
        public Func<Vector2, CombatUnit> UnitAt;
        /// <summary>Ground ability waiting for a click, or null.</summary>
        public AbilityDefinition Aiming { get; private set; }
        /// <summary>Where it would land.</summary>
        public Vector3 AimPoint { get; private set; }

        /// <summary>Whether it can go there: near enough and in sight.</summary>
        public bool CanAimThere => Aiming != null
            && !(runner.World.CanUse(Fighter.Unit, Aiming, point: AimPoint) is CastResult.OutOfRange or CastResult.NoLineOfSight);
        /// <summary>The enemy a click would pick now, or null.</summary>
        public CombatUnit Pointed => Mouse.current == null || leftPress.IsDrag || rightPress.IsHeld ? null : UnitUnder(Mouse.current.position.ReadValue());

        /// <summary>Answer to each ability the player asks for.</summary>
        public event Action<AbilityDefinition, CastResult> Used;

        /// <summary>Escape with nothing to cancel.</summary>
        public event Action MenuAsked;

        public void Init(CombatRunner combat)
        {
            runner = combat;
            Bar = new ActionLayout(Fighter.Unit);
            if (OnlineMatch.Current != null) OnlineMatch.Current.Refused += Answer;
        }

        private void OnDestroy()
        {
            if (OnlineMatch.Current != null) OnlineMatch.Current.Refused -= Answer;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Local = null;

        private void Awake()
        {
            Local = this;
            Fighter = GetComponent<Fighter>();
        }

        private void OnEnable() => controls = new GameControls();
        private void OnDisable() => controls.Dispose();

        private void Update()
        {
            if (Fighter.Unit == null) return;
            if (Mouse.current != null)
            {
                leftPress.Read(Mouse.current, Mouse.current.leftButton);
                rightPress.Read(Mouse.current, Mouse.current.rightButton);
            }
            Move();
            Aim();
            SelectTarget();
            UseAbilities();
        }

        /// <summary>Uses the ability of a slot, from its key or its button. One on the ground waits for a click.</summary>
        public void UseSlot(int slot)
        {
            AbilityDefinition ability = Bar.At(slot);
            if (ability == null) return;
            bool sameAgain = Aiming == ability;
            Aiming = null;
            if (ability.Target != TargetKind.Ground) Use(ability, default);
            else if (!sameAgain) Aiming = ability;
        }

        public void BreakFree() => runner.BreakFree(Fighter.Unit);

        private void Use(AbilityDefinition ability, Vector3 point) => Answer(ability, runner.Use(Fighter.Unit, ability, point));

        private void Answer(AbilityDefinition ability, CastResult result) => Used?.Invoke(ability, result);

        private void Aim()
        {
            if (Aiming == null) return;
            // Turning with the mouse hides the cursor: the circle waits for it.
            if (!rightPress.IsHeld && GroundUnderCursor(out Vector3 point)) AimPoint = point;
        }

        private void UseAbilities()
        {
            if (controls.BreakFree.WasPressedThisFrame()) BreakFree();
            UseSlot(controls.PressedSlot());
        }

        /// <summary>Where the cursor points on the floor, skipping fighters.</summary>
        private static bool GroundUnderCursor(out Vector3 point)
        {
            point = default;
            Camera view = Camera.main;
            if (view == null || Mouse.current == null) return false;
            float nearest = float.MaxValue;
            foreach (RaycastHit hit in Physics.RaycastAll(view.ScreenPointToRay(Mouse.current.position.ReadValue()), ClickDistance))
            {
                if (hit.collider is CharacterController || hit.distance >= nearest) continue;
                nearest = hit.distance;
                point = hit.point;
            }
            return nearest < float.MaxValue;
        }

        private void Move()
        {
            bool mouseSteers = rightPress.IsHeld;
            float turn = Axis(controls.TurnLeft, controls.TurnRight);
            float strafe = Axis(controls.StrafeLeft, controls.StrafeRight);
            if (mouseSteers) strafe = Mathf.Clamp(strafe + turn, -1f, 1f);
            else if (Fighter.Unit.CanAct && turn != 0f) Fighter.Yaw += turn * TurnSpeed * Time.deltaTime;

            bool bothButtons = mouseSteers && leftPress.IsHeld;
            if (controls.AutoRun.WasPressedThisFrame()) autoRun = !autoRun;
            else if (bothButtons || controls.Forward.WasPressedThisFrame() || controls.Back.WasPressedThisFrame()) autoRun = false;
            float forward = Axis(controls.Back, controls.Forward);
            if (bothButtons || autoRun) forward = 1f;
            Fighter.MoveInput = new Vector2(strafe, forward);
            if (controls.Jump.WasPressedThisFrame()) Fighter.Jump();
        }

        private void SelectTarget()
        {
            CombatUnit unit = Fighter.Unit;
            if (unit.Target != null && unit.Target.IsDead) unit.Target = null;

            // Shift+Tab also counts as Tab, so it goes first.
            if (controls.PreviousTarget.WasPressedThisFrame()) unit.Target = TargetSelector.Next(unit, runner.World.Units, backwards: true);
            else if (controls.NextTarget.WasPressedThisFrame()) unit.Target = TargetSelector.Next(unit, runner.World.Units);

            if (controls.Cancel.WasPressedThisFrame())
            {
                if (Aiming != null) Aiming = null;
                else if (unit.Cast != null) runner.CancelCast(unit);
                else if (unit.Target != null) unit.Target = null;
                else MenuAsked?.Invoke();
            }
            if (rightPress.IsClick) Aiming = null;
            if (!leftPress.IsClick) return;
            if (Aiming != null)
            {
                AbilityDefinition ability = Aiming;
                Aiming = null;
                Use(ability, AimPoint);
            }
            else if (UnitUnder(leftPress.Start) is CombatUnit clicked) unit.Target = clicked;
        }

        /// <summary>The enemy on that place of the screen, or null. Its own body does not get in the way.</summary>
        private CombatUnit UnitUnder(Vector2 point)
        {
            CombatUnit named = UnitAt?.Invoke(point);
            if (named != null && CombatWorld.CanTarget(Fighter.Unit, named)) return named;
            Camera view = Camera.main;
            if (view == null) return null;
            Ray ray = view.ScreenPointToRay(point);
            return Nearest(Physics.RaycastAll(ray, ClickDistance)) ?? Nearest(Physics.SphereCastAll(ray, ClickRadius, ClickDistance));
        }

        private CombatUnit Nearest(RaycastHit[] hits)
        {
            CombatUnit nearest = null;
            float distance = float.MaxValue, wall = float.MaxValue;
            foreach (RaycastHit hit in hits)
            {
                if (!(hit.collider is CharacterController)) wall = Mathf.Min(wall, hit.distance);
                else if (hit.distance < distance && hit.collider.TryGetComponent(out Fighter other) && CombatWorld.CanTarget(Fighter.Unit, other.Unit))
                {
                    distance = hit.distance;
                    nearest = other.Unit;
                }
            }
            return distance <= wall ? nearest : null;
        }

        private static float Axis(InputAction negative, InputAction positive) =>
            (positive.IsPressed() ? 1f : 0f) - (negative.IsPressed() ? 1f : 0f);
    }
}
