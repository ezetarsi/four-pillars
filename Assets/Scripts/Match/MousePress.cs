using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace FourPillars.Match
{
    /// <summary>
    /// One press of a mouse button on the arena: a click if the mouse stays still and a drag if it moves.
    /// What starts on the interface belongs to the interface until the button goes up.
    /// </summary>
    public sealed class MousePress
    {
        private const float ClickPixels = 6f;

        private Vector2 travel;

        /// <summary>It is down and it started on the arena.</summary>
        public bool IsHeld { get; private set; }
        /// <summary>Held, and the mouse already moved.</summary>
        public bool IsDrag { get; private set; }
        /// <summary>It went up this frame without having moved.</summary>
        public bool IsClick { get; private set; }
        /// <summary>Where it started.</summary>
        public Vector2 Start { get; private set; }

        public static bool IsOverInterface => EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

        /// <summary>Call it every frame.</summary>
        public void Read(Mouse mouse, ButtonControl button)
        {
            IsClick = false;
            if (button.wasPressedThisFrame && !IsOverInterface)
            {
                Start = mouse.position.ReadValue();
                travel = Vector2.zero;
                IsHeld = true;
                IsDrag = false;
            }
            else if (IsHeld)
            {
                // Not the position: a locked cursor does not have one.
                travel += mouse.delta.ReadValue();
                if (travel.magnitude > ClickPixels) IsDrag = true;
            }
            if (!IsHeld || button.isPressed) return;
            IsClick = !IsDrag;
            IsHeld = IsDrag = false;
        }
    }
}
