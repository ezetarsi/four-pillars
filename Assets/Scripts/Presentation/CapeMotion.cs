using System.Collections.Generic;
using UnityEngine;

namespace FourPillars.Presentation
{
    /// <summary>Moves what hangs from the shoulders of an outfit, over the back and the thighs. Its bones are Cape01_1, Cape01_2 and so on.</summary>
    // After the animation and after the character turns its torso and its legs.
    [DefaultExecutionOrder(200)]
    public sealed class CapeMotion : DrapeMotion
    {
        [Tooltip("Thickness of the body in meters, with the clothes: hips, waist, top of the thigh and knee.")]
        [SerializeField] private float hipsRadius = 0.14f, waistRadius = 0.13f, thighRadius = 0.13f, kneeRadius = 0.1f;

        private const int BackSamples = 4, ThighSamples = 7;

        protected override string Prefix => "Cape";

        protected override string Anchor => "UpperChest";

        protected override IEnumerable<Stretch> Body()
        {
            yield return new Stretch("Hips", "Spine", hipsRadius, waistRadius, BackSamples);
            yield return new Stretch("LeftUpperLeg", "LeftLowerLeg", thighRadius, kneeRadius, ThighSamples);
            yield return new Stretch("RightUpperLeg", "RightLowerLeg", thighRadius, kneeRadius, ThighSamples);
        }
    }
}
