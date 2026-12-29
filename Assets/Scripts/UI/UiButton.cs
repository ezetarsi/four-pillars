using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace FourPillars.UI
{
    public enum ButtonLook
    {
        Normal,
        Quiet,
        Selected,
    }

    /// <summary>Look of a button: grows and lights up under the mouse and sinks when pressed.</summary>
    public sealed class UiButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        // The ends of the stone button need this much width for each unit of height.
        private const float MinimumRatio = 2.6f;
        private const float Speed = 14f, Grown = 1.035f, Sunk = 0.975f;
        private static readonly Color Resting = new Color(0.9f, 0.9f, 0.9f), Pressed = new Color(0.68f, 0.68f, 0.72f);

        private Image image;
        private bool stone, inside, down;
        private Color tint = Color.white;

        public event System.Action<bool> Pointed;

        internal void Build(Image target, Vector2 size)
        {
            image = target;
            stone = size.x >= size.y * MinimumRatio;
            if (!stone) HudStyle.Ring((RectTransform)transform, HudStyle.Copper);
            Look = ButtonLook.Normal;
        }

        /// <summary>Leaves the stone frame for a plain plate, for long lists.</summary>
        public void UsePlate()
        {
            if (!stone) return;
            stone = false;
            HudStyle.Ring((RectTransform)transform, HudStyle.Copper);
        }

        public ButtonLook Look
        {
            set
            {
                UiTheme theme = UiTheme.Current;
                if (stone)
                {
                    HudStyle.Slice(image, value == ButtonLook.Selected ? theme.SelectedButton : value == ButtonLook.Quiet ? theme.QuietButton : theme.Button, 1f);
                    image.pixelsPerUnitMultiplier = image.sprite.rect.height / image.rectTransform.sizeDelta.y;
                }
                else
                {
                    HudStyle.Slice(image, theme.Shape, 2f);
                    tint = value == ButtonLook.Selected ? HudStyle.Copper : value == ButtonLook.Quiet ? HudStyle.Idle : HudStyle.Teal;
                }
                Paint();
            }
        }

        public void OnPointerEnter(PointerEventData data) => Set(true, down);
        public void OnPointerExit(PointerEventData data) => Set(false, false);
        public void OnPointerDown(PointerEventData data) => Set(inside, data.button == PointerEventData.InputButton.Left);
        public void OnPointerUp(PointerEventData data) => Set(inside, false);

        private void Set(bool isInside, bool isDown)
        {
            if (inside != isInside) Pointed?.Invoke(isInside);
            inside = isInside;
            down = isDown;
            Paint();
        }

        private void Paint() => image.color = tint * (down ? Pressed : inside ? Color.white : Resting);

        private void OnDisable()
        {
            Set(false, false);
            transform.localScale = Vector3.one;
        }

        private void Update()
        {
            float size = down ? Sunk : inside ? Grown : 1f;
            transform.localScale = Vector3.one * Mathf.Lerp(transform.localScale.x, size, 1f - Mathf.Exp(-Speed * Time.unscaledDeltaTime));
        }
    }
}
