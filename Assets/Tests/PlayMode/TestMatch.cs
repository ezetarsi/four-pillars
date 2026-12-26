using System.Collections;
using FourPillars.Core;
using FourPillars.Match;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FourPillars.Tests
{
    /// <summary>Opens the match for a test, already in combat, without talents and with a rival that stands still in the center.</summary>
    public static class TestMatch
    {
        public static PracticeSetup Match { get; private set; }
        public static Fighter Rival { get; private set; }

        public static IEnumerator Load()
        {
            PlayerBuilds.KeyPrefix = "test-builds";
            PlayerBuilds.Clear("cazador");
            PlayerBuilds.Clear("picaro");
            SceneManager.LoadScene(SceneNames.Match);
            yield return WaitForPlayers();
        }

        /// <summary>After asking for the scene.</summary>
        public static IEnumerator WaitForPlayers()
        {
            yield return null;
            Match = Object.FindAnyObjectByType<PracticeSetup>();
            float limit = Time.realtimeSinceStartup + 15f;
            while (Match.Player == null && Time.realtimeSinceStartup < limit) yield return null;
            Rival = GameObject.Find("Rival").GetComponent<Fighter>();
        }

        public static IEnumerator LoadInCombat()
        {
            yield return Load();
            Rival.GetComponent<RivalBrain>().enabled = false;
            Rival.MoveInput = Vector2.zero;
            Series series = Match.GetComponent<SeriesRunner>().Series;
            while (series.Phase != SeriesPhase.Combat) series.Tick(1f);
            // The tests of the base abilities use their plain numbers.
            Match.World.SetBuild(Rival.Unit, null);
            Match.World.SetBuild(Match.Player.Fighter.Unit, null);
            Match.World.Restart();
            Rival.Unit.Position = new Vector3(0f, 0.1f, 0f);
            Match.Player.Fighter.Unit.Position = new Vector3(0f, 0.1f, -20f);
            yield return null;
        }
    }
}
