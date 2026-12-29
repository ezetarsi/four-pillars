using FourPillars.Combat;
using FourPillars.Core;
using FourPillars.Match;
using UnityEngine;
using UnityEngine.UI;

namespace FourPillars.UI
{
    /// <summary>Everything on screen during a fight. It only reads the combat; positions are for 1920x1080.</summary>
    [RequireComponent(typeof(Canvas)), DefaultExecutionOrder(100)]
    public sealed class CombatHud : MonoBehaviour
    {
        private const float MessageSeconds = 1.5f;

        [SerializeField] private PracticeSetup match;
        [SerializeField] private IconSet icons;

        private PlayerController player;
        private RectTransform root;
        private UnitFrame own, target;
        private CastBar cast;
        private ActionBar bar;
        private FloatingText numbers;
        private Nameplates plates;
        private SeriesPanel series;
        private LeavePanel leave;
        private TrainingPanel training;
        private ControlAlerts alerts;
        private AbilityHand hand;
        private AbilityTip tip;
        private SpellBook book;
        private Image[] comboPoints;
        private Text message;
        private float messageUntil;

        private void OnEnable()
        {
            match.PlayerSpawned += Bind;
            if (match.Player != null && player == null) Bind(match.Player);
        }

        private void OnDisable()
        {
            match.PlayerSpawned -= Bind;
            GameCursor.Kind = CursorKind.Point;
        }

        private void OnDestroy()
        {
            if (player == null) return;
            player.Used -= ShowProblem;
            player.MenuAsked -= leave.Toggle;
            player.UnitAt = null;
            match.World.Happened -= alerts.Add;
            match.World.Happened -= numbers.Add;
            match.World.Happened -= ShowLostCast;
        }

        private void Bind(PlayerController controller)
        {
            player = controller;
            HudStyle.Icons = icons;
            root = (RectTransform)transform;
            var bottom = new Vector2(0.5f, 0f);

            plates = new Nameplates(HudStyle.Stretch(root, "Nameplates"));
            numbers = new FloatingText(HudStyle.Stretch(root, "Numbers"));
            own = new UnitFrame(root, "Own", new Vector2(-420f, 230f), withCast: false);
            target = new UnitFrame(root, "Target", new Vector2(420f, 230f), withCast: true);
            cast = new CastBar(root, bottom, new Vector2(0f, 300f), new Vector2(360f, 24f));
            hand = new AbilityHand(root);
            tip = new AbilityTip(root, match.World, player);
            bar = new ActionBar(root, player, hand, tip);
            alerts = new ControlAlerts(root, player.Fighter.Unit);
            message = HudStyle.Label(HudStyle.Box(root, "Message", new Vector2(0.5f, 0.5f), new Vector2(0f, -140f), new Vector2(600f, 30f)), 20, color: HudStyle.Enemy);

            int points = player.Fighter.Unit.Class.Id == RogueKit.ClassId ? CombatRules.MaxComboPoints : 0;
            comboPoints = new Image[points];
            for (int i = 0; i < points; i++)
            {
                RectTransform gem = HudStyle.Box(root, "Mark " + (i + 1), bottom, new Vector2((i - (points - 1) / 2f) * 34f, 160f), Vector2.one * 20f);
                gem.localRotation = Quaternion.Euler(0f, 0f, 45f);
                comboPoints[i] = HudStyle.Fill(gem, Color.black);
            }

            if (match.IsTraining) training = new TrainingPanel(root, match, player);
            else series = new SeriesPanel(root, match, player);
            leave = new LeavePanel(root);
            book = new SpellBook(root, player, hand, tip);

            player.Used += ShowProblem;
            player.MenuAsked += leave.Toggle;
            player.UnitAt = plates.UnitAt;
            match.World.Happened += alerts.Add;
            match.World.Happened += numbers.Add;
            match.World.Happened += ShowLostCast;
        }

        /// <summary>A cast that got to its end but could not reach the target.</summary>
        private void ShowLostCast(CombatEvent e)
        {
            CombatUnit unit = player.Fighter.Unit;
            if (e.Type != CombatEventType.CastCancelled || e.Source != unit || e.Target == null || e.Target == unit || e.Target.IsDead) return;
            if (!CombatWorld.Faces(unit, e.Target)) Show(CastResult.NotInFront);
            else if (!match.World.HasLineOfSight(unit, e.Target)) Show(CastResult.NoLineOfSight);
        }

        private void ShowProblem(AbilityDefinition ability, CastResult result) => Show(result);

        private void Show(CastResult result)
        {
            string text = HudText.Of(result);
            if (text == null) return;
            message.text = text;
            messageUntil = Time.time + MessageSeconds;
        }

        private CursorKind UnderTheMouse(CombatWorld world, CombatUnit unit)
        {
            if (MousePress.IsOverInterface || hand.Held != null) return CursorKind.Point;
            if (player.Aiming != null) return player.CanAimThere ? CursorKind.Aim : CursorKind.AimFar;
            CombatUnit enemy = player.Pointed;
            return enemy == null ? CursorKind.Point : world.InAttackRange(unit, enemy) ? CursorKind.Attack : CursorKind.AttackFar;
        }

        // After the camera, so what follows a unit does not lag behind it.
        private void LateUpdate()
        {
            Camera view = Camera.main;
            if (player == null || view == null) return;
            CombatWorld world = match.World;
            CombatUnit unit = player.Fighter.Unit;

            own.Update(world, unit, unit);
            target.Update(world, unit.Target, unit);
            cast.Update(world, unit);
            bar.Update(world, unit, player.Aiming);
            plates.Update(world, unit, view);
            numbers.Update(view);
            series?.Update();
            training?.Update();
            book.Update();
            alerts.Update(world);
            hand.Update();
            tip.Update();
            GameCursor.Kind = UnderTheMouse(world, unit);
            for (int i = 0; i < comboPoints.Length; i++) comboPoints[i].color = i < unit.ComboPoints ? HudStyle.ComboPoint : Color.black;

            // Attacks stop by themselves with the back turned. Someone who runs away already knows.
            if (Time.time >= messageUntil && !unit.IsMoving && world.HasItsBackTurned(unit)) Show(CastResult.NotInFront);
            message.enabled = Time.time < messageUntil;
        }
    }
}
