using System;
using System.Collections.Generic;
using FourPillars.Combat;
using FourPillars.Core;
using FourPillars.Match;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace FourPillars.UI
{
    /// <summary>
    /// The 10 main slots, the 6 secondary ones and Break Free, with key, cost and cooldown.
    /// Dragging moves an ability to another slot, or off the bar. Shift and a click also pick it up.
    /// </summary>
    public sealed class ActionBar
    {
        public const int MainSlots = 10;

        private readonly List<Slot> slots = new List<Slot>();
        private readonly Slot breakFree;
        private readonly PlayerController player;
        private readonly AbilityHand hand;

        public ActionBar(Transform parent, PlayerController player, AbilityHand hand, AbilityTip tip)
        {
            this.player = player;
            this.hand = hand;
            for (int i = 0; i < player.Controls.Slots.Count; i++)
            {
                bool main = i < MainSlots;
                float size = main ? 60f : 48f, step = size + 4f;
                int column = main ? i : i - MainSlots, columns = main ? MainSlots : player.Controls.Slots.Count - MainSlots;
                var position = new Vector2((column - (columns - 1) / 2f) * step, main ? 80f : 24f);
                int index = i;
                var slot = new Slot(parent, position, size, KeyName(player.Controls.Slots[i]), () => Click(index));
                slot.Pointer.Slot = index;
                slot.Pointer.Pointed = inside => tip.Point(slot.Root, inside ? () => player.Bar.At(index) : (Func<AbilityDefinition>)null);
                slot.Pointer.DragStarted = () => PickUp(index, drag: true);
                slot.Pointer.DragEnded = place => hand.EndDrag(player.Bar, place);
                slots.Add(slot);
            }
            breakFree = new Slot(parent, new Vector2(200f, 24f), 48f, KeyName(player.Controls.BreakFree), player.BreakFree);
            breakFree.Show(CombatRules.BreakFreeId, HudText.NameOf(player.Fighter.Unit, CombatRules.BreakFreeId));
            breakFree.Pointer.Pointed = inside => tip.PointBreakFree(breakFree.Root, inside);
        }

        public void Update(CombatWorld world, CombatUnit unit, AbilityDefinition aiming)
        {
            for (int i = 0; i < slots.Count; i++)
            {
                slots[i].SetAbility(player.Bar.At(i));
                slots[i].Update(world, unit, aiming, hand.Held != null);
            }
            breakFree.ShowCooldown(world.CooldownLeft(unit, CombatRules.BreakFreeId), CombatRules.BreakFreeCooldown);
        }

        private static bool ShiftHeld => Keyboard.current != null && Keyboard.current.shiftKey.isPressed;

        private void Click(int slot)
        {
            if (hand.Held != null) hand.PutIn(player.Bar, slot);
            else if (ShiftHeld) PickUp(slot, drag: false);
            else player.UseSlot(slot);
        }

        private void PickUp(int slot, bool drag)
        {
            if (hand.Held != null || (ActionLayout.IsLocked && !ShiftHeld) || player.Bar.At(slot) == null) return;
            hand.Hold(player.Bar.Take(slot), drag);
        }

        private static string KeyName(InputAction action) =>
            HudText.KeyOf(action).Replace("Shift+", "M ").Replace("Shift", "M");

        private sealed class Slot
        {
            private readonly Image border, icon, shade;
            private readonly Text initials, key, cost, time;
            private AbilityDefinition ability;

            public RectTransform Root { get; }
            public AbilityPointer Pointer { get; }

            public Slot(Transform parent, Vector2 position, float size, string keyName, UnityEngine.Events.UnityAction use)
            {
                Root = HudStyle.Box(parent, "Slot " + keyName, new Vector2(0.5f, 0f), position, Vector2.one * size);
                HudStyle.Plate(Root, HudStyle.Panel, clickable: true);
                icon = HudStyle.Fill(HudStyle.Stretch(Root, "Icon", 4f), Color.white);
                icon.enabled = false;
                initials = HudStyle.Label(HudStyle.Stretch(Root, "Initials"), size > 50f ? 20 : 16);
                shade = HudStyle.Fill(HudStyle.Stretch(Root, "Cooldown", 4f), new Color(0f, 0f, 0f, 0.7f));
                HudStyle.Clock(shade);
                border = HudStyle.Ring(Root, HudStyle.Copper);
                time = HudStyle.Number(HudStyle.Stretch(Root, "Time"), size > 50f ? 26 : 20);
                key = HudStyle.Number(HudStyle.Stretch(Root, "Key", 6f), 14, TextAnchor.UpperLeft);
                key.text = keyName;
                cost = HudStyle.Number(HudStyle.Stretch(Root, "Cost", 6f), 14, TextAnchor.LowerRight, HudStyle.Muted);
                ShowCooldown(0f, 1f);
                Button button = Root.gameObject.AddComponent<Button>();
                button.navigation = new Navigation { mode = Navigation.Mode.None };
                button.onClick.AddListener(use);
                Pointer = Root.gameObject.AddComponent<AbilityPointer>();
            }

            public void SetAbility(AbilityDefinition other)
            {
                if (ability == other) return;
                ability = other;
                Show(other?.Id, other?.Data.Name ?? "");
                if (other != null) return;
                ShowCooldown(0f, 1f);
                cost.text = "";
                key.color = HudStyle.Text;
            }

            public void Show(string id, string name) => HudStyle.ShowIcon(icon, initials, id, name);

            public void ShowCooldown(float left, float total)
            {
                shade.fillAmount = total > 0f ? left / total : 0f;
                // The global cooldown sweeps without a number.
                time.text = left > 0f && total > 2f ? HudText.Seconds(left) : "";
            }

            /// <param name="canDrop">The cursor carries an ability that can go here.</param>
            public void Update(CombatWorld world, CombatUnit unit, AbilityDefinition aiming, bool canDrop)
            {
                border.color = canDrop ? HudStyle.Friend : ability != null && ability == aiming ? HudStyle.Warning : HudStyle.Copper;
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
            }
        }
    }
}
