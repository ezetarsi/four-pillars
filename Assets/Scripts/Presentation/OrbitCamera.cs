using FourPillars.Match;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FourPillars.Presentation
{
    /// <summary>
    /// Third person camera. Right drag turns the character with it, left drag only the camera,
    /// and the wheel moves it closer or away. It reads the mouse before anyone moves and places itself after.
    /// A press on the interface, or a left click that does not move, leaves the cursor alone.
    /// </summary>
    [RequireComponent(typeof(Camera)), DefaultExecutionOrder(-20)]
    public sealed class OrbitCamera : MonoBehaviour
    {
        private const float MinDistance = 2f, MaxDistance = 20f, MinPitch = -20f, MaxPitch = 80f;
        private const float Radius = 0.25f, FocusHeight = 1.6f, FollowSharpness = 5f, FollowMinSpeed = 20f;
        private const float ZoomSharpness = 10f, ReleaseSharpness = 4f;

        [SerializeField] private PracticeSetup match;
        [SerializeField] private float degreesPerPixel = 0.15f;
        [SerializeField] private float metersPerNotch = 1.5f;

        private readonly RaycastHit[] hits = new RaycastHit[16];
        private Fighter player;
        private float yawOffset, pitch = 20f, distance = 9f, wantedDistance = 9f, freeDistance = 9f;
        private Vector2 cursor;
        private bool dragging;
        private readonly MousePress leftPress = new MousePress(), rightPress = new MousePress();

        private void OnEnable()
        {
            match.PlayerSpawned += Follow;
            if (match.Player != null) Follow(match.Player);
        }

        private void OnDisable()
        {
            match.PlayerSpawned -= Follow;
            if (dragging) SetDragging(false);
        }

        private void Follow(PlayerController controller) => player = controller.Fighter;

        private void Update()
        {
            if (player != null && player.Unit != null) ReadMouse();
        }

        // After the fighters move.
        private void LateUpdate()
        {
            if (player == null) return;
            distance = Mathf.Lerp(distance, wantedDistance, Ease(ZoomSharpness));

            Quaternion rotation = Quaternion.Euler(pitch, player.Yaw + yawOffset, 0f);
            Vector3 focus = player.transform.position + Vector3.up * FocusHeight;
            Vector3 back = rotation * Vector3.back;
            // It comes closer at once, not to see through a wall, and goes back slowly.
            float free = FreeDistance(focus, back);
            freeDistance = free < freeDistance ? free : Mathf.Lerp(freeDistance, free, Ease(ReleaseSharpness));
            transform.SetPositionAndRotation(focus + back * Mathf.Min(freeDistance, distance), rotation);
        }

        /// <summary>The part of the way to cover this frame, the same with any frame rate.</summary>
        private static float Ease(float sharpness) => 1f - Mathf.Exp(-sharpness * Time.deltaTime);

        private void ReadMouse()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null) return;
            leftPress.Read(mouse, mouse.leftButton);
            rightPress.Read(mouse, mouse.rightButton);
            bool right = rightPress.IsHeld, drag = right || leftPress.IsDrag;
            if (drag != dragging) SetDragging(drag);

            if (dragging)
            {
                Vector2 delta = mouse.delta.ReadValue() * degreesPerPixel;
                yawOffset += delta.x;
                pitch = Mathf.Clamp(pitch - delta.y, MinPitch, MaxPitch);
            }
            else if (player.MoveInput != Vector2.zero)
            {
                // Goes back behind the character when it walks.
                float remaining = Mathf.Abs(Mathf.DeltaAngle(yawOffset, 0f));
                yawOffset = Mathf.MoveTowardsAngle(yawOffset, 0f, Mathf.Max(remaining * Ease(FollowSharpness), FollowMinSpeed * Time.deltaTime));
            }
            if (right && player.Unit.CanAct)
            {
                player.Yaw += yawOffset;
                yawOffset = 0f;
            }

            float wheel = mouse.scroll.ReadValue().y;
            if (wheel != 0f && !MousePress.IsOverInterface) wantedDistance = Mathf.Clamp(wantedDistance - Mathf.Sign(wheel) * metersPerNotch, MinDistance, MaxDistance);
        }

        /// <summary>The cursor hides while dragging and comes back to where it was.</summary>
        private void SetDragging(bool value)
        {
            dragging = value;
            if (value) cursor = Mouse.current.position.ReadValue();
            Cursor.lockState = value ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !value;
            if (!value) Mouse.current?.WarpCursorPosition(cursor);
        }

        /// <summary>Stops before scenery, but not before fighters.</summary>
        private float FreeDistance(Vector3 focus, Vector3 direction)
        {
            float free = MaxDistance;
            int count = Physics.SphereCastNonAlloc(focus, Radius, direction, hits, MaxDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (!(hits[i].collider is CharacterController)) free = Mathf.Min(free, hits[i].distance);
            return free;
        }
    }
}
