using FourPillars.Combat;
using FourPillars.Match;
using UnityEngine;

namespace FourPillars.Presentation
{
    /// <summary>Hides the model of a fighter while the local player cannot see it. Works with any model.</summary>
    [RequireComponent(typeof(Fighter))]
    public sealed class StealthView : MonoBehaviour
    {
        private Fighter fighter;
        private Renderer[] parts;
        private bool visible = true;

        private void Start()
        {
            fighter = GetComponent<Fighter>();
            parts = GetComponentsInChildren<Renderer>();
        }

        private void LateUpdate()
        {
            PlayerController local = PlayerController.Local;
            if (local == null || local.Fighter.Unit == null || fighter.Unit == null) return;
            bool see = CombatWorld.CanSee(local.Fighter.Unit, fighter.Unit);
            if (see == visible) return;
            visible = see;
            foreach (Renderer part in parts) part.enabled = see;
        }
    }
}
