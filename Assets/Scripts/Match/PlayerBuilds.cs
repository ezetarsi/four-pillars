using FourPillars.Core;
using UnityEngine;

namespace FourPillars.Match
{
    /// <summary>Talent builds saved on this PC: five for each class, and which one is in use.</summary>
    public static class PlayerBuilds
    {
        public const int PerClass = 5;

        /// <summary>The tests use another one, so they never touch the player's builds.</summary>
        public static string KeyPrefix = "builds";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => KeyPrefix = "builds";

        public static int CurrentIndex(string classId) => Mathf.Clamp(PlayerPrefs.GetInt(IndexKey(classId), 0), 0, PerClass - 1);

        public static void Select(string classId, int index) => PlayerPrefs.SetInt(IndexKey(classId), index);

        /// <summary>The one in use. The recommended one if there is none, or if a balance change made it invalid.</summary>
        public static TalentBuild Current(string classId)
        {
            string code = PlayerPrefs.GetString(CodeKey(classId, CurrentIndex(classId)), "");
            return TalentBuild.TryParse(GameBalance.Current, code, out TalentBuild build, out _) && build.ClassId == classId
                ? build : TalentBuild.Default(new ClassTalents(GameBalance.Current, classId));
        }

        /// <summary>Saves it in the place in use of its class.</summary>
        public static void Save(TalentBuild build)
        {
            PlayerPrefs.SetString(CodeKey(build.ClassId, CurrentIndex(build.ClassId)), build.Code);
            PlayerPrefs.Save();
        }

        public static void Clear(string classId)
        {
            PlayerPrefs.DeleteKey(IndexKey(classId));
            ActionLayout.Clear(classId);
            for (int i = 0; i < PerClass; i++) PlayerPrefs.DeleteKey(CodeKey(classId, i));
        }

        private static string IndexKey(string classId) => $"{KeyPrefix}.{classId}.current";
        private static string CodeKey(string classId, int index) => $"{KeyPrefix}.{classId}.{index}";
    }
}
