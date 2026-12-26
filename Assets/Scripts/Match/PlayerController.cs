using FourPillars.Combat;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FourPillars.Match
{
    /// <summary>Turns keyboard and mouse into orders for the player's own fighter.</summary>
    [RequireComponent(typeof(Fighter))]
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

        public Fighter Fighter { get; private set; }
        /// <summary>Answer to the last ability the player asked for.</summary>
        public CastResult LastResult { get; private set; }

        public void Init(CombatRunner combat) => runner = combat;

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
            SelectTarget();
            UseAbilities();
        }

        private void UseAbilities()
        {
            CombatUnit unit = Fighter.Unit;
            if (controls.BreakFree.WasPressedThisFrame()) runner.World.BreakFree(unit);

            int slot = controls.PressedSlot();
            if (slot < 0 || slot >= unit.Abilities.Count) return;
            AbilityDefinition ability = unit.Abilities[slot];
            Vector3 point = default;
            if (ability.Target == TargetKind.Ground && !GroundUnderCursor(out point)) return;
            LastResult = runner.World.Use(unit, ability, point: point);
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

            Fighter.MoveInput = new Vector2(strafe, Axis(controls.Back, controls.Forward));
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
                if (unit.Cast != null) runner.World.CancelCast(unit);
                else unit.Target = null;
            }
            if (ClickedAt(out Vector2 point)) SelectUnderCursor(point);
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
