using FourPillars.Match;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FourPillars.Presentation
{
    /// <summary>
    /// Third person camera. Right drag turns the character with it, left drag only the camera,
    /// and the wheel moves it closer or away.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class OrbitCamera : MonoBehaviour
    {
        private const float MinDistance = 2f, MaxDistance = 20f, MinPitch = -20f, MaxPitch = 80f;
        private const float Radius = 0.25f, FocusHeight = 1.6f, FollowSpeed = 180f;

        [SerializeField] private PracticeSetup match;
        [SerializeField] private float degreesPerPixel = 0.15f;
        [SerializeField] private float metersPerNotch = 1.5f;

        private readonly RaycastHit[] hits = new RaycastHit[16];
        private Fighter player;
        private float yawOffset, pitch = 20f, distance = 9f;
        private Vector2 cursor;
        private bool dragging;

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

        // After the fighters move.
        private void LateUpdate()
        {
            if (player == null) return;
            ReadMouse();

            Quaternion rotation = Quaternion.Euler(pitch, player.Yaw + yawOffset, 0f);
            Vector3 focus = player.transform.position + Vector3.up * FocusHeight;
            Vector3 back = rotation * Vector3.back;
            transform.SetPositionAndRotation(focus + back * FreeDistance(focus, back), rotation);
        }

        private void ReadMouse()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null) return;
            bool left = mouse.leftButton.isPressed, right = mouse.rightButton.isPressed;
            if ((left || right) != dragging) SetDragging(left || right);

            if (dragging)
            {
                Vector2 delta = mouse.delta.ReadValue() * degreesPerPixel;
                yawOffset += delta.x;
                pitch = Mathf.Clamp(pitch - delta.y, MinPitch, MaxPitch);
            }
            else if (player.MoveInput != Vector2.zero)
            {
                // Goes back behind the character when it walks.
                yawOffset = Mathf.MoveTowardsAngle(yawOffset, 0f, FollowSpeed * Time.deltaTime);
            }
            if (right && player.Unit.CanAct)
            {
                player.Yaw += yawOffset;
                yawOffset = 0f;
            }

            float wheel = mouse.scroll.ReadValue().y;
            if (wheel != 0f) distance = Mathf.Clamp(distance - Mathf.Sign(wheel) * metersPerNotch, MinDistance, MaxDistance);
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
            float free = distance;
            int count = Physics.SphereCastNonAlloc(focus, Radius, direction, hits, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (!(hits[i].collider is CharacterController)) free = Mathf.Min(free, hits[i].distance);
            return free;
        }
    }
}
