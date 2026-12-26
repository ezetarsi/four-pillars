using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;

namespace FourPillars.EditorTools
{
    /// <summary>Makes the Windows version, outside the repository's files. Tools/build.ps1 also uses it.</summary>
    public static class WindowsBuild
    {
        public const string OutputPath = "Builds/Windows/Four Pillars.exe";

        [MenuItem("Four Pillars/Build Windows")]
        public static void Build()
        {
            BuildSummary summary = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                locationPathName = OutputPath,
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone
            }).summary;
            // In batch mode an exception ends the editor with an error code.
            if (summary.result != BuildResult.Succeeded) throw new InvalidOperationException($"Build {summary.result}, {summary.totalErrors} errors.");
        }
    }
}
