using System;
using System.Collections.Generic;

namespace FourPillars.Core
{
    // Mirror of balance.json. Field names are the ones in the file, so they stay in Spanish.
    // Game code reads Balance instead of these.

    [Serializable] public sealed class ValueEntry { public string clave; public float valor; public string unidad; }

    [Serializable]
    public sealed class ClassEntry
    {
        public string clave, nombre, recurso;
        public List<ValueEntry> valores;
    }

    [Serializable]
    public sealed class AbilityEntry
    {
        public string clave, nombre, descripcion, clase, rama, tipo;
        public List<ValueEntry> valores;
    }

    [Serializable]
    public sealed class TalentEntry
    {
        public string clave, nombre, descripcion, clase, rama, requiere, habilidad, campo, modo;
        public int fila, columna;
        public List<ValueEntry> valores;
    }

    [Serializable]
    public sealed class BalanceFile
    {
        public int formato, version;
        public List<ValueEntry> general;
        public List<ClassEntry> clases;
        public List<AbilityEntry> habilidades;
        public List<TalentEntry> talentos;
    }
}
