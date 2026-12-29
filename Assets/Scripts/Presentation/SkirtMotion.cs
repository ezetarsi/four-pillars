using System.Collections.Generic;
using UnityEngine;

namespace FourPillars.Presentation
{
    /// <summary>Moves the skirt of an outfit with the legs. Its bones go around the hips, from one side of the opening to the other.</summary>
    // After the animation and after the character turns its torso and its legs.
    [DefaultExecutionOrder(200)]
    public sealed class SkirtMotion : DrapeMotion
    {
        [Tooltip("Thickness of the legs in meters, with the clothes: hip, knee, ankle and toes.")]
        [SerializeField] private float hipRadius = 0.095f, kneeRadius = 0.1f, ankleRadius = 0.056f, toesRadius = 0.045f;
        [Tooltip("For a skirt that ends above the knees. A foot raised behind does not lift it.")]
        [SerializeField] private bool onlyThighs;

        private const float ThighStart = 0.2f;
        private const int LegSamples = 7, FootSamples = 4;

        protected override string Prefix => "Skirt";

        protected override string Anchor => "Hips";

        protected override IEnumerable<Stretch> Body()
        {
            foreach (string side in new[] { "Left", "Right" })
            {
                yield return new Stretch(side + "UpperLeg", side + "LowerLeg", hipRadius, kneeRadius, LegSamples, ThighStart);
                if (onlyThighs) continue;
                yield return new Stretch(side + "LowerLeg", side + "Foot", kneeRadius, ankleRadius, LegSamples);
                yield return new Stretch(side + "Foot", side + "Toes", ankleRadius, toesRadius, FootSamples);
            }
        }
    }
}
