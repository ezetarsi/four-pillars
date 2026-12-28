using UnityEngine;

namespace FourPillars.Match
{
    /// <summary>
    /// Where a body that another PC moves was, a moment ago. The network brings its places at uneven times;
    /// each one comes with the time it was true over there, so between two of them it goes at the pace it really had.
    /// </summary>
    public sealed class MotionTrack
    {
        private struct Sample
        {
            public float Time;
            public Vector3 Position, Forward;
        }

        // Enough to go on with one lost message.
        private const float IntervalsBehind = 2.5f, MinDelay = 0.05f, MaxDelay = 0.15f;
        private const float ClockSharpness = 0.05f, ClockReset = 0.3f, IntervalSharpness = 0.1f;
        // How much faster or slower than real it may go to catch up. Nobody notices this much.
        private const float MaxDrift = 0.08f;
        // If nothing comes, how long it keeps going the same way.
        private const float MaxGuess = 0.06f;

        private readonly Sample[] samples = new Sample[16];
        private readonly float jumpDistance;
        private int count;
        private float clock, shift, lastNow, interval = 0.03f;
        private bool hasClock, hasShift;

        /// <param name="jumpDistance">Two places farther than this are not a walk: it appears in the second.</param>
        public MotionTrack(float jumpDistance) => this.jumpDistance = jumpDistance;

        public float LastTime { get; private set; } = float.MinValue;

        /// <summary>It was put somewhere else: what came before does not count.</summary>
        public void Clear() => count = 0;

        /// <param name="time">Of the other PC.</param>
        /// <param name="now">Of this one.</param>
        public void Add(float time, float now, Vector3 position, Vector3 forward)
        {
            if (time <= LastTime) return;
            if (count > 0) interval = Mathf.Lerp(interval, Mathf.Min(time - LastTime, MaxDelay), IntervalSharpness);
            LastTime = time;
            float ahead = time - now;
            clock = hasClock && Mathf.Abs(ahead - clock) < ClockReset ? Mathf.Lerp(clock, ahead, ClockSharpness) : ahead;
            hasClock = true;

            if (count == samples.Length) System.Array.Copy(samples, 1, samples, 0, --count);
            samples[count++] = new Sample { Time = time, Position = position, Forward = forward };
        }

        /// <returns>False if it does not know any place.</returns>
        public bool TryGet(float now, out Vector3 position, out Vector3 forward)
        {
            position = forward = default;
            if (count == 0) return false;
            float wanted = clock - Mathf.Clamp(interval * IntervalsBehind, MinDelay, MaxDelay);
            bool near = hasShift && Mathf.Abs(wanted - shift) < ClockReset;
            shift = near ? Mathf.MoveTowards(shift, wanted, (now - lastNow) * MaxDrift) : wanted;
            hasShift = true;
            lastNow = now;
            float time = now + shift;
            int next = 0;
            while (next < count && samples[next].Time <= time) next++;
            if (next == 0 || count == 1)
            {
                position = samples[0].Position;
                forward = samples[0].Forward;
                return true;
            }

            bool guess = next == count;
            Sample from = samples[guess ? count - 2 : next - 1], to = samples[guess ? count - 1 : next];
            if (guess) time = Mathf.Min(time, to.Time + MaxGuess);
            float part = (time - from.Time) / (to.Time - from.Time);
            bool jumps = Vector3.Distance(from.Position, to.Position) > jumpDistance;
            position = jumps ? (guess ? to.Position : from.Position) : Vector3.LerpUnclamped(from.Position, to.Position, part);
            forward = Vector3.Slerp(from.Forward, to.Forward, part);
            return true;
        }
    }
}
