using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace FourPillars.UI
{
    /// <summary>Screen of the game. Unity remembers the size by itself; the rest is saved here.</summary>
    public static class DisplayOptions
    {
        private const string SyncKey = "display.vsync", LimitKey = "display.limit";

        /// <summary>Frames per second. Zero is no limit.</summary>
        public static readonly int[] Limits = { 0, 60, 120, 144, 240 };

        public static bool Sync
        {
            get => PlayerPrefs.GetInt(SyncKey, 1) == 1;
            set => Save(SyncKey, value ? 1 : 0);
        }

        /// <summary>Only counts without vertical sync.</summary>
        public static int Limit
        {
            get => PlayerPrefs.GetInt(LimitKey, 0);
            set => Save(LimitKey, value);
        }

        /// <summary>Sizes the monitor has, from small to big and without repeating each refresh rate.</summary>
        public static List<Vector2Int> Sizes
        {
            get
            {
                List<Vector2Int> sizes = Screen.resolutions.Select(r => new Vector2Int(r.width, r.height)).Where(s => s.y >= 720).Distinct().ToList();
                var now = new Vector2Int(Screen.width, Screen.height);
                if (!sizes.Contains(now)) sizes.Add(now);
                return sizes.OrderBy(s => s.x).ThenBy(s => s.y).ToList();
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Apply()
        {
            QualitySettings.vSyncCount = Sync ? 1 : 0;
            Application.targetFrameRate = Limit > 0 ? Limit : -1;
        }

        private static void Save(string key, int value)
        {
            PlayerPrefs.SetInt(key, value);
            PlayerPrefs.Save();
            Apply();
        }
    }
}
