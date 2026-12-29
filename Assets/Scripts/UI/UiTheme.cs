using FourPillars.Combat;
using UnityEngine;

namespace FourPillars.UI
{
    /// <summary>Fonts and pieces of the interface, loaded from Resources so every scene looks the same.</summary>
    public sealed class UiTheme : ScriptableObject
    {
        public const string ResourceName = "UiTheme";

        [Header("Fonts")]
        public Font Title;
        public Font Body;
        public Font Numbers;

        [Header("Frames")]
        public Sprite Panel;
        /// <summary>White plate with cut corners, to be tinted.</summary>
        public Sprite Shape;
        /// <summary>Border of the plate, to be tinted.</summary>
        public Sprite Ring;
        public Sprite Bar;
        public Sprite Glow;
        /// <summary>Solid on the left and clear on the right.</summary>
        public Sprite Shade;

        [Header("Buttons")]
        public Sprite Button;
        public Sprite QuietButton;
        public Sprite SelectedButton;

        [Header("Classes")]
        public Sprite HunterEmblem;
        public Sprite RogueEmblem;

        [Header("Cursors, each one in all its sizes")]
        public Texture2D[] PointCursor;
        public Texture2D[] AttackCursor;
        public Texture2D[] AttackFarCursor;
        public Texture2D[] AimCursor;
        public Texture2D[] AimFarCursor;

        private static UiTheme current;

        public static UiTheme Current => current != null ? current : current = Resources.Load<UiTheme>(ResourceName);

        public Sprite EmblemOf(string classId) => classId == HunterKit.ClassId ? HunterEmblem : classId == RogueKit.ClassId ? RogueEmblem : null;

        public Texture2D[] CursorOf(CursorKind kind) => kind switch
        {
            CursorKind.Attack => AttackCursor,
            CursorKind.AttackFar => AttackFarCursor,
            CursorKind.Aim => AimCursor,
            CursorKind.AimFar => AimFarCursor,
            _ => PointCursor,
        };
    }
}
