namespace FourPillars.Core
{
    /// <summary>Keys of balance.json that the code uses.</summary>
    public static class BalanceKeys
    {
        // General
        public const string GlobalCooldown = "enfriamiento_global";
        public const string GlobalCooldownMinimum = "enfriamiento_global_minimo";
        public const string CritMultiplier = "multiplicador_critico";
        public const string MaxMitigation = "reduccion_maxima_armadura";
        public const string MinimumSpeed = "velocidad_minima";
        public const string SecondControl = "control_segunda_vez";
        public const string ThirdControl = "control_tercera_vez";
        public const string ControlReset = "control_reinicio";
        public const string MeleeRange = "alcance_cuerpo_a_cuerpo";
        public const string RunSpeed = "velocidad_correr";
        public const string BackSpeed = "velocidad_atras";
        public const string JumpHeight = "altura_salto";
        public const string QueueWindow = "ventana_encolado";
        public const string PreparationTime = "arena_preparacion";
        public const string RoundTime = "arena_duracion";
        public const string TideStart = "arena_menos_curacion_inicio";
        public const string TideRate = "arena_menos_curacion";

        // Classes
        public const string Health = "vida";
        public const string Power = "poder";
        public const string Armor = "armadura";
        public const string Resistance = "resistencia";
        public const string CritChance = "probabilidad_critico";
        public const string Haste = "celeridad";
        public const string AttackDamage = "dano_ataque";
        public const string AttackInterval = "velocidad_ataque";
        public const string AttackRange = "alcance_ataque";
        public const string MoveSpeed = "velocidad_movimiento";
        public const string MaxResource = "recurso_maximo";
        public const string ResourceRegen = "regeneracion_recurso";

        // Abilities. The amount is the flat value plus the "_poder" one times Power.
        public const string Damage = "dano";
        public const string Healing = "curacion";
        public const string Absorb = "absorcion";
        public const string PowerSuffix = "_poder";
        public const string Cost = "costo";
        public const string Range = "alcance";
        public const string Radius = "radio";
        public const string CastTime = "lanzamiento";
        public const string Cooldown = "enfriamiento";
        public const string Duration = "duracion";
        public const string Interval = "intervalo";

        // Talents
        public const string PerRank = "cantidad";
        public const string Ranks = "rangos";
        public const string PointsBefore = "puntos_previos";
        public const string ModeAdd = "suma";
        public const string ModePercent = "porcentaje";
    }
}
