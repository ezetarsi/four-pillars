using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using FourPillars.Combat;
using FourPillars.Core;
using UnityEngine;

namespace FourPillars.UI
{
    /// <summary>What the description of an ability says, with the numbers it has now for that unit.</summary>
    public static class AbilityText
    {
        // The game is in Spanish, wherever the PC is.
        private static readonly NumberFormatInfo Numbers = new NumberFormatInfo { NumberDecimalSeparator = ",", NumberGroupSeparator = "", NegativeSign = "-" };

        /// <summary>The short facts, in pairs of left and right. Any of them can be empty.</summary>
        public static IEnumerable<(string Left, string Right)> Facts(CombatWorld world, CombatUnit unit, AbilityDefinition ability)
        {
            float cost = unit.Number(ability, BalanceKeys.Cost), range = unit.RangeOf(ability), cooldown = unit.Number(ability, BalanceKeys.Cooldown);
            float castTime = CombatMath.WithHaste(unit.Number(ability, BalanceKeys.CastTime), unit.Haste), radius = unit.Number(ability, BalanceKeys.Radius);
            float duration = unit.Number(ability, BalanceKeys.Duration);
            string price = cost > 0f ? $"{Number(cost)} de {unit.Class.Resource}" : "";
            if (ability.PerComboPoint) price += price.Length > 0 ? " y tus Marcas" : "Tus Marcas";
            yield return (price, ability.Target == TargetKind.Self ? "" : range <= world.MeleeRange ? "Cuerpo a cuerpo" : $"{Number(range)} m de alcance");
            string speed = ability.Channeled ? $"Se canaliza {Number(duration)} s" : castTime > 0f ? $"{Number(castTime)} s de lanzamiento" : "Instantánea";
            yield return (speed, cooldown > 0f ? $"{Number(cooldown)} s de enfriamiento" : "");
            yield return (duration > 0f && !ability.Channeled ? $"Dura {Number(duration)} s" : "", radius > 0f ? $"{Number(radius)} m de radio" : "");
            if (ability.OffGlobalCooldown) yield return ("No usa el enfriamiento global", "");
        }

        /// <summary>The text of the balance, without what the facts already say.</summary>
        public static string Description(AbilityDefinition ability)
        {
            string text = Regex.Replace(ability.Data.Description, @"\s*(Instantánea|Fuera de GCD)\.", "");
            text = Regex.Replace(text, @"(\d)\.(\d)", "$1,$2").Replace("CD", "enfriamiento").Trim();
            // A number and its unit stay on the same line.
            return Regex.Replace(text, @"(\d) (s|m|%|×)(?!\w)", "$1\u00A0$2");
        }

        /// <summary>How its damage or healing comes out, step by step. Empty if it does neither.</summary>
        /// <param name="target">Null for none.</param>
        public static IEnumerable<string> Formula(CombatWorld world, CombatUnit unit, AbilityDefinition ability, CombatUnit target)
        {
            if (ability.HealthHealed > 0f)
                yield return $"Curación: {Percent(ability.HealthHealed)} × {Whole(unit.MaxHealth)} de Vida = {Good(unit.MaxHealth * ability.HealthHealed)}";
            if (!world.TryForecast(unit, ability, target, out DamageForecast damage)) yield break;

            string sum = $"{Number(damage.Coefficient)} × {Whole(damage.Power)} de Poder";
            if (damage.Flat > 0f) sum = damage.Coefficient > 0f ? $"{Whole(damage.Flat)} + {sum}" : Whole(damage.Flat);
            float rate = damage.Base / (damage.Flat + damage.Coefficient * damage.Power);
            if (!Mathf.Approximately(rate, 1f)) sum += $" × {Number(rate)} por durar más";
            yield return $"Daño{(ability.PerComboPoint ? " por Marca" : "")}: {sum} = {Good(damage.Base)}";

            int points = !ability.PerComboPoint ? 1 : unit.ComboPoints > 0 ? unit.ComboPoints : CombatRules.MaxComboPoints;
            if (ability.PerComboPoint) yield return $"Con {points} {(points == 1 ? "Marca" : "Marcas")}: {Good(damage.Base * points)}";
            if (Mathf.Abs(damage.Boosted - damage.Base) > 0.5f)
                yield return $"Con tus bonos de ahora ({Signed(damage.Boosted / damage.Base - 1f)}): {Good(damage.Boosted * points)}";
            if (damage.HasTarget)
            {
                string defense = ability.School == School.None || ability.School == School.Physical ? "Armadura" : "Resistencia";
                string stops = damage.Mitigation > 0f ? $" ({defense}: -{Percent(damage.Mitigation)})" : "";
                yield return $"A {target.Name}{stops}: {Good(damage.Done * points)}";
            }
            int parts = Parts(unit, ability);
            if (parts > 1) yield return $"Repartido en {parts} golpes de {Good(damage.Done * points / parts)}";
            yield return $"Crítico ({Percent(damage.CritChance)} de probabilidad): × {Number(damage.CritMultiplier)} = {Good(damage.Critical * points / parts)}{(parts > 1 ? " cada golpe" : "")}";
        }

        /// <summary>Hits in which the damage comes.</summary>
        private static int Parts(CombatUnit unit, AbilityDefinition ability)
        {
            if (!ability.Channeled && ability.OverTime == null) return 1;
            float interval = unit.Number(ability, BalanceKeys.Interval);
            return Mathf.Max(1, Mathf.RoundToInt(unit.Number(ability, BalanceKeys.Duration) / (interval > 0f ? interval : CombatRules.DefaultTickInterval)));
        }

        private static string Number(float value) => value.ToString("0.##", Numbers);
        private static string Whole(float value) => Mathf.RoundToInt(value).ToString(Numbers);
        private static string Percent(float fraction) => (fraction * 100f).ToString("0.#", Numbers) + " %";
        private static string Signed(float fraction) => (fraction > 0f ? "+" : "") + Percent(fraction);
        private static string Good(float value) => $"<color=#F7C948>{Whole(value)}</color>";
    }
}
