using System.Collections;
using System.Linq;
using FourPillars.Combat;
using FourPillars.Match;
using FourPillars.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace FourPillars.Tests
{
    /// <summary>The real mouse over the real buttons, from the device to the game.</summary>
    public sealed class InterfaceTests
    {
        private PracticeSetup match;
        private PlayerController player;
        private CombatUnit unit, rival;
        private Transform hud;
        private Mouse mouse;
        private Keyboard keyboard;
        private Vector2 at;
        private MouseButton? held;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            mouse = InputSystem.AddDevice<Mouse>();
            keyboard = InputSystem.AddDevice<Keyboard>();
            ActionLayout.IsLocked = false;
            held = null;
            yield return TestMatch.LoadInCombat();
            Use(TestMatch.Match);
            rival = TestMatch.Rival.Unit;
            yield return new WaitForSeconds(0.3f);
        }

        [TearDown]
        public void TearDown()
        {
            InputSystem.RemoveDevice(mouse);
            InputSystem.RemoveDevice(keyboard);
            ActionLayout.IsLocked = false;
            PlayerBuilds.Clear(HunterKit.ClassId);
        }

        private void Use(PracticeSetup other)
        {
            match = other;
            player = match.Player;
            unit = player.Fighter.Unit;
            hud = Object.FindAnyObjectByType<CombatHud>().transform;
        }

        private IEnumerator Send(Vector2 position)
        {
            var state = new MouseState { position = position, delta = position - at };
            at = position;
            InputSystem.QueueStateEvent(mouse, held is MouseButton button ? state.WithButton(button) : state);
            yield return null;
            yield return null;
        }

        private IEnumerator Press(MouseButton button = MouseButton.Left)
        {
            held = button;
            yield return Send(at);
        }

        private IEnumerator Release()
        {
            held = null;
            yield return Send(at);
        }

        private IEnumerator Click(Vector2 position, MouseButton button = MouseButton.Left)
        {
            yield return Send(position);
            yield return Press(button);
            yield return Release();
        }

        private IEnumerator Drag(Vector2 from, Vector2 to)
        {
            yield return Send(from);
            yield return Press();
            yield return Send(Vector2.Lerp(from, to, 0.5f));
            yield return Send(to);
            yield return Release();
        }

        private static Vector2 Center(Component part) => ((RectTransform)part.transform).TransformPoint(((RectTransform)part.transform).rect.center);
        private Vector2 Slot(int index) => Center(hud.GetComponentsInChildren<AbilityPointer>().First(p => p.Slot == index));
        private Vector2 Named(string name) => Center(hud.GetComponentsInChildren<Button>().First(b => b.name == name));
        private int SlotOf(string id) => unit.Abilities.ToList().FindIndex(a => a.Id == id);
        private static Vector2 OnScreen(CombatUnit other) => Camera.main.WorldToScreenPoint(other.Position + Vector3.up);
        private static readonly Vector2 Empty = new Vector2(0.22f, 0.42f);
        private static Vector2 EmptySpot => new Vector2(Screen.width * Empty.x, Screen.height * Empty.y);

        [UnityTest]
        public IEnumerator AClickOnASlotUsesItsAbility()
        {
            unit.Target = rival;
            yield return Click(Slot(SlotOf(HunterKit.PiercingArrow)));
            Assert.That(match.World.CooldownLeft(unit, HunterKit.PiercingArrow), Is.GreaterThan(0f));
            Assert.That(Cursor.lockState, Is.EqualTo(CursorLockMode.None));
        }

        [UnityTest]
        public IEnumerator TheButtonsOnTopOpenTheirPanels()
        {
            yield return Click(Named("Habilidades (P)"));
            Assert.That(hud.Find("Abilities").gameObject.activeSelf, Is.True);
            yield return Click(Named("Cerrar (P)"));
            Assert.That(hud.Find("Abilities").gameObject.activeSelf, Is.False);
            yield return Click(Named("Menú (Esc)"));
            Assert.That(hud.GetComponentsInChildren<Button>().Any(b => b.name == "Volver al menú"), Is.True);
        }

        [UnityTest]
        public IEnumerator AClickOnTheEnemyOrItsNameSelectsIt()
        {
            rival.Position = unit.Position + unit.Forward * 8f;
            yield return new WaitForSeconds(0.2f);
            unit.Target = null;
            yield return Click(OnScreen(rival));
            Assert.That(unit.Target, Is.EqualTo(rival));
            unit.Target = null;
            yield return Click(EmptySpot);
            Assert.That(unit.Target, Is.Null);
        }

        [UnityTest]
        public IEnumerator TheCursorTellsWhatIsUnderIt()
        {
            rival.Position = unit.Position + unit.Forward * 8f;
            yield return new WaitForSeconds(0.2f);
            yield return Send(EmptySpot);
            Assert.That(GameCursor.Kind, Is.EqualTo(CursorKind.Point));
            yield return Send(OnScreen(rival));
            Assert.That(GameCursor.Kind, Is.EqualTo(CursorKind.Attack));
            yield return Send(Slot(1));
            Assert.That(GameCursor.Kind, Is.EqualTo(CursorKind.Point));

            // The same enemy, too far for a short weapon.
            match.World.ApplyEffect(unit, unit, new Effect("test-short", 30f) { RangeBonus = 4f - unit.AttackRange });
            yield return Send(OnScreen(rival));
            Assert.That(GameCursor.Kind, Is.EqualTo(CursorKind.AttackFar));

            AbilityDefinition trap = unit.Abilities.First(a => a.Target == TargetKind.Ground);
            player.UseSlot(SlotOf(trap.Id));
            yield return Send(Camera.main.WorldToScreenPoint(unit.Position + unit.Forward * 3f));
            Assert.That(GameCursor.Kind, Is.EqualTo(CursorKind.Aim));
            yield return Send(Camera.main.WorldToScreenPoint(unit.Position + unit.Forward * (unit.RangeOf(trap) + 6f)));
            Assert.That(GameCursor.Kind, Is.EqualTo(CursorKind.AimFar));
        }

        [Test]
        public void EveryCursorHasItsSizes()
        {
            foreach (CursorKind kind in System.Enum.GetValues(typeof(CursorKind)))
                Assert.That(UiTheme.Current.CursorOf(kind).Select(t => t.width), Is.EqualTo(new[] { 32, 48, 64, 96 }), kind.ToString());
            Texture2D[] sizes = UiTheme.Current.CursorOf(CursorKind.Point);
            Assert.That(GameCursor.BestFor(sizes, 48f).width, Is.EqualTo(48));
            Assert.That(GameCursor.BestFor(sizes, 200f).width, Is.EqualTo(96));
        }

        [UnityTest]
        public IEnumerator OnlyADragOnTheArenaMovesTheCamera()
        {
            Quaternion before = Camera.main.transform.rotation;
            yield return Drag(Slot(12), Slot(12) + Vector2.up * 200f);
            Assert.That(Quaternion.Angle(before, Camera.main.transform.rotation), Is.LessThan(0.5f));
            yield return Drag(EmptySpot, EmptySpot + Vector2.right * 200f);
            Assert.That(Quaternion.Angle(before, Camera.main.transform.rotation), Is.GreaterThan(5f));
        }

        [UnityTest]
        public IEnumerator DraggingMovesAnAbilityAndDoesNotUseIt()
        {
            unit.Target = rival;
            int from = SlotOf(HunterKit.PiercingArrow), to = from == 0 ? 1 : 0;
            AbilityDefinition moved = player.Bar.At(from), before = player.Bar.At(to);
            yield return Drag(Slot(from), Slot(to));
            Assert.That(player.Bar.At(to), Is.EqualTo(moved));
            Assert.That(player.Bar.At(from), Is.Null);
            Assert.That(match.World.CooldownLeft(unit, moved.Id), Is.Zero);
            // The other one stays on the cursor until it has a place.
            yield return Click(Slot(from));
            Assert.That(player.Bar.At(from), Is.EqualTo(before));
        }

        [UnityTest]
        public IEnumerator DraggingOutTakesItOffTheBar()
        {
            yield return Drag(Slot(1), EmptySpot);
            Assert.That(player.Bar.At(1), Is.Null);
        }

        [UnityTest]
        public IEnumerator WithTheBarsLockedItNeedsShift()
        {
            ActionLayout.IsLocked = true;
            AbilityDefinition first = player.Bar.At(1);
            yield return Drag(Slot(1), EmptySpot);
            Assert.That(player.Bar.At(1), Is.EqualTo(first));
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.LeftShift));
            yield return Drag(Slot(1), EmptySpot);
            Assert.That(player.Bar.At(1), Is.Null);
        }

        [UnityTest]
        public IEnumerator TheMouseOverASlotShowsWhatItDoes()
        {
            unit.Target = rival;
            GameObject tip = hud.Find("Ability tip").gameObject;
            foreach (AbilityDefinition ability in unit.Abilities.Take(ActionLayout.SlotCount).ToList())
            {
                yield return Send(Slot(SlotOf(ability.Id)));
                Assert.That(tip.activeSelf, Is.True);
                Assert.That(tip.transform.Find("Name").GetComponent<Text>().text, Is.EqualTo(ability.Data.Name));
                Assert.That(tip.transform.Find("About").GetComponent<Text>().text, Is.Not.Empty.And.Not.Contains("Ícono").And.Not.Contains("cargad"));
                Assert.That(tip.transform.Find("Formula").GetComponent<Text>().text.Contains("Poder"), Is.EqualTo(ability.HasDamage), ability.Id);
            }
            yield return Send(EmptySpot);
            Assert.That(tip.activeSelf, Is.False);
        }

        [UnityTest]
        public IEnumerator AControlShowsItsIconAndItsTime()
        {
            Transform alerts = hud.Find("Alerts");
            Assert.That(alerts.Cast<Transform>().Any(a => a.gameObject.activeSelf), Is.False);
            match.World.ApplyEffect(rival, unit, new Effect(RogueKit.BlindKnuckle, 4f) { Harmful = true, Control = Core.ControlCategory.Stun });
            match.World.ApplyEffect(rival, unit, new Effect(HunterKit.PoisonArrow, 6f) { Harmful = true, Slow = 0.5f });
            yield return null;
            yield return null;
            Assert.That(alerts.Cast<Transform>().Count(a => a.gameObject.activeSelf), Is.EqualTo(2));
            Transform first = alerts.GetChild(0);
            Assert.That(first.Find("Icon").GetComponent<Image>().enabled, Is.True);
            Assert.That(first.Find("Time").GetComponent<Text>().text, Is.Not.Empty);
        }

        [UnityTest]
        public IEnumerator TrainingHasOneDummyAloneAndGroupsAndNoClock()
        {
            PracticeSetup.Train(HunterKit.ClassId, RogueKit.ClassId);
            yield return null;
            match = Object.FindAnyObjectByType<PracticeSetup>();
            float limit = Time.realtimeSinceStartup + 15f;
            while (match.Player == null && Time.realtimeSinceStartup < limit) yield return null;
            yield return null;
            Use(match);
            CombatUnit[] dummies = match.World.Units.Where(u => u.IsDummy).ToArray();
            Assert.That(dummies.Length, Is.EqualTo(9));
            Assert.That(match.GetComponent<SeriesRunner>().Series, Is.Null);
            Assert.That(dummies.All(d => match.World.HasLineOfSight(unit, d)), Is.True);

            yield return Click(Named("Talentos (N)"));
            Assert.That(hud.Find("Talents").gameObject.activeSelf, Is.True);
            yield return Click(Named("Cerrar (N)"));
            Assert.That(hud.Find("Talents").gameObject.activeSelf, Is.False);

            CombatUnit alone = dummies.OrderBy(d => Vector3.Distance(d.Position, unit.Position)).First();
            unit.Target = alone;
            yield return Click(Slot(SlotOf(HunterKit.PiercingArrow)));
            yield return new WaitForSeconds(1.5f);
            Assert.That(alone.Health, Is.LessThan(alone.MaxHealth));
            yield return Click(Named("Reiniciar"));
            Assert.That(alone.Health, Is.EqualTo(alone.MaxHealth));
        }
    }
}
