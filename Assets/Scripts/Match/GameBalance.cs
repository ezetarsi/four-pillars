using System.IO;
using FourPillars.Core;
using UnityEngine;

namespace FourPillars.Match
{
    /// <summary>The balance this copy of the game plays with. Read once, on first use.</summary>
    public static class GameBalance
    {
        private static Balance current;

        public static Balance Current => current ??= Load();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() => current = null;

        private static Balance Load() => Parse(File.ReadAllText(Path.Combine(Application.streamingAssetsPath, "balance.json")));

        internal static Balance Parse(string json) => new Balance(JsonUtility.FromJson<BalanceFile>(json));
    }
}
