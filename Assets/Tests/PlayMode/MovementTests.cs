using System.Collections;
using FourPillars.Combat;
using FourPillars.Core;
using FourPillars.Match;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace FourPillars.Tests
{
    public sealed class MovementTests
    {
        private PracticeSetup match;
        private Fighter player;
        private Keyboard keyboard;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            SceneManager.LoadScene(SceneNames.Match);
            yield return null;
            match = Object.FindAnyObjectByType<PracticeSetup>();
            float limit = Time.realtimeSinceStartup + 15f;
            while (match.Player == null && Time.realtimeSinceStartup < limit) yield return null;
            player = match.Player.Fighter;
            yield return new WaitForSeconds(0.3f);
        }

        [TearDown]
        public void TearDown()
        {
            if (keyboard != null) InputSystem.RemoveDevice(keyboard);
            keyboard = null;
        }

        private IEnumerator SpeedWith(Vector2 input, System.Action<float> result)
        {
            // Without the keyboard, which would overwrite the input.
            match.Player.enabled = false;
            player.MoveInput = input;
            yield return null;
            Vector3 from = player.transform.position;
            float start = Time.time;
            yield return new WaitForSeconds(0.5f);
            result(Vector3.Distance(from, player.transform.position) / (Time.time - start));
            player.MoveInput = Vector2.zero;
        }

        [UnityTest]
        public IEnumerator RunsAtItsSpeedAndSlowerBackwards()
        {
            Values general = GameBalance.Current.General;
            float speed = 0f;
            yield return SpeedWith(Vector2.up, value => speed = value);
            Assert.That(speed, Is.EqualTo(player.Unit.BaseSpeed).Within(0.2f));
            yield return SpeedWith(Vector2.down, value => speed = value);
            Assert.That(speed, Is.EqualTo(general.Get(BalanceKeys.BackSpeed)).Within(0.2f));
            yield return SpeedWith(new Vector2(1f, 1f), value => speed = value);
            Assert.That(speed, Is.EqualTo(player.Unit.BaseSpeed).Within(0.2f));
        }

        [UnityTest]
        public IEnumerator RootStopsIt()
        {
            CombatWorld world = match.GetComponent<CombatRunner>().World;
            world.ApplyEffect(player.Unit, player.Unit, new Effect("root", 4f) { Control = ControlCategory.Root });
            float speed = 1f;
            yield return SpeedWith(Vector2.up, value => speed = value);
            Assert.That(speed, Is.Zero.Within(0.01f));
        }

        [UnityTest]
        public IEnumerator JumpReachesItsHeightAndLands()
        {
            float floor = player.transform.position.y, top = floor;
            player.Jump();
            float end = Time.time + 1f;
            while (Time.time < end)
            {
                yield return null;
                top = Mathf.Max(top, player.transform.position.y);
            }
            Assert.That(top - floor, Is.EqualTo(GameBalance.Current.General.Get(BalanceKeys.JumpHeight)).Within(0.1f));
            Assert.That(player.Unit.IsMoving, Is.False);
        }

        [UnityTest]
        public IEnumerator PillarsBlockAndFightersDoNot()
        {
            match.Player.enabled = false;
            Fighter rival = GameObject.Find("Rival").GetComponent<Fighter>();
            player.Unit.Position = rival.Unit.Position + Vector3.back * 2f;
            player.MoveInput = Vector2.up;
            yield return new WaitForSeconds(0.6f);
            Assert.That(player.transform.position.z, Is.GreaterThan(rival.transform.position.z + 1f));

            player.Unit.Position = new Vector3(10f, 0.1f, -14f);
            yield return new WaitForSeconds(1.5f);
            Assert.That(player.transform.position.z, Is.LessThan(-10f));
        }

        [UnityTest]
        public IEnumerator KeysWalkAndSelectTheRival()
        {
            // Without a focused window the Input System drops the keys.
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            keyboard = InputSystem.AddDevice<Keyboard>();
            float z = player.transform.position.z;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W, Key.Tab));
            yield return new WaitForSeconds(0.3f);
            Assert.That(player.transform.position.z, Is.GreaterThan(z + 1f));
            Assert.That(player.Unit.Target.Class.Id, Is.EqualTo("picaro"));

            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape));
            yield return new WaitForSeconds(0.1f);
            Assert.That(player.Unit.Target, Is.Null);
            Assert.That(player.MoveInput, Is.EqualTo(Vector2.zero));
        }
    }
}
