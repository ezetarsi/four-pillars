using System;
using System.Linq;
using FourPillars.Combat;
using FourPillars.Core;
using UnityEngine;

namespace FourPillars.Match
{
    public enum SeriesPhase { Preparation, Combat, RoundEnd, Adjust, Finished }

    /// <summary>What the host chooses for a series.</summary>
    public sealed class SeriesRules
    {
        /// <summary>1 for a single round, 2 for the best of 3 and 3 for the best of 5.</summary>
        public int WinsNeeded = 2;
        public string Mode = "1v1";
        public bool Tide = true;
        public float Preparation, Round;
        public float RoundEnd = 5f, Adjust = 25f;

        public SeriesRules(Balance balance)
        {
            Preparation = balance.General.Get(BalanceKeys.PreparationTime);
            Round = balance.General.Get(BalanceKeys.RoundTime);
        }
    }

    /// <summary>Rounds of a match between teams 1 and 2: who won each one and what comes next. It knows nothing about scenes.</summary>
    public sealed class Series
    {
        /// <summary>Last seconds of the preparation, with the big countdown.</summary>
        public const float Countdown = 5f;

        private readonly CombatWorld world;
        private readonly int[] wins = new int[3];

        public SeriesRules Rules { get; }
        public SeriesPhase Phase { get; private set; }
        /// <summary>Of the current phase. Zero once finished.</summary>
        public float TimeLeft { get; private set; }
        /// <summary>From 1. A round that is played again keeps its number.</summary>
        public int Round => wins[1] + wins[2] + (Phase == SeriesPhase.Preparation || Phase == SeriesPhase.Combat || LastWinner == 0 ? 1 : 0);
        /// <summary>Team that won the last round, or 0 if it has to be played again.</summary>
        public int LastWinner { get; private set; }
        /// <summary>Teams change sides on every round.</summary>
        public bool SidesSwapped { get; private set; }

        public event Action<SeriesPhase> Changed;

        public Series(CombatWorld world, SeriesRules rules)
        {
            this.world = world;
            Rules = rules;
            Enter(SeriesPhase.Preparation, rules.Preparation);
        }

        public int WinsOf(int team) => wins[team];

        /// <summary>Call after each tick of the fight.</summary>
        public void Tick(float seconds)
        {
            if (Phase == SeriesPhase.Finished) return;
            TimeLeft = Mathf.Max(0f, TimeLeft - seconds);
            if (Phase == SeriesPhase.Combat) TickCombat();
            else if (TimeLeft <= 0f) Next();
        }

        /// <summary>Copies the state of the one on the server, for the PC that only shows it.</summary>
        public void Show(SeriesPhase phase, float timeLeft, int wins1, int wins2, int lastWinner, bool sidesSwapped)
        {
            bool changed = phase != Phase;
            Phase = phase;
            TimeLeft = timeLeft;
            wins[1] = wins1;
            wins[2] = wins2;
            LastWinner = lastWinner;
            SidesSwapped = sidesSwapped;
            if (changed) Changed?.Invoke(phase);
        }

        /// <summary>Everyone is ready: no need to wait for the whole time.</summary>
        public void Ready()
        {
            if (Phase == SeriesPhase.Preparation) TimeLeft = Mathf.Min(TimeLeft, Countdown);
            else if (Phase == SeriesPhase.Adjust) Next();
        }

        private void TickCombat()
        {
            if (Rules.Tide) world.Tide = world.Math.Tide(Rules.Mode, Rules.Round - TimeLeft);
            bool alive1 = IsAlive(1), alive2 = IsAlive(2);
            if (alive1 && alive2 && TimeLeft > 0f) return;

            // Both dead, or the same health when the time is over: played again.
            float difference = HealthOf(1) - HealthOf(2);
            LastWinner = alive1 != alive2 ? (alive1 ? 1 : 2) : !alive1 || difference == 0f ? 0 : difference > 0f ? 1 : 2;
            if (LastWinner != 0) wins[LastWinner]++;
            Enter(SeriesPhase.RoundEnd, Rules.RoundEnd);
        }

        private void Next()
        {
            if (Phase == SeriesPhase.Preparation) Enter(SeriesPhase.Combat, Rules.Round);
            else if (Phase == SeriesPhase.RoundEnd && LastWinner != 0 && wins[LastWinner] >= Rules.WinsNeeded) Enter(SeriesPhase.Finished, 0f);
            else if (Phase == SeriesPhase.RoundEnd && LastWinner != 0) Enter(SeriesPhase.Adjust, Rules.Adjust);
            else
            {
                SidesSwapped = !SidesSwapped;
                Enter(SeriesPhase.Preparation, Rules.Preparation);
            }
        }

        private void Enter(SeriesPhase phase, float seconds)
        {
            Phase = phase;
            TimeLeft = seconds;
            world.SetTruce(phase != SeriesPhase.Combat);
            if (phase == SeriesPhase.Preparation) world.Restart();
            Changed?.Invoke(phase);
        }

        private bool IsAlive(int team) => world.Units.Any(u => u.Team == team && u.Owner == null && !u.IsDead);

        /// <summary>Sum of the health fractions of its players.</summary>
        private float HealthOf(int team) => world.Units.Where(u => u.Team == team && u.Owner == null).Sum(u => u.Health / u.MaxHealth);
    }
}
