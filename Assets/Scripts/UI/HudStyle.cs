using FourPillars.Combat;
using UnityEngine;
using UnityEngine.UI;

namespace FourPillars.UI
{
    /// <summary>Colors and basic pieces of the interface. The final fonts and frames only have to change here.</summary>
    public static class HudStyle
    {
        public static readonly Color Panel = new Color32(0x14, 0x1A, 0x33, 0xFF);
        public static readonly Color Copper = new Color32(0xC0, 0x7A, 0x4A, 0xFF);
        public static readonly Color Text = new Color32(0xF4, 0xEF, 0xE2, 0xFF);
        public static readonly Color Muted = new Color32(0xA9, 0xB0, 0xC8, 0xFF);
        public static readonly Color Friend = new Color32(0x4C, 0xC3, 0x8A, 0xFF);
        public static readonly Color Enemy = new Color32(0xE5, 0x48, 0x4D, 0xFF);
        public static readonly Color Warning = new Color32(0xF7, 0xC9, 0x48, 0xFF);
        public static readonly Color Teal = new Color32(0x1F, 0x8A, 0x8C, 0xFF);
        public static readonly Color Shield = new Color32(0xF5, 0xE9, 0xA8, 0x99);
        public static readonly Color Periodic = new Color32(0xF7, 0xA0, 0x72, 0xFF);
        public static readonly Color Healing = new Color32(0x58, 0xD6, 0x8D, 0xFF);
        public static readonly Color NoResource = new Color32(0x3E, 0x7B, 0xE0, 0xFF);
        public static readonly Color Idle = new Color32(0x3A, 0x40, 0x58, 0xFF);
        public static readonly Color ComboPoint = new Color32(0x9B, 0x6B, 0xE8, 0xFF);

        /// <summary>Icons of abilities, talents and states. The HUD of the scene sets it.</summary>
        public static IconSet Icons;

        private static Font font;
        private static Sprite square;

        private static Font Font => font != null ? font : font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        /// <summary>A radial fill needs a sprite, even a plain one.</summary>
        private static Sprite Square => square != null ? square
            : square = Sprite.Create(Texture2D.whiteTexture, new Rect(0f, 0f, Texture2D.whiteTexture.width, Texture2D.whiteTexture.height), new Vector2(0.5f, 0.5f));

        public static Color ResourceColor(string classId) =>
            classId == RogueKit.ClassId ? new Color32(0xF0, 0xD2, 0x4A, 0xFF) : new Color32(0xD9, 0x9A, 0x4E, 0xFF);

        public static Color DispelColor(Effect effect)
        {
            if (!effect.Harmful) return Friend;
            switch (effect.DispelType)
            {
                case DispelType.Magic: return new Color32(0x7F, 0xD6, 0xF7, 0xFF);
                case DispelType.Poison: return new Color32(0x7B, 0xC0, 0x43, 0xFF);
                case DispelType.Curse: return new Color32(0x6B, 0x2E, 0x8F, 0xFF);
                case DispelType.Bleed: return new Color32(0xC2, 0x26, 0x3A, 0xFF);
                default: return Copper;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Icons = null;

        /// <summary>The icon of a key, or its initials while it has none.</summary>
        public static void ShowIcon(Image image, Text initials, string id, string name)
        {
            Sprite icon = Icons != null ? Icons.Find(id) : null;
            image.sprite = icon;
            image.enabled = icon != null;
            initials.text = icon != null ? "" : HudText.Initials(name);
        }

        /// <param name="anchor">Point of the parent it hangs from, and its own pivot is the center.</param>
        public static RectTransform Box(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        /// <summary>Fills its parent, except for a margin.</summary>
        public static RectTransform Stretch(Transform parent, string name, float margin = 0f)
        {
            RectTransform rect = Box(parent, name, Vector2.zero, Vector2.zero, Vector2.zero);
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.one * margin;
            rect.offsetMax = Vector2.one * -margin;
            return rect;
        }

        public static Image Fill(RectTransform rect, Color color, bool clickable = false)
        {
            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = Square;
            image.color = color;
            image.raycastTarget = clickable;
            return image;
        }

        /// <summary>Panel with a copper border.</summary>
        public static RectTransform Framed(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size)
        {
            RectTransform rect = Box(parent, name, anchor, position, size);
            Fill(rect, Copper);
            Fill(Stretch(rect, "Back", 2f), Panel);
            return rect;
        }

        public static Image Button(Transform parent, string text, Vector2 anchor, Vector2 position, Vector2 size, UnityEngine.Events.UnityAction action)
        {
            RectTransform root = Box(parent, text, anchor, position, size);
            Image image = Fill(root, Teal, clickable: true);
            Label(Stretch(root, "Label"), 18).text = text;
            Button button = root.gameObject.AddComponent<Button>();
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(action);
            return image;
        }

        public static Text Label(RectTransform rect, int size, TextAnchor alignment = TextAnchor.MiddleCenter, Color? color = null)
        {
            Text text = rect.gameObject.AddComponent<Text>();
            text.font = Font;
            text.fontSize = size;
            text.alignment = alignment;
            text.color = color ?? Text;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            rect.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.8f);
            return text;
        }
    }

    /// <summary>A bar that fills from the left.</summary>
    public sealed class Bar
    {
        private readonly RectTransform fill;

        public Image Image { get; }

        public Bar(RectTransform parent, string name, Color color)
        {
            fill = HudStyle.Stretch(parent, name);
            Image = HudStyle.Fill(fill, color);
        }

        public void Set(float from, float to)
        {
            fill.anchorMin = new Vector2(Mathf.Clamp01(from), 0f);
            fill.anchorMax = new Vector2(Mathf.Clamp01(to), 1f);
        }
    }
}
