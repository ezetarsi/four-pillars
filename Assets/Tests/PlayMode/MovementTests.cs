using System.Collections;
using System.Linq;
using FourPillars.Combat;
using FourPillars.Core;
using FourPillars.Match;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

namespace FourPillars.Tests
{
    public sealed class MovementTests
    {
        private PracticeSetup match;
        private Fighter player;
        private Keyboard keyboard;
        private Mouse mouse;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            yield return TestMatch.LoadInCombat();
            match = TestMatch.Match;
            player = match.Player.Fighter;
            yield return new WaitForSeconds(0.3f);
        }

        [TearDown]
        public void TearDown()
        {
            if (keyboard != null) InputSystem.RemoveDevice(keyboard);
            if (mouse != null) InputSystem.RemoveDevice(mouse);
            keyboard = null;
            mouse = null;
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
        public IEnumerator TurningInTheAirKeepsTheDirectionOfTheJump()
        {
            match.Player.enabled = false;
            player.MoveInput = Vector2.up;
            yield return new WaitForSeconds(0.1f);
            player.Jump();
            yield return null;
            Assert.That(player.Airborne, Is.True);
            Vector3 from = player.transform.position;
            player.Yaw += 180f;
            player.MoveInput = Vector2.zero;
            yield return new WaitForSeconds(0.3f);
            Assert.That(player.transform.position.z - from.z, Is.GreaterThan(1.5f));
            yield return new WaitForSeconds(0.7f);
            Assert.That(player.Airborne, Is.False);
            Assert.That(player.Velocity, Is.EqualTo(Vector3.zero));
        }

        /// <summary>Runs away, jumps, turns with the right button, shoots and turns back before landing.</summary>
        [UnityTest]
        public IEnumerator JumpingAwayItCanTurnWithTheMouseShootAndKeepRunning()
        {
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            keyboard = InputSystem.AddDevice<Keyboard>();
            mouse = InputSystem.AddDevice<Mouse>();
            CombatWorld world = match.World;
            Fighter rival = TestMatch.Rival;
            player.Unit.Position = rival.Unit.Position + Vector3.back * 8f;
            player.Yaw = 180f;
            player.Unit.Target = rival.Unit;
            int slot = player.Unit.Abilities.ToList().FindIndex(a => a.Id == HunterKit.PiercingArrow);
            MouseState held = new MouseState().WithButton(MouseButton.Right);
            InputSystem.QueueStateEvent(mouse, held);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
            yield return new WaitForSeconds(0.3f);
            match.Player.UseSlot(slot);
            Assert.That(world.CooldownLeft(player.Unit, HunterKit.PiercingArrow), Is.Zero);

            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W, Key.Space));
            yield return new WaitForSeconds(0.1f);
            Assert.That(player.Airborne, Is.True);
            float x = player.transform.position.x;
            yield return Turn(held);
            Assert.That(Mathf.Abs(Mathf.DeltaAngle(player.Yaw, 0f)), Is.LessThan(5f));
            match.Player.UseSlot(slot);
            Assert.That(world.CooldownLeft(player.Unit, HunterKit.PiercingArrow), Is.GreaterThan(0f));
            Assert.That(player.Airborne, Is.True);
            Assert.That(player.Velocity.z, Is.EqualTo(-player.Unit.BaseSpeed).Within(0.2f));
            yield return Turn(held);
            Assert.That(player.Airborne, Is.True);
            yield return new WaitForSeconds(0.8f);
            Assert.That(player.Airborne, Is.False);
            Assert.That(player.Velocity.z, Is.EqualTo(-player.Unit.BaseSpeed).Within(0.2f));
            Assert.That(player.transform.position.x, Is.EqualTo(x).Within(0.3f));
            Assert.That(rival.Unit.Health, Is.LessThan(rival.Unit.MaxHealth));
        }

        /// <summary>Half a turn with the mouse, in five frames.</summary>
        private IEnumerator Turn(MouseState held)
        {
            for (int i = 0; i < 5; i++)
            {
                held.delta = new Vector2(240f, 0f);
                InputSystem.QueueStateEvent(mouse, held);
                yield return null;
            }
            held.delta = Vector2.zero;
            InputSystem.QueueStateEvent(mouse, held);
            yield return null;
        }

        [UnityTest]
        public IEnumerator AJumpAskedRightBeforeLandingCounts()
        {
            player.Jump();
            yield return new WaitForSeconds(0.1f);
            float floor = player.Unit.Position.y, limit = Time.time + 2f;
            // On the way down and almost there.
            float before = floor;
            while (Time.time < limit && !(player.Unit.Position.y < before && player.Unit.Position.y < 0.3f))
            {
                before = player.Unit.Position.y;
                yield return null;
            }
            player.Jump();
            yield return new WaitForSeconds(0.25f);
            Assert.That(player.Unit.Position.y, Is.GreaterThan(0.6f));
        }

        [UnityTest]
        public IEnumerator BothMouseButtonsRunAndAutoRunStaysOn()
        {
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            keyboard = InputSystem.AddDevice<Keyboard>();
            mouse = InputSystem.AddDevice<Mouse>();
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left).WithButton(MouseButton.Right));
            yield return new WaitForSeconds(0.1f);
            Assert.That(player.MoveInput, Is.EqualTo(Vector2.up));
            InputSystem.QueueStateEvent(mouse, new MouseState());
            yield return new WaitForSeconds(0.1f);
            Assert.That(player.MoveInput, Is.EqualTo(Vector2.zero));

            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.NumLock));
            yield return new WaitForSeconds(0.05f);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return new WaitForSeconds(0.1f);
            Assert.That(player.MoveInput, Is.EqualTo(Vector2.up));
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.S));
            yield return new WaitForSeconds(0.05f);
            Assert.That(player.MoveInput, Is.EqualTo(Vector2.down));
        }

        [UnityTest]
        public IEnumerator PillarsBlockAndFightersDoNot()
        {
            match.Player.enabled = false;
            Fighter rival = TestMatch.Rival;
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
