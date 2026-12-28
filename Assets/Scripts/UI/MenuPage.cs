using UnityEngine;

namespace FourPillars.UI
{
    /// <summary>Screen of the menu that comes in from the left each time it opens.</summary>
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class MenuPage : MonoBehaviour
    {
        private const float Seconds = 0.28f, Slide = 60f;

        private float openedAt;

        public static RectTransform Create(Transform parent, string name)
        {
            RectTransform root = HudStyle.Stretch(parent, name);
            root.gameObject.AddComponent<MenuPage>();
            return root;
        }

        private void OnEnable()
        {
            openedAt = Time.unscaledTime;
            Update();
        }

        private void Update()
        {
            float left = 1f - Mathf.Clamp01((Time.unscaledTime - openedAt) / Seconds);
            left *= left;
            GetComponent<CanvasGroup>().alpha = 1f - left;
            ((RectTransform)transform).anchoredPosition = Vector2.left * (Slide * left);
        }
    }
}
