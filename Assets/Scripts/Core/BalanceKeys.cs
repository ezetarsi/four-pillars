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

        // Abilities. The amount is the flat value plus the "_poder" one times Power.
        public const string Damage = "dano";
        public const string Healing = "curacion";
        public const string Absorb = "absorcion";
        public const string PowerSuffix = "_poder";
    }
}
