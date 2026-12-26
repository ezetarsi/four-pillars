using System;
using System.Collections.Generic;
using FourPillars.Core;

namespace FourPillars.Combat
{
    /// <summary>The abilities of each class. A class that is not here yet has none.</summary>
    public static class ClassKits
    {
        public static IReadOnlyList<AbilityDefinition> Create(Balance balance, string classId)
        {
            switch (classId)
            {
                case HunterKit.ClassId: return HunterKit.Create(balance);
                case RogueKit.ClassId: return RogueKit.Create(balance);
                default: return Array.Empty<AbilityDefinition>();
            }
        }

        private static readonly ClassPassives NoPassives = new ClassPassives(), Hunter = new HunterPassives(), Rogue = new RoguePassives();

        internal static ClassPassives PassivesOf(string classId) => classId == HunterKit.ClassId ? Hunter : classId == RogueKit.ClassId ? Rogue : NoPassives;

        internal static void OnAdded(CombatWorld world, CombatUnit unit)
        {
            if (unit.Class.Id == HunterKit.ClassId) HunterKit.SummonHound(world, unit);
        }
    }
}
