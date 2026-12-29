using FourPillars.Combat;
using UnityEngine;
using UnityEngine.UI;

namespace FourPillars.UI
{
    /// <summary>Colors and basic pieces of the interface. The fonts and frames come from the theme.</summary>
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

        // Under this height a frame uses its thinnest border.
        private const float ThinBox = 30f;
        // From this size on, a panel has the big frame with gems.
        private const float BigPanel = 170f;
        private const float SmallButton = 50f;

        private static Sprite square;

        /// <summary>A radial fill needs a sprite, even a plain one.</summary>
        public static Sprite Square => square != null ? square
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

        /// <summary>Flat rectangle of a color.</summary>
        public static Image Fill(RectTransform rect, Color color, bool clickable = false)
        {
            Image image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = clickable;
            return image;
        }

        /// <summary>Makes an image sweep away clockwise with its fill amount.</summary>
        public static void Clock(Image image)
        {
            image.sprite = Square;
            image.type = Image.Type.Filled;
            image.fillMethod = Image.FillMethod.Radial360;
            image.fillOrigin = (int)Image.Origin360.Top;
            image.fillClockwise = false;
        }

        /// <summary>Uses a sprite whose corners keep their shape. A higher number makes them smaller.</summary>
        public static Image Slice(Image image, Sprite sprite, float multiplier)
        {
            image.sprite = sprite;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = multiplier;
            return image;
        }

        /// <summary>Plate with cut corners.</summary>
        public static Image Plate(RectTransform rect, Color color, bool clickable = false) =>
            Slice(Fill(rect, color, clickable), UiTheme.Current.Shape, CornerOf(rect));

        /// <summary>Copper border on top of what the rectangle already has.</summary>
        public static Image Ring(RectTransform rect, Color color) =>
            Slice(Fill(Stretch(rect, "Ring"), color), UiTheme.Current.Ring, CornerOf(rect));

        private static float CornerOf(RectTransform rect) => rect.rect.height < ThinBox ? 4f : 2f;

        /// <summary>Panel with a copper border.</summary>
        public static RectTransform Framed(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size)
        {
            RectTransform rect = Box(parent, name, anchor, position, size);
            if (Mathf.Min(size.x, size.y) >= BigPanel)
            {
                Slice(Fill(rect, Color.white), UiTheme.Current.Panel, 3f);
                return rect;
            }
            Color back = Panel;
            back.a = 0.92f;
            Plate(rect, back);
            Ring(rect, Copper);
            return rect;
        }

        public static Image Picture(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size, Sprite sprite)
        {
            Image image = Fill(Box(parent, name, anchor, position, size), Color.white);
            image.sprite = sprite;
            image.preserveAspect = true;
            return image;
        }

        public static UiButton Button(Transform parent, string text, Vector2 anchor, Vector2 position, Vector2 size, UnityEngine.Events.UnityAction action)
        {
            RectTransform root = Box(parent, text, anchor, position, size);
            Image image = Fill(root, Color.white, clickable: true);
            UiButton look = root.gameObject.AddComponent<UiButton>();
            look.Build(image, size);
            RectTransform label = Stretch(root, "Label");
            int height = Mathf.RoundToInt(Mathf.Clamp(size.y * 0.42f, 18f, 40f));
            // The font of the titles is hard to read when small.
            (size.y < SmallButton ? Number(label, height) : Title(label, height)).text = text;
            Button button = root.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(action);
            return look;
        }

        /// <summary>Text in the font of the titles.</summary>
        public static Text Title(RectTransform rect, int size, TextAnchor alignment = TextAnchor.MiddleCenter, Color? color = null) =>
            In(UiTheme.Current.Title, Label(rect, size, alignment, color));

        /// <summary>Text in the narrow font of the numbers.</summary>
        public static Text Number(RectTransform rect, int size, TextAnchor alignment = TextAnchor.MiddleCenter, Color? color = null) =>
            In(UiTheme.Current.Numbers, Label(rect, size, alignment, color));

        private static Text In(Font font, Text text)
        {
            text.font = font;
            return text;
        }

        public static Text Label(RectTransform rect, int size, TextAnchor alignment = TextAnchor.MiddleCenter, Color? color = null)
        {
            Text text = rect.gameObject.AddComponent<Text>();
            text.font = UiTheme.Current.Body;
            text.fontSize = size;
            text.alignment = alignment;
            text.color = color ?? Text;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            rect.gameObject.AddComponent<Outline>().effectColor = new Color(0.03f, 0.04f, 0.1f, 0.8f);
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
            Image.sprite = UiTheme.Current.Bar;
        }

        public void Set(float from, float to)
        {
            fill.anchorMin = new Vector2(Mathf.Clamp01(from), 0f);
            fill.anchorMax = new Vector2(Mathf.Clamp01(to), 1f);
        }
    }
}
