using System.Collections.Generic;
using FourPillars.Combat;
using UnityEngine;
using UnityEngine.UI;

namespace FourPillars.UI
{
    /// <summary>Numbers that rise from whoever takes the damage or healing.</summary>
    public sealed class FloatingText
    {
        private const float Life = 1.1f, Rise = 70f, Height = 2.1f;

        private sealed class Entry
        {
            public Text Text;
            public Vector3 Position;
            public float Start, Offset;
            public bool Critical;
        }

        private readonly RectTransform root;
        private readonly List<Entry> active = new List<Entry>();
        private readonly Stack<Entry> free = new Stack<Entry>();
        private int count;

        public FloatingText(RectTransform root) => this.root = root;

        public void Add(CombatEvent e)
        {
            switch (e.Type)
            {
                case CombatEventType.Damage: Show(e, e.Amount.ToString("0"), e.Periodic ? HudStyle.Periodic : Color.white); break;
                case CombatEventType.Healing: Show(e, "+" + e.Amount.ToString("0"), HudStyle.Healing); break;
                case CombatEventType.Absorbed: Show(e, $"({e.Amount:0})", Color.gray); break;
                case CombatEventType.Immune: Show(e, "Inmune", HudStyle.Muted); break;
                case CombatEventType.Interrupted: Show(e, "Interrumpido", HudStyle.Warning); break;
            }
        }

        public void Update(Camera view)
        {
            for (int i = active.Count - 1; i >= 0; i--)
            {
                Entry entry = active[i];
                float age = (Time.time - entry.Start) / Life;
                if (age >= 1f)
                {
                    entry.Text.enabled = false;
                    free.Push(entry);
                    active.RemoveAt(i);
                    continue;
                }
                bool visible = WorldToCanvas(view, root, entry.Position, out Vector2 point);
                entry.Text.enabled = visible;
                if (!visible) continue;
                entry.Text.rectTransform.anchoredPosition = point + new Vector2(entry.Offset, age * Rise);
                float bounce = entry.Critical ? 1.5f + 0.5f * Mathf.Max(0f, 1f - age * 6f) : 1f;
                entry.Text.rectTransform.localScale = Vector3.one * bounce;
                Color color = entry.Text.color;
                color.a = Mathf.Clamp01((1f - age) * 3f);
                entry.Text.color = color;
            }
        }

        /// <returns>False if the point is behind the camera.</returns>
        public static bool WorldToCanvas(Camera view, RectTransform canvas, Vector3 position, out Vector2 point)
        {
            Vector3 place = view.WorldToViewportPoint(position);
            point = new Vector2((place.x - 0.5f) * canvas.rect.width, (place.y - 0.5f) * canvas.rect.height);
            return place.z > 0f;
        }

        private void Show(CombatEvent e, string text, Color color)
        {
            Entry entry = free.Count > 0 ? free.Pop() : new Entry
            {
                Text = HudStyle.Number(HudStyle.Box(root, "Number", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(100f, 30f)), 22)
            };
            entry.Text.text = text;
            entry.Text.color = color;
            entry.Position = e.Target.Position + Vector3.up * Height;
            entry.Start = Time.time;
            entry.Critical = e.Critical;
            // Neighbors do not land on top of each other.
            entry.Offset = (count++ % 5 - 2) * 26f;
            active.Add(entry);
        }
    }
}
