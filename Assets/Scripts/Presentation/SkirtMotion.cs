using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace FourPillars.Presentation
{
    /// <summary>
    /// Moves the skirt of an outfit with the legs. Goes in the prefab of the model, whose skeleton has the bones Skirt01_1, Skirt01_2 and so on:
    /// one chain after the other around the hips, from one side of the opening to the other.
    /// </summary>
    // After the animation and after the character turns its torso and its legs.
    [DefaultExecutionOrder(200)]
    public sealed class SkirtMotion : MonoBehaviour
    {
        [Tooltip("Thickness of the legs in meters, with the clothes: hip, knee, ankle and toes.")]
        [SerializeField] private float hipRadius = 0.095f, kneeRadius = 0.1f, ankleRadius = 0.056f, toesRadius = 0.045f;

        // Farther than this in one frame is a jump to another place, not a movement.
        private const float Teleport = 1.5f;
        private const float ThighStart = 0.2f;
        private const int LegSamples = 7, FootSamples = 4;
        private static readonly string[] Sides = { "Left", "Right" };

        private Transform hips;
        private Transform[] legBones;
        private Transform[,] bones;
        private Quaternion[,] restRotations;
        private Quaternion toRest;
        private SkirtDrape drape;
        private SkirtDrape.Limb[] legs;
        private Vector3 lastPosition;

        // The model comes at rest, and the animator has not moved it yet.
        private void Awake()
        {
            Dictionary<string, Transform> all = GetComponentsInChildren<Transform>(true).GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
            int chains = 0, joints = 0;
            while (all.ContainsKey(BoneName(chains, 0))) chains++;
            while (all.ContainsKey(BoneName(0, joints))) joints++;
            legBones = Sides.SelectMany(side => new[] { "UpperLeg", "LowerLeg", "Foot", "Toes" }.Select(part => all.TryGetValue(side + part, out Transform bone) ? bone : null)).ToArray();
            if (chains == 0 || joints < 2 || !all.TryGetValue("Hips", out hips) || legBones.Contains(null))
            {
                Debug.LogWarning($"{name} has no skirt to move.", this);
                enabled = false;
                return;
            }

            toRest = Quaternion.Inverse(transform.rotation) * hips.rotation;
            bones = new Transform[chains, joints];
            restRotations = new Quaternion[chains, joints];
            var points = new Vector3[chains, joints];
            for (int i = 0; i < chains; i++)
                for (int j = 0; j < joints; j++)
                {
                    bones[i, j] = all[BoneName(i, j)];
                    points[i, j] = ToRest(bones[i, j].position);
                    restRotations[i, j] = Quaternion.Inverse(transform.rotation) * bones[i, j].rotation;
                }
            legs = new SkirtDrape.Limb[Sides.Length * 3];
            ReadLegs();
            drape = new SkirtDrape(points, legs);
        }

        private void OnEnable()
        {
            if (drape == null) return;
            drape.Settle();
            lastPosition = hips.position;
        }

        private void LateUpdate()
        {
            Vector3 moved = hips.position - lastPosition;
            lastPosition = hips.position;
            if (moved.sqrMagnitude > Teleport * Teleport)
            {
                moved = Vector3.zero;
                drape.Settle();
            }
            ReadLegs();
            Quaternion fromWorld = toRest * Quaternion.Inverse(hips.rotation);
            float seconds = Time.deltaTime;
            drape.Step(legs, fromWorld * Vector3.down, seconds > 0f ? fromWorld * moved / seconds : Vector3.zero, seconds);

            Quaternion toWorld = Quaternion.Inverse(fromWorld);
            for (int i = 0; i < bones.GetLength(0); i++)
            {
                Vector3 axis = drape.Axis(i);
                for (int j = 0; j < bones.GetLength(1); j++)
                    bones[i, j].rotation = toWorld * Quaternion.AngleAxis(drape.Opening(i, j) * Mathf.Rad2Deg, axis) * restRotations[i, j];
            }
        }

        private void ReadLegs()
        {
            for (int side = 0; side < Sides.Length; side++)
            {
                int bone = side * 4, limb = side * 3;
                Vector3 hip = ToRest(legBones[bone].position), knee = ToRest(legBones[bone + 1].position);
                Vector3 ankle = ToRest(legBones[bone + 2].position), toes = ToRest(legBones[bone + 3].position);
                legs[limb] = new SkirtDrape.Limb { From = hip, To = knee, FromRadius = hipRadius, ToRadius = kneeRadius, Start = ThighStart, Samples = LegSamples };
                legs[limb + 1] = new SkirtDrape.Limb { From = knee, To = ankle, FromRadius = kneeRadius, ToRadius = ankleRadius, Samples = LegSamples };
                legs[limb + 2] = new SkirtDrape.Limb { From = ankle, To = toes, FromRadius = ankleRadius, ToRadius = toesRadius, Samples = FootSamples };
            }
        }

        /// <summary>From the world to the space of the hips at rest, in meters of the model.</summary>
        private Vector3 ToRest(Vector3 point) => toRest * (Quaternion.Inverse(hips.rotation) * (point - hips.position)) / transform.lossyScale.y;

        private static string BoneName(int chain, int joint) => $"Skirt{chain + 1:00}_{joint + 1}";
    }
}
