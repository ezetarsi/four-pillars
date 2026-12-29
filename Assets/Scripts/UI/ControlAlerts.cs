using System.Collections.Generic;
using System.Linq;
using FourPillars.Combat;
using FourPillars.Core;
using UnityEngine;
using UnityEngine.UI;

namespace FourPillars.UI
{
    /// <summary>What stops or slows the player, in the middle of the screen: icon of the ability, what it does and time left.</summary>
    public sealed class ControlAlerts
    {
        private const int Most = 4;
        private const float Height = 110f, Step = 128f, PopSeconds = 0.15f, Popped = 0.35f;
        // An area renews its effect all the time, so its clock says nothing.
        private const float ShortestClock = 1f;

        private struct Alert
        {
            public string Id, Name, Text;
            public double StartedAt, EndsAt;
            public int Order;
            public bool HasClock;
        }

        private readonly CombatUnit unit;
        private readonly List<View> views = new List<View>();
        private readonly List<Alert> alerts = new List<Alert>();
        private Alert locked;

        public ControlAlerts(Transform parent, CombatUnit unit)
        {
            this.unit = unit;
            RectTransform root = HudStyle.Box(parent, "Alerts", Vector2.one * 0.5f, new Vector2(0f, Height), Vector2.zero);
            for (int i = 0; i < Most; i++) views.Add(new View(root, i));
        }

        /// <summary>An interruption is not an effect: it only happens.</summary>
        public void Add(CombatEvent e)
        {
            if (e.Type != CombatEventType.Interrupted || e.Target != unit) return;
            locked = new Alert { Id = e.Id, Name = HudText.NameOf(unit, e.Id), Text = "Interrumpido", StartedAt = e.Time, EndsAt = e.Time + e.Amount, Order = 5, HasClock = true };
        }

        public void Update(CombatWorld world)
        {
            alerts.Clear();
            foreach (Effect effect in unit.Effects)
            {
                bool slows = effect.Harmful && effect.Slow > 0f;
                if (effect.Control == null && !slows) continue;
                alerts.Add(new Alert
                {
                    Id = Effect.KeyOf(effect.Id),
                    Name = HudText.NameOf(effect.Source, effect.Id),
                    Text = effect.Control is ControlCategory category ? HudText.Of(category) : $"Lento -{effect.Slow * 100f:0} %",
                    StartedAt = effect.StartedAt,
                    EndsAt = effect.EndsAt,
                    HasClock = effect.Duration > ShortestClock,
                    Order = effect.Incapacitates ? 0 : effect.Control != null ? 1 : 6
                });
            }
            if (locked.EndsAt > world.Now && !unit.IsDead) alerts.Add(locked);

            // The worst one in the middle, and the others to its sides.
            List<Alert> sorted = alerts.OrderBy(a => a.Order).ThenByDescending(a => a.EndsAt).Take(Most).ToList();
            for (int i = 0; i < Most; i++)
            {
                if (i < sorted.Count) views[i].Show(sorted[i], world.Now, (i - (sorted.Count - 1) / 2f) * Step);
                else views[i].Hide();
            }
        }

        private sealed class View
        {
            private const float Size = 72f;

            private readonly RectTransform root;
            private readonly Image icon, shade, border;
            private readonly Text initials, label, time;

            public View(Transform parent, int index)
            {
                root = HudStyle.Box(parent, "Alert " + (index + 1), Vector2.one * 0.5f, Vector2.zero, Vector2.one * Size);
                HudStyle.Plate(root, HudStyle.Panel);
                icon = HudStyle.Fill(HudStyle.Stretch(root, "Icon", 4f), Color.white);
                initials = HudStyle.Label(HudStyle.Stretch(root, "Initials"), 24);
                shade = HudStyle.Fill(HudStyle.Stretch(root, "Clock", 4f), new Color(0f, 0f, 0f, 0.65f));
                HudStyle.Clock(shade);
                border = HudStyle.Ring(root, HudStyle.Enemy);
                label = HudStyle.Number(HudStyle.Box(root, "Text", new Vector2(0.5f, 1f), new Vector2(0f, 16f), new Vector2(Step, 26f)), 21, color: HudStyle.Warning);
                time = HudStyle.Number(HudStyle.Box(root, "Time", new Vector2(0.5f, 0f), new Vector2(0f, -18f), new Vector2(Step, 34f)), 30);
            }

            public void Hide() => root.gameObject.SetActive(false);

            public void Show(in Alert alert, double now, float x)
            {
                root.gameObject.SetActive(true);
                root.anchoredPosition = new Vector2(x, 0f);
                float left = Mathf.Max(0f, (float)(alert.EndsAt - now)), total = (float)(alert.EndsAt - alert.StartedAt), age = (float)(now - alert.StartedAt);
                HudStyle.ShowIcon(icon, initials, alert.Id, alert.Name);
                border.color = alert.Order == 0 ? HudStyle.Enemy : alert.Order == 6 ? HudStyle.NoResource : HudStyle.Warning;
                label.text = alert.Text;
                time.text = alert.HasClock ? HudText.Seconds(left) : "";
                shade.fillAmount = alert.HasClock ? 1f - left / total : 0f;
                root.localScale = Vector3.one * (1f + Popped * Mathf.Clamp01(1f - age / PopSeconds));
            }
        }
    }
}
