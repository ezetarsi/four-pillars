using System;
using FourPillars.Combat;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace FourPillars.Match
{
    /// <summary>Turns keyboard and mouse into orders for the player's own fighter. Before the fighter moves, so an order shows in the same frame.</summary>
    [RequireComponent(typeof(Fighter)), DefaultExecutionOrder(-10)]
    public sealed class PlayerController : MonoBehaviour
    {
        private const float TurnSpeed = 180f;
        // A longer press, or one that moves, is a camera drag.
        private const float ClickSeconds = 0.25f, ClickPixels = 6f, ClickDistance = 100f;

        /// <summary>The fighter of whoever is playing on this PC, or null.</summary>
        public static PlayerController Local { get; private set; }

        private CombatRunner runner;
        private GameControls controls;
        private Vector2 pressedAt;
        private float pressedTime;
        private bool autoRun;

        public Fighter Fighter { get; private set; }
        public GameControls Controls => controls;
        /// <summary>Ground ability waiting for a click, or null.</summary>
        public AbilityDefinition Aiming { get; private set; }
        /// <summary>Where it would land.</summary>
        public Vector3 AimPoint { get; private set; }

        /// <summary>Answer to each ability the player asks for.</summary>
        public event Action<AbilityDefinition, CastResult> Used;

        /// <summary>Escape with nothing to cancel.</summary>
        public event Action MenuAsked;

        public void Init(CombatRunner combat)
        {
            runner = combat;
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
            Move();
            Aim();
            SelectTarget();
            UseAbilities();
        }

        /// <summary>Uses the ability of a slot, from its key or its button. One on the ground waits for a click.</summary>
        public void UseSlot(int slot)
        {
            CombatUnit unit = Fighter.Unit;
            if (slot < 0 || slot >= unit.Abilities.Count) return;
            AbilityDefinition ability = unit.Abilities[slot];
            bool sameAgain = Aiming == ability;
            Aiming = null;
            if (ability.Target != TargetKind.Ground) Use(ability, default);
            else if (!sameAgain) Aiming = ability;
        }

        private void Use(AbilityDefinition ability, Vector3 point) => Answer(ability, runner.Use(Fighter.Unit, ability, point));

        private void Answer(AbilityDefinition ability, CastResult result) => Used?.Invoke(ability, result);

        private void Aim()
        {
            if (Aiming == null) return;
            if (GroundUnderCursor(out Vector3 point)) AimPoint = point;
        }

        private void UseAbilities()
        {
            if (controls.BreakFree.WasPressedThisFrame()) runner.BreakFree(Fighter.Unit);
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
            Mouse mouse = Mouse.current;
            bool mouseSteers = mouse != null && mouse.rightButton.isPressed;
            float turn = Axis(controls.TurnLeft, controls.TurnRight);
            float strafe = Axis(controls.StrafeLeft, controls.StrafeRight);
            if (mouseSteers) strafe = Mathf.Clamp(strafe + turn, -1f, 1f);
            else if (Fighter.Unit.CanAct && turn != 0f) Fighter.Yaw += turn * TurnSpeed * Time.deltaTime;

            bool bothButtons = mouseSteers && mouse.leftButton.isPressed;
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
            if (!ClickedAt(out Vector2 point)) return;
            if (Aiming != null)
            {
                AbilityDefinition ability = Aiming;
                Aiming = null;
                Use(ability, AimPoint);
            }
            else SelectUnderCursor(point);
        }

        private bool ClickedAt(out Vector2 point)
        {
            point = default;
            Mouse mouse = Mouse.current;
            if (mouse == null) return false;
            if (mouse.leftButton.wasPressedThisFrame)
            {
                pressedAt = mouse.position.ReadValue();
                pressedTime = Time.unscaledTime;
            }
            point = pressedAt;
            // Clicks on the HUD belong to the HUD.
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return false;
            return mouse.leftButton.wasReleasedThisFrame && Time.unscaledTime - pressedTime <= ClickSeconds
                && Vector2.Distance(mouse.position.ReadValue(), pressedAt) <= ClickPixels;
        }

        private void SelectUnderCursor(Vector2 point)
        {
            Camera view = Camera.main;
            if (view == null || !Physics.Raycast(view.ScreenPointToRay(point), out RaycastHit hit, ClickDistance)) return;
            if (hit.collider.TryGetComponent(out Fighter other) && CombatWorld.CanTarget(Fighter.Unit, other.Unit))
                Fighter.Unit.Target = other.Unit;
        }

        private static float Axis(InputAction negative, InputAction positive) =>
            (positive.IsPressed() ? 1f : 0f) - (negative.IsPressed() ? 1f : 0f);
    }
}
