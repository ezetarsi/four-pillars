using System;
using System.Collections.Generic;
using System.Linq;

namespace FourPillars.Core
{
    /// <summary>The three trees of a class in their official order, which is also the order of the digits of a code.</summary>
    public sealed class ClassTalents
    {
        public const int TalentsPerTree = 11;

        // Tree order, and which ones the first build fills and starts. The balance does not carry it.
        private static readonly Dictionary<string, (string[] Trees, int Main, int Second)> Layouts = new Dictionary<string, (string[], int, int)>
        {
            ["cazador"] = (new[] { "Manada", "Puntería", "Trampero" }, 1, 2),
            ["picaro"] = (new[] { "Ponzoña", "Duelista", "Penumbra" }, 1, 2),
        };

        private readonly Dictionary<string, int> slotOf = new Dictionary<string, int>();

        public string ClassId { get; }
        public IReadOnlyList<string> Trees { get; }
        /// <summary>From A to K of the first tree, then the second and the third.</summary>
        public IReadOnlyList<TalentData> Slots { get; }
        internal int MainTree { get; }
        internal int SecondTree { get; }

        public static bool Has(string classId) => Layouts.ContainsKey(classId);

        public ClassTalents(Balance balance, string classId)
        {
            if (!Layouts.TryGetValue(classId, out var layout)) throw new KeyNotFoundException($"The talents of '{classId}' are not ready yet.");
            ClassId = classId;
            Trees = layout.Trees;
            MainTree = layout.Main;
            SecondTree = layout.Second;
            Slots = layout.Trees.SelectMany(tree => balance.Talents.Where(t => t.ClassId == classId && t.Tree == tree)
                .OrderBy(t => t.Row).ThenBy(t => t.Column)).ToArray();
            if (Slots.Count != layout.Trees.Length * TalentsPerTree)
                throw new InvalidOperationException($"'{classId}' has {Slots.Count} talents in balance.json.");
            for (int i = 0; i < Slots.Count; i++) slotOf.Add(Slots[i].Id, i);
        }

        /// <summary>-1 if this class has no such talent.</summary>
        public int SlotOf(string talentId) => slotOf.TryGetValue(talentId, out int slot) ? slot : -1;
        public int TreeOf(int slot) => slot / TalentsPerTree;
    }

    /// <summary>Points a player put in the talents of a class. Adding and removing never leave it invalid.</summary>
    public sealed class TalentBuild
    {
        public const int MaxPoints = 50;
        private const string CodeVersion = "WB1";

        // A 5, B 5, C 3, D 2, E 3 and F 1: the 19 points of the second tree.
        private static readonly int[] SecondTreeStart = { 5, 5, 3, 2, 3, 1, 0, 0, 0, 0, 0 };

        private readonly int[] ranks;

        public ClassTalents Talents { get; }
        public string ClassId => Talents.ClassId;
        public int Points => ranks.Sum();
        public int PointsLeft => MaxPoints - Points;

        public TalentBuild(ClassTalents talents)
        {
            Talents = talents;
            ranks = new int[talents.Slots.Count];
        }

        /// <summary>The one a new player starts with.</summary>
        public static TalentBuild Default(ClassTalents talents)
        {
            var build = new TalentBuild(talents);
            for (int i = 0; i < ClassTalents.TalentsPerTree; i++)
            {
                int main = talents.MainTree * ClassTalents.TalentsPerTree + i;
                build.ranks[main] = talents.Slots[main].MaxRank;
                build.ranks[talents.SecondTree * ClassTalents.TalentsPerTree + i] = SecondTreeStart[i];
            }
            return build;
        }

        /// <summary>Points in a talent of this class. An unknown one is an error in the code.</summary>
        public int Rank(string talentId)
        {
            int slot = Talents.SlotOf(talentId);
            return slot >= 0 ? ranks[slot] : throw new KeyNotFoundException($"'{ClassId}' has no talent '{talentId}'.");
        }

        public int Rank(int slot) => ranks[slot];

        /// <summary>Without checking the rules, to try a talent alone.</summary>
        internal TalentBuild With(string talentId, int rank)
        {
            ranks[Talents.SlotOf(talentId)] = rank;
            return this;
        }

        public int PointsIn(int tree) => PointsBefore(tree, int.MaxValue);

        public bool CanAdd(int slot) => IsValidWith(slot, 1);
        public bool CanRemove(int slot) => IsValidWith(slot, -1);

        public bool Add(int slot) => Change(slot, 1);
        public bool Remove(int slot) => Change(slot, -1);

        /// <summary>Why it breaks the rules, or null if it is valid. In Spanish, to show it.</summary>
        public string Problem()
        {
            if (Points > MaxPoints) return $"Usa {Points} puntos y el máximo es {MaxPoints}.";
            for (int i = 0; i < ranks.Length; i++)
            {
                if (ranks[i] == 0) continue;
                TalentData talent = Talents.Slots[i];
                if (ranks[i] < 0 || ranks[i] > talent.MaxRank) return $"{talent.Name} llega hasta {talent.MaxRank}.";
                if (PointsBefore(Talents.TreeOf(i), talent.Row) < talent.PointsBefore)
                    return $"{talent.Name} pide {talent.PointsBefore} puntos en las filas anteriores de {talent.Tree}.";
                if (talent.Requires.Length == 0) continue;
                int required = Talents.SlotOf(talent.Requires);
                if (ranks[required] < Talents.Slots[required].MaxRank) return $"{talent.Name} pide {Talents.Slots[required].Name} al máximo.";
            }
            return null;
        }

        /// <summary>Text to share it: WB1-class-33 digits.</summary>
        public string Code => $"{CodeVersion}-{ClassId}-{string.Concat(ranks)}";

        /// <param name="build">Null if the code is not valid.</param>
        /// <param name="problem">Why, in Spanish, or null.</param>
        public static bool TryParse(Balance balance, string code, out TalentBuild build, out string problem)
        {
            build = null;
            string[] parts = (code ?? "").Trim().Split('-');
            if (parts.Length != 3 || parts[0] != CodeVersion)
            {
                problem = "Eso no es un código de talentos.";
                return false;
            }
            if (!ClassTalents.Has(parts[1]))
            {
                problem = "El código es de una clase que no está en el juego.";
                return false;
            }
            var parsed = new TalentBuild(new ClassTalents(balance, parts[1]));
            if (parts[2].Length != parsed.ranks.Length || parts[2].Any(c => c < '0' || c > '9'))
            {
                problem = "El código está incompleto.";
                return false;
            }
            for (int i = 0; i < parsed.ranks.Length; i++) parsed.ranks[i] = parts[2][i] - '0';
            problem = parsed.Problem();
            if (problem != null) return false;
            build = parsed;
            return true;
        }

        private int PointsBefore(int tree, int row)
        {
            int total = 0, first = tree * ClassTalents.TalentsPerTree;
            for (int i = first; i < first + ClassTalents.TalentsPerTree; i++)
                if (Talents.Slots[i].Row < row) total += ranks[i];
            return total;
        }

        private bool Change(int slot, int amount)
        {
            if (!IsValidWith(slot, amount)) return false;
            ranks[slot] += amount;
            return true;
        }

        private bool IsValidWith(int slot, int amount)
        {
            if (ranks[slot] + amount < 0) return false;
            ranks[slot] += amount;
            bool valid = Problem() == null;
            ranks[slot] -= amount;
            return valid;
        }
    }
}
