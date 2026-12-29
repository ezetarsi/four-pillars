using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace FourPillars.Match
{
    /// <summary>
    /// Key of each action the player can change, saved in this PC. A key is the name of its control,
    /// like "w", "shift+1" or "mouse/forwardButton".
    /// </summary>
    public static class KeyBindings
    {
        public const string Shift = "shift+";
        private const string Saved = "key.";

        /// <summary>They open the menu, say ready, and open the talents and the abilities, and their buttons name them.</summary>
        private static readonly string[] Reserved = { "escape", "enter", "n", "p" };

        private static readonly Dictionary<string, string> Defaults = new Dictionary<string, string>
        {
            { "Forward", "w" }, { "Back", "s" }, { "TurnLeft", "a" }, { "TurnRight", "d" },
            { "StrafeLeft", "q" }, { "StrafeRight", "e" }, { "Jump", "space" }, { "AutoRun", "numLock" },
            { "NextTarget", "tab" }, { "PreviousTarget", "shift+tab" }, { "BreakFree", "g" },
            { "Slot1", "1" }, { "Slot2", "2" }, { "Slot3", "3" }, { "Slot4", "4" }, { "Slot5", "5" },
            { "Slot6", "6" }, { "Slot7", "r" }, { "Slot8", "f" }, { "Slot9", "c" }, { "Slot10", "v" },
            { "Slot11", "shift+1" }, { "Slot12", "shift+2" }, { "Slot13", "shift+3" },
            { "Slot14", "shift+4" }, { "Slot15", "shift+5" }, { "Slot16", "shift+6" },
        };

        public static IEnumerable<string> Actions => Defaults.Keys;

        public static string Of(string action) => PlayerPrefs.GetString(Saved + action, Defaults[action]);

        /// <summary>Gives a key to an action. If another one had it, they trade.</summary>
        /// <returns>False if that key is for something else.</returns>
        public static bool Set(string action, string key)
        {
            if (Reserved.Contains(key)) return false;
            string before = Of(action), owner = Defaults.Keys.FirstOrDefault(other => Of(other) == key);
            if (owner != null) Save(owner, before);
            Save(action, key);
            PlayerPrefs.Save();
            return true;
        }

        public static void Reset()
        {
            foreach (string action in Defaults.Keys) PlayerPrefs.DeleteKey(Saved + action);
            PlayerPrefs.Save();
        }

        private static void Save(string action, string key) => PlayerPrefs.SetString(Saved + action, key);
    }
}
