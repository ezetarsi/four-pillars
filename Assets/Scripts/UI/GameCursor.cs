using System;
using UnityEngine;

namespace FourPillars.UI
{
    public enum CursorKind
    {
        Point,
        Attack,
        /// <summary>An enemy the player cannot attack from here.</summary>
        AttackFar,
        /// <summary>An ability waits for a place on the ground.</summary>
        Aim,
        AimFar,
    }

    /// <summary>The game's own cursor, in every scene. The system draws it, so it never lags behind the mouse.</summary>
    [DefaultExecutionOrder(200)]
    public sealed class GameCursor : MonoBehaviour
    {
        // Where the tip is in every drawing, from the top left corner.
        private const float Tip = 0.0625f;
        // Windows draws every cursor at this size, more with its screen scale. Another size would come out blurred.
        private const float SystemSize = 32f, SystemDpi = 96f;

        private static Texture2D shown;

        /// <summary>What is under the mouse.</summary>
        public static CursorKind Kind { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Kind = CursorKind.Point;
            shown = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Create() => DontDestroyOnLoad(new GameObject("Cursor", typeof(GameCursor)));

        private void Awake() => Apply();

        // After the interface says what is under the mouse.
        private void LateUpdate() => Apply();

        private static void Apply()
        {
            Texture2D wanted = BestFor(UiTheme.Current.CursorOf(Kind), SystemSize * Screen.dpi / SystemDpi);
            if (wanted == shown) return;
            shown = wanted;
            Cursor.SetCursor(wanted, Vector2.one * Mathf.Round(wanted.width * Tip), CursorMode.Auto);
        }

        /// <summary>The drawing with the closest size. Scaling so few pixels would show.</summary>
        internal static Texture2D BestFor(Texture2D[] sizes, float pixels)
        {
            Texture2D best = sizes[0];
            foreach (Texture2D size in sizes)
                if (Math.Abs(size.width - pixels) < Math.Abs(best.width - pixels)) best = size;
            return best;
        }
    }
}
