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

        /// <summary>Changes with any difference in the file, except line endings, which depend on how it was downloaded.</summary>
        public static string Fingerprint
        {
            get
            {
                using (var hash = System.Security.Cryptography.SHA256.Create())
                    return System.Convert.ToBase64String(hash.ComputeHash(System.Text.Encoding.UTF8.GetBytes(ReadFile().Replace("\r\n", "\n"))));
            }
        }

        private static string ReadFile() => File.ReadAllText(Path.Combine(Application.streamingAssetsPath, "balance.json"));

        private static Balance Load() => Parse(ReadFile());

        internal static Balance Parse(string json) => new Balance(JsonUtility.FromJson<BalanceFile>(json));
    }
}
