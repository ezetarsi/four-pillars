using System;
using FourPillars.Combat;
using FourPillars.Core;
using UnityEngine;

namespace FourPillars.Match
{
    /// <summary>
    /// A match against someone on another PC, as the rest of the game sees it. The host runs the fight and is team 1.
    /// The guest is team 2: it moves its own body, asks the host for everything else and shows what it answers.
    /// </summary>
    public abstract class OnlineMatch : MonoBehaviour
    {
        /// <summary>Null when playing against the machine.</summary>
        public static OnlineMatch Current { get; protected set; }

        public abstract bool IsGuest { get; }
        public string HostClass { get; protected set; }
        public string GuestClass { get; protected set; }
        /// <summary>The other PC already has the arena. The guest never waits.</summary>
        public abstract bool IsRivalLoaded { get; }

        /// <summary>Who asked to start already, or to play again after the last round.</summary>
        public bool IsReady { get; protected set; }
        public bool IsRivalReady { get; protected set; }

        /// <summary>The host did not accept something this PC thought was possible.</summary>
        public event Action<AbilityDefinition, CastResult> Refused;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Current = null;

        /// <summary>The fighters are in the arena.</summary>
        public abstract void Begin(PracticeSetup setup);

        // Only the guest calls these three: the host uses its own world.
        public abstract CastResult Use(AbilityDefinition ability, CombatUnit target, Vector3 point);
        public abstract void BreakFree();
        public abstract void CancelCast();

        public abstract void Ready();
        public abstract void BuildChanged(TalentBuild build);
        /// <param name="swapClass">With the other class. Each player chooses its own.</param>
        public abstract void PlayAgain(bool swapClass);

        /// <summary>Closes the connection. Whoever calls it opens the next scene.</summary>
        public abstract void Leave();

        protected void Refuse(AbilityDefinition ability, CastResult result) => Refused?.Invoke(ability, result);
    }
}
