using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace FourPillars.UI
{
    /// <summary>Mouse over something with an ability: its description and picking it up.</summary>
    public sealed class AbilityPointer : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        /// <summary>Slot of the bars, or -1 when nothing can be left here.</summary>
        public int Slot = -1;
        public Action<bool> Pointed;
        public Action DragStarted;
        /// <summary>With the slot where it ended, or null.</summary>
        public Action<AbilityPointer> DragEnded;

        private bool inside;

        public void OnPointerEnter(PointerEventData data) => Set(true);
        public void OnPointerExit(PointerEventData data) => Set(false);

        public void OnBeginDrag(PointerEventData data)
        {
            if (data.button == PointerEventData.InputButton.Left) DragStarted?.Invoke();
        }

        // Without it the other two do not arrive.
        public void OnDrag(PointerEventData data) { }

        public void OnEndDrag(PointerEventData data)
        {
            if (data.button != PointerEventData.InputButton.Left) return;
            GameObject under = data.pointerCurrentRaycast.gameObject;
            AbilityPointer place = under == null ? null : under.GetComponentInParent<AbilityPointer>();
            DragEnded?.Invoke(place != null && place.Slot >= 0 ? place : null);
        }

        private void OnDisable() => Set(false);

        private void Set(bool isInside)
        {
            if (inside != isInside) Pointed?.Invoke(isInside);
            inside = isInside;
        }
    }
}
