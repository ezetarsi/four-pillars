using System.Collections;
using FourPillars.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace FourPillars.Tests
{
    public sealed class SceneFlowTests
    {
        [UnityTest]
        public IEnumerator MatchLoadsTheArena()
        {
            SceneManager.LoadScene(SceneNames.Match);
            yield return WaitForScene(SceneNames.ArenaFourPillars);
            Assert.That(GameObject.Find("ArenaLoader"), Is.Not.Null);
        }

        [UnityTest]
        public IEnumerator BootOpensTheMainMenu()
        {
            SceneManager.LoadScene(SceneNames.Boot);
            yield return WaitForScene(SceneNames.MainMenu);
        }

        private static IEnumerator WaitForScene(string name)
        {
            float limit = Time.realtimeSinceStartup + 15f;
            while (SceneManager.GetActiveScene().name != name && Time.realtimeSinceStartup < limit) yield return null;
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(name));
        }
    }
}
