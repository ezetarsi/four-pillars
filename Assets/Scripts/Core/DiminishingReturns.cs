using System;

namespace FourPillars.Core
{
    public enum ControlCategory { Stun, Incapacitate, Disorient, Root, Silence, Disarm }

    /// <summary>
    /// Diminishing returns of one unit. Each category counts on its own: full, second, third, then immune,
    /// until enough time passes after its last effect ended.
    /// </summary>
    public sealed class DiminishingReturns
    {
        private struct Counter { public int Applied; public double EndsAt; }

        private readonly Counter[] counters = new Counter[Enum.GetValues(typeof(ControlCategory)).Length];
        private readonly float second, third, reset;

        public DiminishingReturns(Balance balance)
        {
            second = balance.General.GetFraction(BalanceKeys.SecondControl);
            third = balance.General.GetFraction(BalanceKeys.ThirdControl);
            reset = balance.General.Get(BalanceKeys.ControlReset);
        }

        /// <summary>Part of the duration the next control of this category would last. Zero is immune.</summary>
        public float NextFactor(ControlCategory category, double now)
        {
            Counter counter = counters[(int)category];
            if (counter.Applied == 0 || now >= counter.EndsAt + reset) return 1f;
            return counter.Applied == 1 ? second : counter.Applied == 2 ? third : 0f;
        }

        /// <summary>Counts a control and returns how long it lasts. Zero when immune, which does not count.</summary>
        public float Apply(ControlCategory category, float duration, double now)
        {
            float factor = NextFactor(category, now);
            if (factor <= 0f) return 0f;

            ref Counter counter = ref counters[(int)category];
            bool fresh = counter.Applied == 0 || now >= counter.EndsAt + reset;
            float result = duration * factor;
            counter.EndsAt = fresh ? now + result : Math.Max(counter.EndsAt, now + result);
            counter.Applied = fresh ? 1 : counter.Applied + 1;
            return result;
        }

        /// <summary>Call when no control of this category is left before its time, so the reset counts from now.</summary>
        public void EndedEarly(ControlCategory category, double now)
        {
            ref Counter counter = ref counters[(int)category];
            if (now < counter.EndsAt) counter.EndsAt = now;
        }

        public void Clear() => Array.Clear(counters, 0, counters.Length);
    }
}
