using System.Collections.Generic;
using UnityEngine;

namespace FourPillars.UI
{
    /// <summary>Every icon of the game by key. The editor keeps the list up to date with Assets/Art/Icons.</summary>
    public sealed class IconSet : ScriptableObject
    {
        [SerializeField] private Sprite[] icons = new Sprite[0];

        private Dictionary<string, Sprite> byKey;

        public int Count => icons.Length;

        /// <returns>Null if that key has no icon yet.</returns>
        public Sprite Find(string key)
        {
            if (byKey == null)
            {
                byKey = new Dictionary<string, Sprite>();
                foreach (Sprite icon in icons) if (icon != null) byKey[icon.name] = icon;
            }
            return key != null && byKey.TryGetValue(key, out Sprite found) ? found : null;
        }

        private void OnValidate() => byKey = null;
    }
}
