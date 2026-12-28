using System.Linq;
using FourPillars.Combat;
using FourPillars.Core;
using FourPillars.Match;
using UnityEngine.InputSystem;

namespace FourPillars.UI
{
    /// <summary>Words the player reads.</summary>
    public static class HudText
    {
        /// <summary>Why an ability did not start, or null when there is nothing to say.</summary>
        public static string Of(CastResult result)
        {
            switch (result)
            {
                case CastResult.Controlled: return "No podés actuar";
                case CastResult.Rooted: return "No podés moverte";
                case CastResult.Silenced: return "Estás silenciado";
                case CastResult.Disarmed: return "Estás desarmado";
                case CastResult.SchoolLocked: return "Escuela bloqueada";
                case CastResult.Busy: return "Ya estás lanzando";
                case CastResult.OnCooldown: return "Todavía no está lista";
                case CastResult.NotEnoughResource: return "Te falta recurso";
                case CastResult.NoTarget: return "Elegí un objetivo";
                case CastResult.OutOfRange: return "Fuera de alcance";
                case CastResult.NotInFront: return "Tenés que mirar al objetivo";
                case CastResult.NoLineOfSight: return "No lo ves desde acá";
                case CastResult.Moving: return "No se puede en movimiento";
                case CastResult.NotAllowed: return "Ahora no se puede";
                default: return null;
            }
        }

        public static string Of(ControlCategory category)
        {
            switch (category)
            {
                case ControlCategory.Stun: return "Aturdido";
                case ControlCategory.Incapacitate: return "Incapacitado";
                case ControlCategory.Disorient: return "Desorientado";
                case ControlCategory.Root: return "Enraizado";
                case ControlCategory.Silence: return "Silenciado";
                default: return "Desarmado";
            }
        }

        /// <summary>Name of an ability or effect from its key.</summary>
        public static string NameOf(CombatUnit source, string id)
        {
            id = Effect.KeyOf(id);
            if (id == CombatRules.BreakFreeId) return "Romper Cadenas";
            AbilityData data = GameBalance.Current.Abilities.FirstOrDefault(a => a.Id == id && a.ClassId == source.Class.Id);
            if (data != null) return data.Name;
            TalentData talent = GameBalance.Current.Talents.FirstOrDefault(t => t.Id == id && t.ClassId == source.Class.Id);
            return talent != null ? talent.Name : id;
        }

        /// <summary>Stands for the icon until the real ones are in the project.</summary>
        public static string Initials(string name) =>
            string.Concat(name.Split(' ', ':').Where(word => word.Length > 2).Take(2).Select(word => char.ToUpper(word.Trim('¡')[0])));

        /// <summary>Name of the key of an action in the keyboard of this PC.</summary>
        public static string KeyOf(InputAction action) => action.GetBindingDisplayString(0, InputBinding.DisplayStringOptions.DontIncludeInteractions).Replace("Space", "Espacio");

        public static string Seconds(float seconds) =>
            float.IsInfinity(seconds) ? "" : seconds < 3f ? seconds.ToString("0.0") : UnityEngine.Mathf.CeilToInt(seconds).ToString();
    }
}
