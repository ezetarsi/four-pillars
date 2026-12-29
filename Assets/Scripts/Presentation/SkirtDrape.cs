using System;
using UnityEngine;

namespace FourPillars.Presentation
{
    /// <summary>
    /// The shape of a skirt over the legs, or of a cape over the back. Each chain of bones opens and closes in its own vertical plane, around the bone it hangs from.
    /// The least it has to open comes from laying the cloth over the legs, so a leg never goes through it. On top of that, a spring gives it weight.
    /// Works in the space of that bone at rest, the hips for a skirt: Y up and the origin in the bone.
    /// </summary>
    internal sealed class SkirtDrape
    {
        /// <summary>A stretch of a leg, thicker at one end than at the other.</summary>
        public struct Limb
        {
            public Vector3 From, To;
            public float FromRadius, ToRadius;
            /// <summary>Where it starts to count, from 0 to 1. The top of the thigh is inside the hips.</summary>
            public float Start;
            public int Samples;
        }

        // Between the leg and the cloth, in meters.
        private const float Gap = 0.03f;
        // How far the cloth can still feel a leg beyond the hem, and how softly it lets go.
        private const float Reach = 0.1f, Release = 0.1f, ReleasePart = 0.35f;
        // A leg pushes the chains at its sides too: more, the farther from the hips.
        private const float SideShare = 0.45f, SideSoftness = 0.03f, SideLimit = 0.5f;
        // Radians.
        private const float MostOpen = 2.3f, MostFold = 0.5f, RestFade = 0.25f;
        // A panel shorter than this moves in one piece. Longer than the other, it bends like the rest.
        private const float ShortPanel = 0.26f, LongPanel = 0.36f;
        private const float NeighbourShare = 0.5f;
        private const float Stiffness = 90f, Damping = 11f, HemSoftness = 0.7f, WaistStiffness = 1.2f, MostSpeed = 4f;
        // How much it leans with the direction of down, and against the movement.
        private const float Hang = 0.8f, Drag = 0.07f, MostDrag = 0.35f;
        private const float LongestStep = 1f / 60f, LongestFrame = 0.1f;

        private readonly int chains, joints;
        private readonly Vector3[] roots, outwards;
        private readonly float[] rootDistance, shortness;
        private readonly float[,] lengths, rest, below, restExcess, need, raised, angle, speed;
        private bool settled;

        /// <param name="points">The start of each bone at rest, by chain and from the waist to the hem.</param>
        public SkirtDrape(Vector3[,] points, Limb[] legsAtRest)
        {
            chains = points.GetLength(0);
            joints = points.GetLength(1);
            if (joints < 2) throw new ArgumentException("A chain needs at least two bones.", nameof(points));
            roots = new Vector3[chains];
            outwards = new Vector3[chains];
            rootDistance = new float[chains];
            shortness = new float[chains];
            lengths = new float[chains, joints];
            rest = new float[chains, joints];
            below = new float[chains, joints];
            restExcess = new float[chains, joints];
            need = new float[chains, joints];
            raised = new float[chains, joints];
            angle = new float[chains, joints];
            speed = new float[chains, joints];
            for (int i = 0; i < chains; i++)
            {
                roots[i] = points[i, 0];
                // The last bone has no other after it: it goes on like the one before.
                Vector3 end = 2f * points[i, joints - 1] - points[i, joints - 2];
                outwards[i] = new Vector3(end.x, 0f, end.z).normalized;
                rootDistance[i] = Vector3.Dot(roots[i], outwards[i]);
                float left = 0f;
                for (int j = joints - 1; j >= 0; j--)
                {
                    Vector3 bone = (j == joints - 1 ? end : points[i, j + 1]) - points[i, j];
                    lengths[i, j] = bone.magnitude;
                    rest[i, j] = Mathf.Atan2(Vector3.Dot(bone, outwards[i]), -bone.y);
                    left += lengths[i, j];
                    below[i, j] = left;
                }
                shortness[i] = Mathf.InverseLerp(LongPanel, ShortPanel, left);
            }
            // Where the cloth already touches a leg at rest, that is how it has to look.
            // Bone by bone: what the next one needs is only right once the ones above it are back at rest.
            for (int j = 0; j < joints; j++)
            {
                LayOver(legsAtRest);
                for (int i = 0; i < chains; i++) restExcess[i, j] = Mathf.Max(0f, need[i, j] - rest[i, j]);
            }
        }

        /// <summary>From down to out of the body, in the plane of a chain.</summary>
        public Vector3 Axis(int chain) => Vector3.Cross(Vector3.down, outwards[chain]);

        /// <summary>Radians that a bone is open, against how it is at rest.</summary>
        public float Opening(int chain, int joint) => angle[chain, joint] - rest[chain, joint];

        /// <summary>The next step starts still, wherever the legs are.</summary>
        public void Settle() => settled = false;

