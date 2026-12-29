using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace FourPillars.Core
{
    /// <summary>Numbers of one entry, by key. A key that is not there is undefined, never zero.</summary>
    public sealed class Values
    {
        private readonly string owner;
        private readonly Dictionary<string, float> byKey = new Dictionary<string, float>();

        internal Values(string owner, List<ValueEntry> entries)
        {
            this.owner = owner;
            if (entries == null) return;
            foreach (ValueEntry entry in entries) byKey.Add(entry.clave, entry.valor);
        }

        public bool Has(string key) => byKey.ContainsKey(key);
        public bool TryGet(string key, out float value) => byKey.TryGetValue(key, out value);

        /// <summary>Throws when undefined, so a missing number is noticed instead of playing as zero.</summary>
        public float Get(string key) => byKey.TryGetValue(key, out float value)
            ? value
            : throw new KeyNotFoundException($"balance.json: '{owner}' has no '{key}'.");

        /// <summary>A percentage as a fraction: 23.1 is 0.231.</summary>
        public float GetFraction(string key) => Get(key) / 100f;
    }

    internal static class Texts
    {
        /// <summary>Without the notes for whoever draws the icon or loads the numbers.</summary>
        public static string ForPlayers(string text)
        {
            text ??= "";
            int note = text.IndexOf("Ícono:", StringComparison.Ordinal);
            if (note >= 0) text = text.Substring(0, note);
            return Regex.Replace(text, @"\s*\((el valor|la duración) cargad[oa][^)]*\)|\s*(El valor|La duración) cargad[oa][^.]*\.", "").Trim();
        }
    }

    public sealed class ClassData
    {
        public string Id { get; }
        public string Name { get; }
        /// <summary>Name of what its abilities cost.</summary>
        public string Resource { get; }
        public Values Values { get; }

        internal ClassData(ClassEntry entry)
        {
            // The first word: the rest is a note about how it works.
            Resource = (entry.recurso ?? "").Split(' ')[0];
            Id = entry.clave;
            Name = entry.nombre;
            Values = new Values(Id, entry.valores);
        }
    }

    public sealed class AbilityData
    {
        public string Id { get; }
        public string Name { get; }
        public string ClassId { get; }
        /// <summary>Talent tree that unlocks it. Empty for a base ability.</summary>
        public string Tree { get; }
        public Values Values { get; }
        /// <summary>What it does, to show it to the player, with the numbers it has without talents.</summary>
        public string Description { get; }
        public bool IsBase => Tree.Length == 0;

        internal AbilityData(AbilityEntry entry)
        {
            Id = entry.clave;
            Name = entry.nombre;
            ClassId = entry.clase;
            Tree = entry.rama ?? "";
            Description = Texts.ForPlayers(entry.descripcion);
            Values = new Values(ClassId + "/" + Id, entry.valores);
        }
    }

    public sealed class TalentData
    {
        public string Id { get; }
        public string Name { get; }
        public string ClassId { get; }
        public string Tree { get; }
        public int Row { get; }
        public int Column { get; }
        /// <summary>Talent that has to be maxed first, or empty.</summary>
        public string Requires { get; }
        public string AbilityId { get; }
        public string Field { get; }
        public string Mode { get; }
        public Values Values { get; }
        /// <summary>What it does, to show it to the player.</summary>
        public string Description { get; }
        public int MaxRank => (int)Values.Get(BalanceKeys.Ranks);
        /// <summary>Points needed in the rows before it.</summary>
        public int PointsBefore => (int)Values.Get(BalanceKeys.PointsBefore);

        internal TalentData(TalentEntry entry)
        {
            Id = entry.clave;
            Name = entry.nombre;
            ClassId = entry.clase;
            Tree = entry.rama;
            Row = entry.fila;
            Column = entry.columna;
            Requires = entry.requiere ?? "";
            AbilityId = entry.habilidad ?? "";
            Field = entry.campo ?? "";
            Mode = entry.modo ?? "";
            Description = Texts.ForPlayers(entry.descripcion);
            Values = new Values(ClassId + "/" + Id, entry.valores);
        }
    }

    /// <summary>Every number of the game, looked up by key. Ability and talent keys are unique within a class.</summary>
    public sealed class Balance
    {
        public const int SupportedFormat = 1;

        private readonly Dictionary<string, ClassData> classes = new Dictionary<string, ClassData>();
        private readonly Dictionary<(string, string), AbilityData> abilities = new Dictionary<(string, string), AbilityData>();
        private readonly Dictionary<(string, string), TalentData> talents = new Dictionary<(string, string), TalentData>();

        public int Version { get; }
        public Values General { get; }
        public IReadOnlyCollection<ClassData> Classes => classes.Values;
        public IReadOnlyCollection<AbilityData> Abilities => abilities.Values;
        public IReadOnlyCollection<TalentData> Talents => talents.Values;

        public Balance(BalanceFile file)
        {
            if (file == null) throw new ArgumentNullException(nameof(file));
            if (file.formato != SupportedFormat)
                throw new NotSupportedException($"balance.json has format {file.formato}; this build reads {SupportedFormat}.");

            Version = file.version;
            General = new Values("general", file.general);
            foreach (ClassEntry entry in file.clases) classes.Add(entry.clave, new ClassData(entry));
            foreach (AbilityEntry entry in file.habilidades) abilities.Add((entry.clase, entry.clave), new AbilityData(entry));
            foreach (TalentEntry entry in file.talentos) talents.Add((entry.clase, entry.clave), new TalentData(entry));
        }

        public ClassData Class(string id) => classes.TryGetValue(id, out ClassData data)
            ? data : throw new KeyNotFoundException($"balance.json has no class '{id}'.");

        public AbilityData Ability(string classId, string id) => abilities.TryGetValue((classId, id), out AbilityData data)
            ? data : throw new KeyNotFoundException($"balance.json has no ability '{classId}/{id}'.");

        public TalentData Talent(string classId, string id) => talents.TryGetValue((classId, id), out TalentData data)
            ? data : throw new KeyNotFoundException($"balance.json has no talent '{classId}/{id}'.");
    }
}
