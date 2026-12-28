using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace FourPillars.Presentation
{
    /// <summary>
    /// Moves the hanging cloth of an outfit. Goes in the prefab of the model, whose skeleton has the bones Skirt01_1, Skirt01_2 and so on,
    /// or the ones of another prefix: one chain after the other around the body.
    /// </summary>
    public abstract class DrapeMotion : MonoBehaviour
    {
        /// <summary>A stretch of the body that the cloth lies over, between two bones.</summary>
        protected readonly struct Stretch
        {
            public readonly string From, To;
            public readonly float FromRadius, ToRadius, Start;
            public readonly int Samples;

            public Stretch(string from, string to, float fromRadius, float toRadius, int samples, float start = 0f)
            {
                From = from;
                To = to;
                FromRadius = fromRadius;
                ToRadius = toRadius;
                Samples = samples;
                Start = start;
            }
        }

        // Farther than this in one frame is a jump to another place, not a movement.
        private const float Teleport = 1.5f;

        private Transform anchor;
        private Transform[] from, to;
        private Transform[,] bones;
        private Quaternion[,] restRotations;
        private Quaternion toRest;
        private SkirtDrape drape;
        private SkirtDrape.Limb[] limbs;
        private Vector3 lastPosition;

        /// <summary>How the names of its bones start.</summary>
        protected abstract string Prefix { get; }

        /// <summary>The bone of the body it hangs from.</summary>
        protected abstract string Anchor { get; }

        protected abstract IEnumerable<Stretch> Body();

        // The model comes at rest, and the animator has not moved it yet.
        private void Awake()
        {
            Dictionary<string, Transform> all = GetComponentsInChildren<Transform>(true).GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
            int chains = 0, joints = 0;
            while (all.ContainsKey(BoneName(chains, 0))) chains++;
            while (all.ContainsKey(BoneName(0, joints))) joints++;
            Stretch[] body = Body().ToArray();
            if (chains == 0 || joints < 2 || !all.TryGetValue(Anchor, out anchor) || body.Any(s => !all.ContainsKey(s.From) || !all.ContainsKey(s.To)))
            {
                Debug.LogWarning($"{name} has no {Prefix} to move.", this);
                enabled = false;
                return;
            }

            toRest = Quaternion.Inverse(transform.rotation) * anchor.rotation;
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
            from = body.Select(s => all[s.From]).ToArray();
            to = body.Select(s => all[s.To]).ToArray();
            limbs = body.Select(s => new SkirtDrape.Limb { FromRadius = s.FromRadius, ToRadius = s.ToRadius, Start = s.Start, Samples = s.Samples }).ToArray();
            ReadBody();
            drape = new SkirtDrape(points, limbs);
        }

        private void OnEnable()
        {
            if (drape == null) return;
            drape.Settle();
            lastPosition = anchor.position;
        }

        private void LateUpdate()
        {
            Vector3 moved = anchor.position - lastPosition;
            lastPosition = anchor.position;
            if (moved.sqrMagnitude > Teleport * Teleport)
            {
                moved = Vector3.zero;
                drape.Settle();
            }
            ReadBody();
            Quaternion fromWorld = toRest * Quaternion.Inverse(anchor.rotation);
            float seconds = Time.deltaTime;
            drape.Step(limbs, fromWorld * Vector3.down, seconds > 0f ? fromWorld * moved / seconds : Vector3.zero, seconds);

            Quaternion toWorld = Quaternion.Inverse(fromWorld);
            for (int i = 0; i < bones.GetLength(0); i++)
            {
                Vector3 axis = drape.Axis(i);
                for (int j = 0; j < bones.GetLength(1); j++)
                    bones[i, j].rotation = toWorld * Quaternion.AngleAxis(drape.Opening(i, j) * Mathf.Rad2Deg, axis) * restRotations[i, j];
            }
        }

        private void ReadBody()
        {
            for (int i = 0; i < limbs.Length; i++)
            {
                limbs[i].From = ToRest(from[i].position);
                limbs[i].To = ToRest(to[i].position);
            }
        }

        /// <summary>From the world to the space of the anchor at rest, in meters of the model.</summary>
        private Vector3 ToRest(Vector3 point) => toRest * (Quaternion.Inverse(anchor.rotation) * (point - anchor.position)) / transform.lossyScale.y;

        private string BoneName(int chain, int joint) => $"{Prefix}{chain + 1:00}_{joint + 1}";
    }
}
