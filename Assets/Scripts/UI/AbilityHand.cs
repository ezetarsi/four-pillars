using FourPillars.Combat;
using FourPillars.Match;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace FourPillars.UI
{
    /// <summary>The ability the cursor carries on its way to a slot. A click on the arena drops it.</summary>
    public sealed class AbilityHand
    {
        private const float Size = 52f;

        private readonly RectTransform root, canvas;
        private readonly Image icon;
        private readonly Text initials;
        private bool dragging;

        /// <summary>Null when it is empty.</summary>
        public AbilityDefinition Held { get; private set; }

        public AbilityHand(RectTransform canvas)
        {
            this.canvas = canvas;
            root = HudStyle.Box(canvas, "Hand", new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one * Size);
            HudStyle.Plate(root, HudStyle.Panel);
            icon = HudStyle.Fill(HudStyle.Stretch(root, "Icon", 4f), Color.white);
            initials = HudStyle.Label(HudStyle.Stretch(root, "Initials"), 18);
            HudStyle.Ring(root, HudStyle.Warning);
            root.gameObject.SetActive(false);
        }

        /// <param name="drag">The button is down and letting it go ends it.</param>
        public void Hold(AbilityDefinition ability, bool drag = false)
        {
            Held = ability;
            dragging = drag && ability != null;
            root.gameObject.SetActive(ability != null);
            if (ability == null) return;
            HudStyle.ShowIcon(icon, initials, ability.Id, ability.Data.Name);
            root.SetAsLastSibling();
            Follow();
        }

        /// <summary>Leaves what it holds in a slot and takes what was there.</summary>
        public void PutIn(ActionLayout bar, int slot)
        {
            if (Held != null) Hold(bar.Put(slot, Held));
        }

        public void EndDrag(ActionLayout bar, AbilityPointer place)
        {
            if (!dragging) return;
            if (place != null) PutIn(bar, place.Slot);
            else Hold(null);
        }

        public void Update()
        {
            Mouse mouse = Mouse.current;
            if (Held == null || mouse == null) return;
            bool dropped = mouse.rightButton.wasPressedThisFrame || (mouse.leftButton.wasPressedThisFrame && !MousePress.IsOverInterface);
            if (dropped && !dragging) Hold(null);
            else Follow();
        }

        private void Follow()
        {
            if (Mouse.current != null && RectTransformUtility.ScreenPointToLocalPointInRectangle(canvas, Mouse.current.position.ReadValue(), null, out Vector2 point))
                root.anchoredPosition = point;
        }
    }
}
