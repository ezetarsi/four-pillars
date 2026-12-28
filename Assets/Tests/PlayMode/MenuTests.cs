using System.Collections;
using FourPillars.Combat;
using FourPillars.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace FourPillars.Tests
{
    public sealed class MenuTests
    {
        [UnityTest]
        public IEnumerator PlaysWithTheChosenClassAndComesBack()
        {
            SceneManager.LoadScene(SceneNames.MainMenu);
            yield return null;
            yield return null;
            Press("Practicar");
            Press("Practicar con Pícaro");
            yield return TestMatch.WaitForPlayers();
            Assert.That(TestMatch.Match.Player.Fighter.Unit.Class.Id, Is.EqualTo(RogueKit.ClassId));
            Assert.That(TestMatch.Rival.Unit.Class.Id, Is.EqualTo(HunterKit.ClassId));
            yield return null;
            Press("Menú (Esc)");
            Press("Volver al menú");
            yield return null;
            yield return null;
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(SceneNames.MainMenu));
            // The next tests expect the usual classes.
            Press("Practicar");
            Press("Practicar con Cazador");
            yield return TestMatch.WaitForPlayers();
            Assert.That(TestMatch.Match.Player.Fighter.Unit.Class.Id, Is.EqualTo(HunterKit.ClassId));
        }

        [UnityTest]
        public IEnumerator EveryScreenGoesBackToTheFirstOne()
        {
            SceneManager.LoadScene(SceneNames.MainMenu);
            yield return null;
            yield return null;
            foreach (string screen in new[] { "Practicar", "Jugar online", "Opciones" })
            {
                Press(screen);
                Assert.That(GameObject.Find("Home"), Is.Null, screen);
                Press("Volver");
                Assert.That(GameObject.Find("Home"), Is.Not.Null, screen);
            }
        }

        private static void Press(string button) => GameObject.Find(button).GetComponent<Button>().onClick.Invoke();
    }
}
