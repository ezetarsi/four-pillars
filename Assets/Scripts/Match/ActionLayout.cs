using System;
using System.Collections.Generic;
using System.Linq;
using FourPillars.Combat;
using UnityEngine;

namespace FourPillars.Match
{
    /// <summary>
    /// Which ability is in each slot of the bars, saved on this PC for each class.
    /// What the player never placed goes to the first free slot, in the order of the class.
    /// </summary>
    public sealed class ActionLayout
    {
        public const int SlotCount = GameControls.SlotCount;

        private const char Separator = ',', Part = '|';
        private const string LockKey = "bars.locked";

        private readonly CombatUnit unit;
        private readonly string key;
        // What the player placed. One that a talent took away keeps its slot, for when it comes back.
        private readonly string[] placed = new string[SlotCount];
        private readonly HashSet<string> thrownAway = new HashSet<string>();
        private readonly AbilityDefinition[] shown = new AbilityDefinition[SlotCount];
        private IReadOnlyList<AbilityDefinition> known;

        /// <summary>With the bars locked, only Shift takes something out of them.</summary>
        public static bool IsLocked
        {
            get => PlayerPrefs.GetInt(LockKey, 0) == 1;
            set => PlayerPrefs.SetInt(LockKey, value ? 1 : 0);
        }

        public ActionLayout(CombatUnit unit)
        {
            this.unit = unit;
            key = KeyOf(unit.Class.Id);
            string[] saved = PlayerPrefs.GetString(key, "").Split(Part);
            if (saved.Length != 2) return;
            string[] ids = saved[0].Split(Separator);
            for (int i = 0; i < SlotCount && i < ids.Length; i++) placed[i] = ids[i].Length > 0 ? ids[i] : null;
            thrownAway.UnionWith(saved[1].Split(Separator).Where(id => id.Length > 0));
        }

        public static void Clear(string classId) => PlayerPrefs.DeleteKey(KeyOf(classId));

        /// <returns>Null if the slot is empty.</returns>
        public AbilityDefinition At(int slot)
        {
            if (known != unit.Abilities) Arrange();
            return slot >= 0 && slot < SlotCount ? shown[slot] : null;
        }

        /// <summary>Puts an ability in a slot.</summary>
        /// <returns>The one that was there, or null.</returns>
        public AbilityDefinition Put(int slot, AbilityDefinition ability)
        {
            AbilityDefinition before = At(slot);
            Change(slot, ability);
            return before;
        }

        /// <summary>Leaves a slot empty.</summary>
        /// <returns>The one that was there, or null.</returns>
        public AbilityDefinition Take(int slot) => Put(slot, null);

        /// <summary>Everything back to the order of the class.</summary>
        public void Reset()
        {
            Array.Clear(placed, 0, SlotCount);
            thrownAway.Clear();
            PlayerPrefs.DeleteKey(key);
            Arrange();
        }

        private static string KeyOf(string classId) => $"{PlayerBuilds.KeyPrefix}.{classId}.bar";

        private void Change(int slot, AbilityDefinition ability)
        {
            // From now on everything stays where the player sees it.
            for (int i = 0; i < SlotCount; i++)
                if (shown[i] != null) placed[i] = shown[i].Id;
            placed[slot] = ability?.Id;
            foreach (AbilityDefinition one in known)
            {
                if (placed.Contains(one.Id)) thrownAway.Remove(one.Id);
                else thrownAway.Add(one.Id);
            }
            PlayerPrefs.SetString(key, string.Join(Separator.ToString(), placed.Select(id => id ?? "")) + Part + string.Join(Separator.ToString(), thrownAway));
            PlayerPrefs.Save();
            Arrange();
        }

        private void Arrange()
        {
            known = unit.Abilities;
            for (int i = 0; i < SlotCount; i++) shown[i] = placed[i] == null ? null : unit.FindAbility(placed[i]);
            foreach (AbilityDefinition ability in known)
            {
                if (placed.Contains(ability.Id) || thrownAway.Contains(ability.Id)) continue;
                int free = Array.FindIndex(shown, one => one == null);
                // Better one that nothing is waiting for.
                for (int i = SlotCount - 1; i >= 0; i--)
                    if (shown[i] == null && placed[i] == null) free = i;
                if (free >= 0) shown[free] = ability;
            }
        }
    }
}
