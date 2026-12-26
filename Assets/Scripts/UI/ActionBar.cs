using System.Collections.Generic;
using FourPillars.Combat;
using FourPillars.Core;
using FourPillars.Match;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace FourPillars.UI
{
    /// <summary>The 10 main slots, the 6 secondary ones and Break Free, with key, cost and cooldown.</summary>
    public sealed class ActionBar
    {
        private const int MainSlots = 10;

        private readonly List<Slot> slots = new List<Slot>();
        private readonly Slot breakFree;
        private IReadOnlyList<AbilityDefinition> shown;

        public ActionBar(Transform parent, PlayerController player)
        {
            CombatUnit unit = player.Fighter.Unit;
            for (int i = 0; i < player.Controls.Slots.Count; i++)
            {
                bool main = i < MainSlots;
                float size = main ? 60f : 48f, step = size + 4f;
                int column = main ? i : i - MainSlots, columns = main ? MainSlots : player.Controls.Slots.Count - MainSlots;
                var position = new Vector2((column - (columns - 1) / 2f) * step, main ? 80f : 24f);
                int index = i;
                slots.Add(new Slot(parent, position, size, KeyName(player.Controls.Slots[i]), () => player.UseSlot(index)));
            }
            breakFree = new Slot(parent, new Vector2(200f, 24f), 48f, KeyName(player.Controls.BreakFree), null);
            breakFree.Show(CombatRules.BreakFreeId, HudText.NameOf(unit, CombatRules.BreakFreeId));
        }

        public void Update(CombatWorld world, CombatUnit unit, AbilityDefinition aiming)
        {
            // The talents can add or remove some.
            if (shown != unit.Abilities)
            {
                shown = unit.Abilities;
                for (int i = 0; i < slots.Count; i++) slots[i].SetAbility(i < shown.Count ? shown[i] : null);
            }
            foreach (Slot slot in slots) slot.Update(world, unit, aiming);
            breakFree.ShowCooldown(world.CooldownLeft(unit, CombatRules.BreakFreeId), CombatRules.BreakFreeCooldown);
        }

        private static string KeyName(InputAction action) =>
            action.GetBindingDisplayString(InputBinding.DisplayStringOptions.DontIncludeInteractions).Replace("Shift+", "M ").Replace("Shift", "M");

        private sealed class Slot
        {
            private readonly Image border, icon, shade;
            private readonly Text initials, key, cost, time;
            private AbilityDefinition ability;

            public Slot(Transform parent, Vector2 position, float size, string keyName, UnityEngine.Events.UnityAction use)
            {
                RectTransform root = HudStyle.Box(parent, "Slot " + keyName, new Vector2(0.5f, 0f), position, Vector2.one * size);
                border = HudStyle.Fill(root, HudStyle.Copper, clickable: use != null);
                HudStyle.Fill(HudStyle.Stretch(root, "Back", 2f), HudStyle.Panel);
                icon = HudStyle.Fill(HudStyle.Stretch(root, "Icon", 2f), Color.white);
                icon.enabled = false;
                initials = HudStyle.Label(HudStyle.Stretch(root, "Initials"), size > 50f ? 20 : 16);
                shade = HudStyle.Fill(HudStyle.Stretch(root, "Cooldown", 2f), new Color(0f, 0f, 0f, 0.7f));
                shade.type = Image.Type.Filled;
                shade.fillMethod = Image.FillMethod.Radial360;
                shade.fillOrigin = (int)Image.Origin360.Top;
                shade.fillClockwise = false;
                time = HudStyle.Label(HudStyle.Stretch(root, "Time"), size > 50f ? 26 : 20);
                key = HudStyle.Label(HudStyle.Stretch(root, "Key", 4f), 12, TextAnchor.UpperLeft);
                key.text = keyName;
                cost = HudStyle.Label(HudStyle.Stretch(root, "Cost", 4f), 12, TextAnchor.LowerRight, HudStyle.Muted);
                ShowCooldown(0f, 1f);
                if (use == null) return;
                Button button = root.gameObject.AddComponent<Button>();
                button.navigation = new Navigation { mode = Navigation.Mode.None };
                button.onClick.AddListener(use);
            }

            public void SetAbility(AbilityDefinition other)
            {
                ability = other;
                Show(other?.Id, other?.Data.Name ?? "");
                if (other != null) return;
                ShowCooldown(0f, 1f);
                cost.text = "";
                key.color = HudStyle.Text;
                border.color = HudStyle.Copper;
            }

            public void Show(string id, string name) => HudStyle.ShowIcon(icon, initials, id, name);

            public void ShowCooldown(float left, float total)
            {
                shade.fillAmount = total > 0f ? left / total : 0f;
                // The global cooldown sweeps without a number.
                time.text = left > 0f && total > 2f ? HudText.Seconds(left) : "";
            }

            public void Update(CombatWorld world, CombatUnit unit, AbilityDefinition aiming)
            {
                if (ability == null) return;
                float price = unit.Number(ability, BalanceKeys.Cost);
                cost.text = price > 0f ? price.ToString("0") : "";

                float own = world.CooldownLeft(unit, ability.Id), global = ability.OffGlobalCooldown ? 0f : world.GlobalCooldownLeft(unit);
                if (own >= global) ShowCooldown(own, unit.Number(ability, BalanceKeys.Cooldown));
                else ShowCooldown(global, world.Math.GlobalCooldown(unit.Haste));

                bool far = ability.Target == TargetKind.Enemy && unit.Target != null
                    && Vector3.Distance(unit.Position, unit.Target.Position) > unit.RangeOf(ability);
                key.color = far ? HudStyle.Enemy : HudStyle.Text;
                icon.color = price > unit.Resource ? HudStyle.NoResource : Color.white;
                border.color = ability == aiming ? HudStyle.Warning : HudStyle.Copper;
            }
        }
    }
}
