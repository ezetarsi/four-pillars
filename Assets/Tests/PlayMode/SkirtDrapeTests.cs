using FourPillars.Presentation;
using NUnit.Framework;
using UnityEngine;

namespace FourPillars.Tests
{
    public sealed class SkirtDrapeTests
    {
        private const float Frame = 1f / 60f, Radius = 0.08f, BoneLength = 0.12f;
        private const int Joints = 4;

        /// <summary>One chain in front and one behind, hanging straight down at 20 cm from the center.</summary>
        private static Vector3[,] Chains()
        {
            var points = new Vector3[2, Joints];
            for (int j = 0; j < Joints; j++)
            {
                points[0, j] = new Vector3(0f, -j * BoneLength, 0.2f);
                points[1, j] = new Vector3(0f, -j * BoneLength, -0.2f);
            }
            return points;
        }

        /// <summary>A thigh, turned to the front.</summary>
        private static SkirtDrape.Limb[] Thigh(float degrees)
        {
            float angle = degrees * Mathf.Deg2Rad;
            var hip = new Vector3(0f, -0.1f, 0f);
            Vector3 knee = hip + new Vector3(0f, -Mathf.Cos(angle), Mathf.Sin(angle)) * 0.4f;
            return new[] { new SkirtDrape.Limb { From = hip, To = knee, FromRadius = Radius, ToRadius = Radius, Samples = 7 } };
        }

        private static void Run(SkirtDrape drape, SkirtDrape.Limb[] legs, float seconds)
        {
            for (float t = 0f; t < seconds; t += Frame) drape.Step(legs, Vector3.down, Vector3.zero, Frame);
        }

        [Test]
        public void StaysAsItWasMadeWithTheLegsAtRest()
        {
            var drape = new SkirtDrape(Chains(), Thigh(0f));
            Run(drape, Thigh(0f), 1f);
            for (int i = 0; i < 2; i++)
                for (int j = 0; j < Joints; j++) Assert.That(drape.Opening(i, j), Is.EqualTo(0f).Within(0.01f));
        }

        [Test]
        public void StaysAsItWasMadeWhereItAlreadyTouchesTheLegs()
        {
            var drape = new SkirtDrape(Chains(), Thigh(30f));
            Run(drape, Thigh(30f), 1f);
            for (int j = 0; j < Joints; j++) Assert.That(drape.Opening(0, j), Is.EqualTo(0f).Within(0.01f));
        }

        [Test]
        public void ARaisedLegLiftsTheClothInFrontOfItAndStaysBelow()
        {
            var drape = new SkirtDrape(Chains(), Thigh(0f));
            Run(drape, Thigh(80f), 0.5f);

            Vector3 knee = Thigh(80f)[0].To;
            var cloth = new Vector3(0f, 0f, 0.2f);
            float lowest = float.MaxValue;
            for (int j = 0; j < Joints; j++)
            {
                Vector3 next = cloth + new Vector3(0f, -Mathf.Cos(drape.Opening(0, j)), Mathf.Sin(drape.Opening(0, j))) * BoneLength;
                if (next.z <= knee.z) lowest = Mathf.Min(lowest, next.y - Mathf.Lerp(-0.1f, knee.y, next.z / knee.z));
                cloth = next;
            }
            Assert.That(lowest, Is.GreaterThan(0f), "The cloth is under the thigh.");
            Assert.That(drape.Opening(1, 0), Is.LessThan(drape.Opening(0, 0)), "The back does not open as much as the front.");
        }

        [Test]
        public void FallsBackWhenTheLegGoesDown()
        {
            var drape = new SkirtDrape(Chains(), Thigh(0f));
            Run(drape, Thigh(80f), 0.5f);
            Run(drape, Thigh(0f), 3f);
            for (int j = 0; j < Joints; j++) Assert.That(drape.Opening(0, j), Is.EqualTo(0f).Within(0.02f));
        }
    }
}
