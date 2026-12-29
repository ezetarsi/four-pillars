using System;
using System.Linq;
using FourPillars.Combat;
using FourPillars.Match;
using UnityEngine;
using UnityEngine.UI;

namespace FourPillars.UI
{
    /// <summary>Description of the ability under the mouse. Its numbers follow the fight while it is open.</summary>
    public sealed class AbilityTip
    {
        private const float Width = 460f, Margin = 20f, Gap = 10f, Edge = 8f;

        private readonly CombatWorld world;
        private readonly PlayerController player;
        private readonly RectTransform root, canvas;
        private readonly Text title, left, right, about, formula;

        private RectTransform near;
        private Func<AbilityDefinition> pointed;
        private bool showsBreakFree;

        public bool IsOpen => root.gameObject.activeSelf;

        public AbilityTip(RectTransform canvas, CombatWorld world, PlayerController player)
        {
            this.canvas = canvas;
            this.world = world;
            this.player = player;
            root = HudStyle.Box(canvas, "Ability tip", Vector2.one * 0.5f, Vector2.zero, new Vector2(Width, 200f));
            Color back = HudStyle.Panel;
            back.a = 1f;
            HudStyle.Plate(root, back);
            HudStyle.Ring(root, HudStyle.Copper);
            title = Paragraph("Name", HudStyle.Title, 24, HudStyle.Text);
            left = Paragraph("Facts", HudStyle.Number, 18, HudStyle.Text);
            right = Paragraph("More facts", HudStyle.Number, 18, HudStyle.Text);
            right.alignment = TextAnchor.UpperRight;
            about = Paragraph("About", HudStyle.Label, 18, HudStyle.Muted);
            formula = Paragraph("Formula", HudStyle.Number, 18, HudStyle.Text);
            formula.lineSpacing = left.lineSpacing = right.lineSpacing = 1.15f;
            root.gameObject.SetActive(false);
        }

        /// <param name="ability">What there is now in that place. Null when the mouse leaves it.</param>
        public void Point(RectTransform place, Func<AbilityDefinition> ability)
        {
            if (ability == null && near != place) return;
            near = place;
            pointed = ability;
            showsBreakFree = false;
            Update();
        }

        public void PointBreakFree(RectTransform place, bool inside)
        {
            if (!inside && near != place) return;
            near = place;
            pointed = null;
            showsBreakFree = inside;
            Update();
        }

        public void Update()
        {
            AbilityDefinition ability = pointed?.Invoke();
            root.gameObject.SetActive(ability != null || showsBreakFree);
            if (!IsOpen) return;
            CombatUnit unit = player.Fighter.Unit;
            if (ability != null)
            {
                title.text = ability.Data.Name;
                var facts = AbilityText.Facts(world, unit, ability).Where(fact => fact.Left.Length + fact.Right.Length > 0).ToArray();
                left.text = string.Join("\n", facts.Select(fact => fact.Left));
                right.text = string.Join("\n", facts.Select(fact => fact.Right));
                about.text = AbilityText.Description(ability);
                formula.text = string.Join("\n", AbilityText.Formula(world, unit, ability, CombatWorld.CanTarget(unit, unit.Target) ? unit.Target : null));
            }
            else
            {
                title.text = HudText.NameOf(unit, CombatRules.BreakFreeId);
                left.text = "Instantánea";
                right.text = $"{CombatRules.BreakFreeCooldown:0} s de enfriamiento";
                about.text = $"Te saca todos los controles y te hace inmune a ellos durante {CombatRules.BreakFreeImmunity:0} s. Se puede usar mientras estás controlado.";
                formula.text = "";
            }
            Arrange();
        }

        private Text Paragraph(string name, Func<RectTransform, int, TextAnchor, Color?, Text> make, int size, Color color)
        {
            RectTransform box = HudStyle.Box(root, name, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(Width - 2f * Margin, 30f));
            box.pivot = new Vector2(0.5f, 1f);
            Text text = make(box, size, TextAnchor.UpperLeft, color);
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            return text;
        }

        private void Arrange()
        {
            float y = Margin;
            Place(title, ref y, 6f);
            float facts = y;
            Place(right, ref facts, 0f);
            Place(left, ref y, 12f);
            Place(about, ref y, formula.text.Length > 0 ? 12f : 0f);
            if (formula.text.Length > 0) Place(formula, ref y, 0f);
            else formula.rectTransform.sizeDelta = new Vector2(formula.rectTransform.sizeDelta.x, 0f);
            root.sizeDelta = new Vector2(Width, y + Margin);
            root.SetAsLastSibling();

            // Over its place if it fits, or to its right.
            Vector2 half = root.sizeDelta / 2f, screen = canvas.rect.size / 2f - Vector2.one * Edge, size = near.rect.size / 2f;
            Vector2 center = canvas.InverseTransformPoint(near.TransformPoint(near.rect.center));
            Vector2 spot = center + Vector2.up * (size.y + Gap + half.y);
            if (spot.y + half.y > screen.y) spot = center + Vector2.right * (size.x + Gap + half.x);
            root.anchoredPosition = new Vector2(Mathf.Clamp(spot.x, half.x - screen.x, screen.x - half.x), Mathf.Clamp(spot.y, half.y - screen.y, screen.y - half.y));
        }

        private static void Place(Text text, ref float y, float after)
        {
            RectTransform box = text.rectTransform;
            float height = text.preferredHeight;
            box.anchoredPosition = new Vector2(0f, -y);
            box.sizeDelta = new Vector2(box.sizeDelta.x, height);
            y += height + after;
        }
    }
}
