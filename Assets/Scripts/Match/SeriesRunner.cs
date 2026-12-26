using UnityEngine;

namespace FourPillars.Match
{
    /// <summary>Plays the series in the scene: puts everyone in place and opens the gates. Runs after the fight of each step.</summary>
    [RequireComponent(typeof(PracticeSetup)), DefaultExecutionOrder(10)]
    public sealed class SeriesRunner : MonoBehaviour
    {
        [Tooltip("Closed during the preparation.")]
        [SerializeField] private GameObject gates;

        private PracticeSetup match;

        /// <summary>Null until the arena is ready.</summary>
        public Series Series { get; private set; }

        private void Awake()
        {
            match = GetComponent<PracticeSetup>();
            // The paths are built before the gates close, so they do not count as walls.
            gates.SetActive(false);
            match.PlayerSpawned += Begin;
        }

        private void Begin(PlayerController player)
        {
            Series = new Series(match.World, new SeriesRules(GameBalance.Current));
            Series.Changed += OnChanged;
            OnChanged(Series.Phase);
        }

        private void OnChanged(SeriesPhase phase)
        {
            gates.SetActive(phase == SeriesPhase.Preparation);
            if (phase == SeriesPhase.Preparation) match.PlaceFighters(Series.SidesSwapped);
        }

        private void FixedUpdate() => Series?.Tick(Time.fixedDeltaTime);
    }
}
