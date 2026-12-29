using System.Collections.Generic;
using System.Linq;
using FourPillars.Combat;
using UnityEngine;
using UnityEngine.UI;

namespace FourPillars.UI
{
    /// <summary>Name, health, resource, states and cast of one unit.</summary>
    public sealed class UnitFrame
    {
        private const int MaxStates = 8;
        // The health just lost stays ivory for a moment and then drains.
        private const float RecentDelay = 0.4f, RecentSpeed = 0.8f;

        private readonly RectTransform root;
        private readonly Text title, health, resource;
        private readonly Image emblem;
        private readonly Bar recentBar, healthBar, shieldBar, resourceBar;
        private readonly CastBar cast;
        private readonly RectTransform resourceBox;
        private readonly List<StateIcon> states = new List<StateIcon>();

        private CombatUnit shown;
        private float recent, lastHealth, hitAt;

        public UnitFrame(Transform parent, string name, Vector2 position, bool withCast)
        {
            root = HudStyle.Framed(parent, name, new Vector2(0.5f, 0f), position, new Vector2(300f, 70f));
            title = HudStyle.Label(HudStyle.Box(root, "Name", new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(284f, 18f)), 17, TextAnchor.MiddleLeft);

            RectTransform healthBox = HudStyle.Box(root, "Health", new Vector2(0.5f, 1f), new Vector2(0f, -34f), new Vector2(284f, 22f));
            HudStyle.Fill(healthBox, Color.black);
            recentBar = new Bar(healthBox, "Recent", HudStyle.Text);
            healthBar = new Bar(healthBox, "Current", HudStyle.Friend);
            shieldBar = new Bar(healthBox, "Shield", HudStyle.Shield);
            health = HudStyle.Number(HudStyle.Stretch(healthBox, "Value"), 16);

            resourceBox = HudStyle.Box(root, "Resource", new Vector2(0.5f, 1f), new Vector2(0f, -55f), new Vector2(284f, 14f));
            HudStyle.Fill(resourceBox, Color.black);
            resourceBar = new Bar(resourceBox, "Current", Color.white);
            resource = HudStyle.Number(HudStyle.Stretch(resourceBox, "Value"), 12);

            // On the outer side, away from the action bar.
            float side = position.x < 0f ? 0f : 1f;
            emblem = HudStyle.Picture(root, "Emblem", new Vector2(side, 0.5f), new Vector2(side > 0f ? 34f : -34f, 0f), Vector2.one * 88f, null);

            for (int i = 0; i < MaxStates; i++) states.Add(new StateIcon(root, i));
            if (withCast) cast = new CastBar(root, new Vector2(0.5f, 0f), new Vector2(0f, -16f), new Vector2(300f, 20f));
        }

        public void Update(CombatWorld world, CombatUnit unit, CombatUnit viewer)
        {
            root.gameObject.SetActive(unit != null);
            if (unit == null)
            {
                shown = null;
                return;
            }

            float current = unit.Health / unit.MaxHealth;
            if (shown != unit)
            {
                shown = unit;
                emblem.sprite = unit.Owner == null && !unit.IsDummy ? UiTheme.Current.EmblemOf(unit.Class.Id) : null;
                emblem.enabled = emblem.sprite != null;
                recent = lastHealth = current;
                resourceBox.gameObject.SetActive(!unit.IsDummy);
                healthBar.Image.color = unit.Team == viewer.Team ? HudStyle.Friend : HudStyle.Enemy;
                resourceBar.Image.color = HudStyle.ResourceColor(unit.Class.Id);
            }
            if (current < lastHealth) hitAt = Time.time;
            lastHealth = current;
            if (Time.time > hitAt + RecentDelay || recent < current) recent = Mathf.Max(current, recent - RecentSpeed * Time.deltaTime);

            CombatUnit theirTarget = unit == viewer ? null : unit.Target;
            title.text = theirTarget == null ? unit.Name : $"{unit.Name}  >  {theirTarget.Name}";
            healthBar.Set(0f, current);
            recentBar.Set(current, recent);
            shieldBar.Set(0f, unit.Effects.Sum(e => e.Absorb) / unit.MaxHealth);
            health.text = unit.IsDead ? "Muerto" : $"{Mathf.CeilToInt(unit.Health)} / {Mathf.CeilToInt(unit.MaxHealth)}";
            resourceBar.Set(0f, unit.MaxResource > 0f ? unit.Resource / unit.MaxResource : 0f);
            resource.text = unit.Owner != null ? "" : Mathf.FloorToInt(unit.Resource).ToString();

            // Controls, then harmful effects, then the rest.
            List<Effect> sorted = unit.Effects.OrderBy(e => e.Control != null ? 0 : e.Harmful ? 1 : 2).ToList();
            for (int i = 0; i < states.Count; i++) states[i].Update(world, i < sorted.Count ? sorted[i] : null);
            cast?.Update(world, unit);
        }

        private sealed class StateIcon
        {
            private readonly RectTransform root;
            private readonly Image border, icon;
            private readonly Text initials, time;
            private string shown;

            public StateIcon(Transform parent, int index)
            {
                root = HudStyle.Box(parent, "State " + (index + 1), new Vector2(0f, 1f), new Vector2(16f + index * 36f, 20f), new Vector2(32f, 32f));
                HudStyle.Plate(root, HudStyle.Panel);
                icon = HudStyle.Fill(HudStyle.Stretch(root, "Icon", 4f), Color.white);
                border = HudStyle.Ring(root, Color.white);
                initials = HudStyle.Label(HudStyle.Stretch(root, "Initials"), 13, TextAnchor.UpperCenter);
                time = HudStyle.Number(HudStyle.Stretch(root, "Time"), 15, TextAnchor.LowerCenter, HudStyle.Warning);
            }

            public void Update(CombatWorld world, Effect effect)
            {
                root.gameObject.SetActive(effect != null);
                if (effect == null) return;
                border.color = HudStyle.DispelColor(effect);
                if (shown != effect.Id)
                {
                    shown = effect.Id;
                    HudStyle.ShowIcon(icon, initials, Effect.KeyOf(shown), HudText.NameOf(effect.Source, shown));
                }
                time.text = HudText.Seconds((float)(effect.EndsAt - world.Now));
            }
        }
    }

    /// <summary>What a unit is casting. A channel empties instead of filling.</summary>
    public sealed class CastBar
    {
        private readonly RectTransform root;
        private readonly Bar bar;
        private readonly Text label;

        public CastBar(Transform parent, Vector2 anchor, Vector2 position, Vector2 size)
        {
            root = HudStyle.Framed(parent, "Cast", anchor, position, size);
            bar = new Bar(HudStyle.Stretch(root, "Area", 2f), "Progress", HudStyle.Teal);
            label = HudStyle.Label(HudStyle.Stretch(root, "Label"), 15);
        }

        public void Update(CombatWorld world, CombatUnit unit)
        {
            Cast cast = unit?.Cast;
            root.gameObject.SetActive(cast != null);
            if (cast == null) return;
            float left = Mathf.Max(0f, (float)(cast.EndsAt - world.Now));
            float part = left / (float)(cast.EndsAt - cast.StartedAt);
            bar.Set(0f, cast.Ability.Channeled ? part : 1f - part);
            label.text = $"{cast.Ability.Data.Name}  {left:0.0}";
        }
    }
}
