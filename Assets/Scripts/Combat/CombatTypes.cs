namespace FourPillars.Combat
{
    /// <summary>None is for abilities that are not an attack or a spell: nothing locks or silences them.</summary>
    public enum School { None, Physical, Fire, Frost, Arcane, Nature, Shadow, Light, Time, Sound }

    public enum DispelType { Physical, Bleed, Magic, Poison, Curse }

    public enum TargetKind { Self, Enemy, Ground }

    /// <summary>Why an ability did not start. Queued means it will start by itself in a moment.</summary>
    public enum CastResult
    {
        Started, Queued,
        Dead, Controlled, Rooted, Silenced, Disarmed, SchoolLocked,
        Busy, GlobalCooldown, OnCooldown, NotEnoughResource,
        NoTarget, OutOfRange, NotInFront, NoLineOfSight, Moving, NotAllowed
    }

    public enum CombatEventType
    {
        CastStarted, CastFinished, CastCancelled, Interrupted, ChannelPulse,
        Damage, Absorbed, Healing, Immune, EffectApplied, EffectRemoved, Died
    }

    /// <summary>Something that happened, for the HUD, effects, sound and network.</summary>
    public readonly struct CombatEvent
    {
        public readonly CombatEventType Type;
        public readonly double Time;
        public readonly CombatUnit Source, Target;
        /// <summary>Key of the ability or effect.</summary>
        public readonly string Id;
        public readonly float Amount;
        public readonly bool Critical;
        /// <summary>From an effect over time.</summary>
        public readonly bool Periodic;

        public CombatEvent(CombatEventType type, double time, CombatUnit source, CombatUnit target, string id, float amount = 0f, bool critical = false, bool periodic = false)
        {
            Type = type;
            Time = time;
            Source = source;
            Target = target;
            Id = id;
            Amount = amount;
            Critical = critical;
            Periodic = periodic;
        }
    }

    /// <summary>Rules of the design manual that balance.json does not carry yet.</summary>
    public static class CombatRules
    {
        public const float FrontConeDegrees = 120f;
        public const float BackConeDegrees = 120f;
        /// <summary>Closer than this, any side is the front.</summary>
        public const float SamePlaceDistance = 0.5f;
        public const float ChestHeight = 1.2f;
        public const float DisorientBreakDamage = 0.08f;
        public const float RootBreakDamage = 0.15f;
        public const float StealthSightDistance = 5f;
        public const float StealthSpeed = 0.7f;
        /// <summary>Seconds without fighting to be out of combat. The manual does not say how many.</summary>
        public const float LeaveCombatSeconds = 5f;
        public const int MaxComboPoints = 5;
        /// <summary>Part of the owner's health.</summary>
        public const float SummonHealth = 0.3f;
        public const float BreakFreeCooldown = 90f;
        public const float BreakFreeImmunity = 1f;
        /// <summary>Seconds between ticks of an effect that does not define its own.</summary>
        public const float DefaultTickInterval = 1f;
        public const float PullStopDistance = 1.5f;
        public const string AutoAttackId = "autoataque";
        public const string BreakFreeId = "romper-cadenas";
    }
}