        /// <param name="down">Of the world, as a direction.</param>
        /// <param name="velocity">Of the hips, in meters per second.</param>
        public void Step(Limb[] legs, Vector3 down, Vector3 velocity, float seconds)
        {
            LayOver(legs);
            FollowNeighbours();
            Vector3 lean = down * Hang - Vector3.ClampMagnitude(velocity * Drag, MostDrag);
            if (!settled)
            {
                settled = true;
                for (int i = 0; i < chains; i++)
                    for (int j = 0; j < joints; j++)
                    {
                        angle[i, j] = Mathf.Max(rest[i, j] + Vector3.Dot(outwards[i], lean), need[i, j]);
                        speed[i, j] = 0f;
                    }
                return;
            }
            if (seconds <= 0f) return;
            seconds = Mathf.Min(seconds, LongestFrame);
            int steps = Mathf.CeilToInt(seconds / LongestStep);
            for (int s = 0; s < steps; s++) Spring(lean, seconds / steps);
        }

        private void Spring(Vector3 lean, float seconds)
        {
            for (int i = 0; i < chains; i++)
            {
                float open = Vector3.Dot(outwards[i], lean);
                for (int j = 0; j < joints; j++)
                {
                    float stiffness = Stiffness * Mathf.Lerp(WaistStiffness, HemSoftness, j / (joints - 1f));
                    speed[i, j] += ((rest[i, j] + open - angle[i, j]) * stiffness - speed[i, j] * Damping) * seconds;
                    float next = angle[i, j] + speed[i, j] * seconds;
                    if (next < need[i, j])
                    {
                        next = need[i, j];
                        speed[i, j] = Mathf.Clamp((next - angle[i, j]) / seconds, -MostSpeed, MostSpeed);
                    }
                    angle[i, j] = next;
                }
            }
        }

        /// <summary>From the waist down, each bone points to whatever makes it open the most among what it still has to go over.</summary>
        private void LayOver(Limb[] legs)
        {
            for (int i = 0; i < chains; i++)
            {
                float across = rootDistance[i], fallen = 0f, before = 0f;
                for (int j = 0; j < joints; j++)
                {
                    float still = rest[i, j], open = still;
                    float release = Mathf.Min(Release, ReleasePart * below[i, j]);
                    foreach (Limb leg in legs)
                        for (int s = 0; s < leg.Samples; s++)
                        {
                            float part = s / (leg.Samples - 1f);
                            Vector3 point = Vector3.Lerp(leg.From, leg.To, Mathf.Lerp(leg.Start, 1f, part));
                            float radius = Mathf.Lerp(leg.FromRadius, leg.ToRadius, Mathf.Lerp(leg.Start, 1f, part));
                            float distance = Vector3.Dot(point, outwards[i]);
                            if (distance < 0f) continue;
                            float aside = Mathf.Abs(point.x * outwards[i].z - point.z * outwards[i].x) - Mathf.Min(distance, SideLimit) * SideShare;
                            float share = Smooth(1f - aside / (radius + SideSoftness));
                            if (share <= 0f) continue;

                            float x = distance - across, y = roots[i].y - point.y - fallen;
                            float far = Mathf.Sqrt(x * x + y * y) + 1e-6f;
                            share *= Smooth((below[i, j] + Reach - far) / release);
                            // What is behind the bone before is already covered.
                            if (j > 0) share *= Mathf.Clamp01((x * Mathf.Sin(before) + y * Mathf.Cos(before)) / 0.05f);
                            if (share <= 0f) continue;

                            float toward = Mathf.Atan2(x, y);
                            if (toward < -2f) toward += 2f * Mathf.PI;
                            toward += Mathf.Asin(Mathf.Min(0.8f, (radius + Gap) / far));
                            open = Mathf.Max(open, still + (toward - still) * share);
                        }
                    float extra = open - still, excess = restExcess[i, j];
                    open -= Mathf.Min(extra, excess * Mathf.Clamp01(1f - (extra - excess) / RestFade));
                    open = Mathf.Min(open, MostOpen);
                    need[i, j] = before = open;
                    across += Mathf.Sin(open) * lengths[i, j];
                    fallen += Mathf.Cos(open) * lengths[i, j];
                }
            }
        }

        /// <summary>Cloth has no sharp corners: a chain goes along with the ones at its sides, and a bone with the one below.</summary>
        private void FollowNeighbours()
        {
            for (int i = 0; i < chains; i++)
                for (int j = 0; j < joints; j++) raised[i, j] = need[i, j] - rest[i, j];
            for (int i = 0; i < chains; i++)
            {
                for (int j = 0; j < joints; j++)
                {
                    float sides = (raised[Mathf.Max(i - 1, 0), j] + raised[Mathf.Min(i + 1, chains - 1), j]) / 2f;
                    need[i, j] = Mathf.Max(raised[i, j], sides * NeighbourShare);
                }
                float most = need[i, joints - 1], fold = MostFold * (1f - shortness[i]);
                for (int j = joints - 2; j >= 0; j--)
                {
                    need[i, j] = Mathf.Max(need[i, j], most - fold);
                    most = Mathf.Max(most, need[i, j]);
                }
                if (shortness[i] > 0f)
                    for (int j = 1; j < joints; j++) need[i, j] = Mathf.Max(need[i, j], need[i, j - 1] * shortness[i]);
                for (int j = 0; j < joints; j++) need[i, j] += rest[i, j];
            }
        }

        private static float Smooth(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }
    }
}
