using System.Collections;
using System.Linq;
using FourPillars.Core;
using FourPillars.Match;
using FourPillars.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace FourPillars.Tests
{
    public sealed class OptionsTests
    {
        private string[] saved;

        [SetUp]
        public void KeepTheKeysOfThisPc()
        {
            saved = KeyBindings.Actions.Select(KeyBindings.Of).ToArray();
            KeyBindings.Reset();
        }

        [TearDown]
        public void GiveThemBack()
        {
            KeyBindings.Reset();
            string[] actions = KeyBindings.Actions.ToArray();
            for (int i = 0; i < actions.Length; i++) if (KeyBindings.Of(actions[i]) != saved[i]) KeyBindings.Set(actions[i], saved[i]);
        }

        [Test]
        public void ATakenKeyIsTraded()
        {
            Assert.That(KeyBindings.Set("Jump", "1"), Is.True);
            Assert.That(KeyBindings.Of("Slot1"), Is.EqualTo("space"));
            using (var controls = new GameControls())
            {
                Assert.That(controls.Jump.bindings[0].path, Is.EqualTo("<Keyboard>/1"));
                Assert.That(controls.Slots[0].bindings[0].path, Is.EqualTo("<Keyboard>/space"));
            }
        }

        [Test]
        public void TheKeysOfTheMenusCannotBeTaken()
        {
            Assert.That(KeyBindings.Set("Jump", "n"), Is.False);
            Assert.That(KeyBindings.Of("Jump"), Is.EqualTo("space"));
        }

        [Test]
        public void AKeyCanNeedShift()
        {
            KeyBindings.Set("Slot1", "shift+x");
            KeyBindings.Set("Slot2", "mouse/forwardButton");
            using (var controls = new GameControls())
            {
                Assert.That(controls.Slots[0].bindings[0].isComposite, Is.True);
                Assert.That(controls.Slots[0].bindings.Any(b => b.path == "<Keyboard>/x"), Is.True);
                Assert.That(controls.Slots[1].bindings[0].path, Is.EqualTo("<Mouse>/forwardButton"));
            }
        }

        [UnityTest]
        public IEnumerator TheScreenChangesAKey()
        {
            SceneManager.LoadScene(SceneNames.MainMenu);
            yield return null;
            yield return null;
            Press("Opciones");
            Press("Teclas");
            Press("Jump");
            Object.FindAnyObjectByType<OptionsPanel>().Assign("x");
            Assert.That(KeyBindings.Of("Jump"), Is.EqualTo("x"));
            Assert.That(GameObject.Find("Jump/Label").GetComponent<Text>().text, Is.EqualTo("X"));
            Press("Teclas originales");
            Assert.That(KeyBindings.Of("Jump"), Is.EqualTo("space"));
        }

        private static void Press(string button) => GameObject.Find(button).GetComponent<Button>().onClick.Invoke();
    }
}
