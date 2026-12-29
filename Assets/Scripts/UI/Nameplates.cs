using System.Collections.Generic;
using FourPillars.Combat;
using UnityEngine;

namespace FourPillars.UI
{
    /// <summary>Small health bar over every other unit the player can see.</summary>
    public sealed class Nameplates
    {
        private const float Height = 2.25f;

        private readonly RectTransform root;
        private readonly Dictionary<CombatUnit, Plate> plates = new Dictionary<CombatUnit, Plate>();

        public Nameplates(RectTransform root) => this.root = root;

        public void Update(CombatWorld world, CombatUnit viewer, Camera view)
        {
            foreach (CombatUnit unit in world.Units)
            {
                if (unit == viewer) continue;
                if (!plates.TryGetValue(unit, out Plate plate)) plates.Add(unit, plate = new Plate(root, unit.Team == viewer.Team));
                Vector3 head = unit.Position + Vector3.up * (unit.Owner == null ? Height : Height / 2f);
                bool visible = FloatingText.WorldToCanvas(view, root, head, out Vector2 point) && !unit.IsDead && CombatWorld.CanSee(viewer, unit);
                plate.Update(world, unit, visible, point);
            }
        }

        /// <summary>The unit whose bar is on that place of the screen, or null.</summary>
        public CombatUnit UnitAt(Vector2 point)
        {
            foreach (KeyValuePair<CombatUnit, Plate> plate in plates)
                if (plate.Value.Contains(point)) return plate.Key;
            return null;
        }

        private sealed class Plate
        {
            private readonly RectTransform box;
            private readonly Bar health;
            private readonly CastBar cast;

            public Plate(Transform parent, bool friendly)
            {
                box = HudStyle.Framed(parent, "Plate", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(150f, 14f));
                health = new Bar(HudStyle.Stretch(box, "Health", 2f), "Current", friendly ? HudStyle.Friend : HudStyle.Enemy);
                cast = new CastBar(box, new Vector2(0.5f, 0f), new Vector2(0f, -10f), new Vector2(150f, 16f));
            }

            // The bar is thin, so a bit around it also counts.
            public bool Contains(Vector2 point) => box.gameObject.activeSelf
                && RectTransformUtility.RectangleContainsScreenPoint(box, point, null, new Vector4(-6f, -14f, -6f, -14f));

            public void Update(CombatWorld world, CombatUnit unit, bool visible, Vector2 point)
            {
                box.gameObject.SetActive(visible);
                if (!visible) return;
                box.anchoredPosition = point;
                health.Set(0f, unit.Health / unit.MaxHealth);
                cast.Update(world, unit);
            }
        }
    }
}
