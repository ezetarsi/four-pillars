using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace FourPillars.EditorTools
{
    /// <summary>
    /// The skeletons we get have no fingers: the whole hand is one bone and never closes.
    /// This finds the fingers in the shape of the hand, whatever their number, and gives each one three bones when a character is imported.
    /// </summary>
    public sealed class FingerRig : AssetPostprocessor
    {
        private const string Folder = "Assets/Art/Characters/";
        private const int BonesPerFinger = 3;
        // How much a finger has to stand out, against the length of the hand. Claws and tufts of fur stand out less.
        private const float MinLength = 0.045f;
        // Where the skin between the fingers is, from the skin of the thumb (0) to the tip (1). Over the limit, two fingers of the model are stuck together.
        private const float WebAt = 0.52f, StuckFrom = 0.7f;
        // Where the joints are, from the skin between the fingers (0) to the tip (1). The knuckle is before that skin.
        private static readonly float[] Joints = { -0.12f, 0.36f, 0.68f };

        public override uint GetVersion() => 3;

        private void OnPostprocessModel(GameObject root)
        {
            if (!assetPath.StartsWith(Folder, StringComparison.Ordinal)) return;
            foreach (SkinnedMeshRenderer skin in root.GetComponentsInChildren<SkinnedMeshRenderer>())
                foreach (string side in new[] { "Left", "Right" }) AddFingers(skin, side);
        }

        /// <summary>One finger, in the space of the hand.</summary>
        public sealed class Finger
        {
            public string Name;
            public bool IsThumb;
            public float Radius;
            public Vector3 Tip;
            public Vector3[] Joints;
            public readonly List<int> Vertices = new List<int>();
            public Vector3 Direction => (Tip - Joints[0]).normalized;
        }

        /// <summary>A hand, in its own space.</summary>
        public sealed class Hand
        {
            /// <summary>Of the whole body, and which ones are of the hand.</summary>
            public Vector3[] Points;
            public bool[] IsHand;
            public List<Finger> Fingers;
            /// <summary>From the wrist to the fingers, out of the palm, and along the knuckles to the side of the thumb.</summary>
            public Vector3 Forward, Palm, Thumbward;
            public Finger Thumb => Fingers.Find(f => f.IsThumb);
            public IEnumerable<Finger> Long => Fingers.Where(f => !f.IsThumb);
            public static string BoneName(string side, Finger finger, int joint) => $"{side}{finger.Name}{joint + 1}";
        }

        private static void AddFingers(SkinnedMeshRenderer skin, string side)
        {
            Transform[] bones = skin.bones;
            int handIndex = Array.FindIndex(bones, b => b.name == side + "Hand");
            // A model that already comes with fingers does not need these.
            if (handIndex < 0 || bones.Any(b => b.IsChildOf(bones[handIndex]) && b != bones[handIndex])) return;
            Mesh mesh = skin.sharedMesh;
            Hand hand = Read(mesh, handIndex, side == "Left");
            if (hand == null)
            {
                Debug.LogWarning($"No fingers found in the {side.ToLowerInvariant()} hand of {skin.transform.root.name}.");
                return;
            }

            Matrix4x4[] bind = mesh.bindposes;
            var allBones = bones.ToList();
            var allBinds = bind.ToList();
            var first = new Dictionary<Finger, int>();
            foreach (Finger finger in hand.Fingers)
            {
                first[finger] = allBones.Count;
                Transform parent = bones[handIndex];
                for (int j = 0; j < BonesPerFinger; j++)
                {
                    var bone = new GameObject(Hand.BoneName(side, finger, j)).transform;
                    bone.SetParent(parent, false);
                    // Same axes as the hand, so every finger closes around directions of the hand.
                    bone.localPosition = finger.Joints[j] - (j == 0 ? Vector3.zero : finger.Joints[j - 1]);
                    allBones.Add(bone);
                    allBinds.Add(Matrix4x4.Translate(-finger.Joints[j]) * bind[handIndex]);
                    parent = bone;
                }
            }

            BoneWeight[] weights = mesh.boneWeights;
            var owner = new Dictionary<int, Finger>();
            foreach (Finger finger in hand.Fingers) foreach (int i in finger.Vertices) owner[i] = finger;
            for (int i = 0; i < weights.Length; i++)
            {
                float ofHand = WeightOf(weights[i], handIndex);
                if (ofHand <= 0f) continue;
                float[] share = Share(hand, owner, hand.Points[i], i, out Finger finger);
                if (share[0] <= 0.001f) continue;
                var all = Pairs(weights[i]).Where(p => p.bone != handIndex).ToList();
                all.Add((handIndex, ofHand * (1f - share[0])));
                all.Add((first[finger], ofHand * share[0] * (1f - share[1])));
                all.Add((first[finger] + 1, ofHand * share[0] * share[1] * (1f - share[2])));
                all.Add((first[finger] + 2, ofHand * share[0] * share[1] * share[2]));
                weights[i] = Pack(all);
            }
            mesh.boneWeights = weights;
            mesh.bindposes = allBinds.ToArray();
            skin.bones = allBones.ToArray();
        }

        /// <summary>How much a point goes along with each joint of its finger.</summary>
        private static float[] Share(Hand hand, Dictionary<int, Finger> owner, Vector3 point, int index, out Finger finger)
        {
            bool inFinger = owner.TryGetValue(index, out finger);
            if (!inFinger) finger = hand.Fingers.OrderBy(f => Vector3.Cross(point - f.Joints[0], f.Direction).magnitude).First();
            var share = new float[BonesPerFinger];
            for (int j = 0; j < BonesPerFinger; j++)
            {
                Vector3 before = j == 0 ? finger.Direction : (finger.Joints[j] - finger.Joints[j - 1]).normalized;
                Vector3 after = ((j == BonesPerFinger - 1 ? finger.Tip : finger.Joints[j + 1]) - finger.Joints[j]).normalized;
                float along = Vector3.Dot(point - finger.Joints[j], (before + after).normalized), soft = finger.Radius * 0.6f;
                share[j] = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-soft, soft, along));
            }
            // The palm goes along only close to the knuckle.
            if (!inFinger)
            {
                float aside = Vector3.Cross(point - finger.Joints[0], finger.Direction).magnitude;
                share[0] *= Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(finger.Radius * 1.1f, finger.Radius * 1.9f, aside));
                share[1] = share[2] = 0f;
            }
            return share;
        }

        /// <summary>Finds the fingers. Null when the hand has none that can be told apart.</summary>
        /// <param name="fingerBones">The bones already given to its fingers, if any.</param>
        public static Hand Read(Mesh mesh, int handIndex, bool isLeft, params int[] fingerBones)
        {
            BoneWeight[] weights = mesh.boneWeights;
            Matrix4x4 toHand = mesh.bindposes[handIndex];
            Vector3[] points = mesh.vertices.Select(v => toHand.MultiplyPoint3x4(v)).ToArray();
            bool[] inHand = weights.Select(w => WeightOf(w, handIndex) + fingerBones.Sum(b => WeightOf(w, b)) > 0.3f).ToArray();

            // Vertices split by the texture are one point.
            var pointIds = new Dictionary<Vector3Int, int>();
            var id = new int[points.Length];
            var at = new List<Vector3>();
            for (int i = 0; i < points.Length; i++)
            {
                if (!inHand[i]) { id[i] = -1; continue; }
                Vector3Int key = Vector3Int.RoundToInt(points[i] * 20000f);
                if (!pointIds.TryGetValue(key, out id[i]))
                {
                    pointIds[key] = id[i] = at.Count;
                    at.Add(points[i]);
                }
            }
            if (at.Count < 50) return null;
            var near = Enumerable.Range(0, at.Count).Select(_ => new HashSet<int>()).ToArray();
            int[] triangles = mesh.triangles;
            for (int t = 0; t < triangles.Length; t += 3)
                for (int e = 0; e < 3; e++)
                {
                    int a = id[triangles[t + e]], b = id[triangles[t + (e + 1) % 3]];
                    if (a < 0 || b < 0 || a == b) continue;
                    near[a].Add(b);
                    near[b].Add(a);
                }

            // The bone of the hand looks from the wrist to the fingers.
            float low = at.Min(p => p.y), length = at.Max(p => p.y) - low;
            float[] far = Distances(at, near, Enumerable.Range(0, at.Count).Where(i => at[i].y < low + length * 0.15f));
            List<(int tip, float web, List<int> points)> found = Peaks(far, near, length * MinLength);
            if (found.Count < 2) return null;
            Unstick(found, at, far);

            var fingers = new List<Finger>();
            foreach ((int tip, float web, List<int> own) in found)
            {
                float size = far[tip] - web;
                Vector3 Center(float part)
                {
                    // Where the edges cross that height. A finger has few points, and the closest ones may be all on one side.
                    float goal = web + size * part;
                    Vector3[] ring = own.Where(i => far[i] >= goal).SelectMany(i => near[i].Where(n => far[n] < goal)
                        .Select(n => Vector3.Lerp(at[n], at[i], Mathf.InverseLerp(far[n], far[i], goal)))).ToArray();
                    if (ring.Length == 0) return at[tip];
                    return (ring.Aggregate(Vector3.Min) + ring.Aggregate(Vector3.Max)) / 2f;
                }
                Vector3 start = Center(0.1f), middle = Center(Joints[1]);
                Vector3 along = (middle - start).normalized;
                var finger = new Finger { Tip = at[tip], Joints = new[] { start + along * size * (Joints[0] - 0.1f), middle, Center(Joints[2]) } };
                float[] aside = own.Where(i => Mathf.Abs(far[i] - (web + size * 0.25f)) < size * 0.12f)
                    .Select(i => Vector3.Cross(at[i] - start, along).magnitude).OrderBy(d => d).ToArray();
                finger.Radius = aside.Length == 0 ? size * 0.15f : aside[aside.Length / 2];
                var set = new HashSet<int>(own);
                for (int i = 0; i < points.Length; i++) if (id[i] >= 0 && set.Contains(id[i])) finger.Vertices.Add(i);
                fingers.Add(finger);
            }

            // The thumb leaves the hand before the others.
            fingers.OrderBy(f => f.Joints[0].y).First().IsThumb = true;
            var hand = new Hand { Points = points, IsHand = inHand };
            Finger thumb = fingers.Find(f => f.IsThumb);
            Finger[] others = fingers.Where(f => !f.IsThumb).OrderBy(f => Vector3.Distance(f.Joints[0], thumb.Joints[0])).ToArray();
            for (int i = 0; i < others.Length; i++) others[i].Name = "Finger" + (i + 1);
            thumb.Name = "Thumb";
            hand.Fingers = others.Append(thumb).ToList();

            hand.Forward = others.Aggregate(Vector3.zero, (sum, f) => sum + (f.Joints[1] - f.Joints[0]).normalized).normalized;
            Vector3 knuckles = others.Length > 1 ? others[0].Joints[0] - others[others.Length - 1].Joints[0] : thumb.Joints[0] - others[0].Joints[0];
            hand.Thumbward = Vector3.ProjectOnPlane(knuckles, hand.Forward).normalized;
            // With the fingers to the front, the thumb is on one side or the other of the palm depending on which hand it is.
            hand.Palm = isLeft ? Vector3.Cross(hand.Thumbward, hand.Forward) : Vector3.Cross(hand.Forward, hand.Thumbward);
            return hand;
        }

        /// <summary>Along the skin, from the wrist.</summary>
        private static float[] Distances(List<Vector3> at, HashSet<int>[] near, IEnumerable<int> from)
        {
            float[] far = Enumerable.Repeat(float.MaxValue, at.Count).ToArray();
            var open = new SortedSet<(float, int)>();
            foreach (int i in from) { far[i] = 0f; open.Add((0f, i)); }
            while (open.Count > 0)
            {
                (float distance, int i) = open.Min;
                open.Remove(open.Min);
                foreach (int n in near[i])
                {
                    float next = distance + Vector3.Distance(at[i], at[n]);
                    if (next >= far[n]) continue;
                    open.Remove((far[n], n));
                    far[n] = next;
                    open.Add((next, n));
                }
            }
            for (int i = 0; i < far.Length; i++) if (far[i] == float.MaxValue) far[i] = 0f;
            return far;
        }

        /// <summary>Like islands when the water goes down: each finger is one until it touches another.</summary>
        private static List<(int tip, float web, List<int> points)> Peaks(float[] far, HashSet<int>[] near, float height)
        {
            var island = Enumerable.Repeat(-1, far.Length).ToArray();
            var members = new Dictionary<int, List<int>>();
            var done = new HashSet<int>();
            var found = new List<(int, float, List<int>)>();
            foreach (int i in Enumerable.Range(0, far.Length).OrderByDescending(i => far[i]))
            {
                int[] touched = near[i].Select(n => island[n]).Where(n => n >= 0).Distinct().OrderByDescending(tip => far[tip]).ToArray();
                if (touched.Length == 0)
                {
                    island[i] = i;
                    members[i] = new List<int> { i };
                    continue;
                }
                int[] tall = touched.Where(tip => done.Contains(tip) || far[tip] - far[i] > height).ToArray();
                if (tall.Length > 1)
                    foreach (int tip in tall)
                        if (done.Add(tip)) found.Add((tip, far[i], new List<int>(members[tip])));
                int keeps = touched[0];
                foreach (int tip in touched.Skip(1))
                {
                    if (done.Contains(tip)) done.Add(keeps);
                    foreach (int m in members[tip]) island[m] = keeps;
                    members[keeps].AddRange(members[tip]);
                    members.Remove(tip);
                }
                island[i] = keeps;
                members[keeps].Add(i);
            }
            return found;
        }

        /// <summary>Gives each finger its part down to the knuckles, when the model joins it to the next one halfway.</summary>
        private static void Unstick(List<(int tip, float web, List<int> points)> found, List<Vector3> at, float[] far)
        {
            (int tip, float web, List<int> points) thumb = found.OrderBy(f => f.web).ThenBy(f => far[f.tip]).First();
            float Height(int tip, float part) => Mathf.Lerp(thumb.web, far[tip], part);
            int[] stuck = Enumerable.Range(0, found.Count).Where(k => found[k].tip != thumb.tip && found[k].web > Height(found[k].tip, StuckFrom)).ToArray();
            if (stuck.Length < 2) return;

            float lowest = stuck.Min(k => Height(found[k].tip, WebAt));
            var taken = new HashSet<int>(found.Where((f, k) => !stuck.Contains(k)).SelectMany(f => f.points));
            int[] free = Enumerable.Range(0, at.Count).Where(i => far[i] >= lowest && !taken.Contains(i)).ToArray();
            Vector3 Middle(IEnumerable<int> of) => of.Aggregate(Vector3.zero, (sum, i) => sum + at[i]) / of.Count();
            Vector3[] centers = stuck.Select(k => Middle(found[k].points)).ToArray();
            Vector3 up = (Middle(free.OrderByDescending(i => far[i]).Take(free.Length / 2)) - Middle(free.OrderBy(i => far[i]).Take(free.Length / 2))).normalized;
            Vector3[] directions = stuck.Select(_ => up).ToArray();
            // Each point goes to the closest finger, and each finger is the line through its points, until nothing changes.
            var owner = new int[free.Length];
            for (int pass = 0; pass < 12; pass++)
            {
                for (int i = 0; i < free.Length; i++)
                    owner[i] = Enumerable.Range(0, stuck.Length).OrderBy(k => Vector3.Cross(at[free[i]] - centers[k], directions[k]).sqrMagnitude).First();
                for (int k = 0; k < stuck.Length; k++)
                {
                    int[] own = free.Where((_, i) => owner[i] == k).OrderBy(i => far[i]).ToArray();
                    if (own.Length < 8) continue;
                    centers[k] = Middle(own);
                    directions[k] = (Middle(own.Skip(own.Length / 2)) - Middle(own.Take(own.Length / 2))).normalized;
                }
            }
            for (int k = 0; k < stuck.Length; k++)
            {
                int tip = found[stuck[k]].tip;
                float web = Height(tip, WebAt);
                found[stuck[k]] = (tip, web, free.Where((p, i) => owner[i] == k && far[p] >= web).ToList());
            }
        }

        private static IEnumerable<(int bone, float weight)> Pairs(BoneWeight w)
        {
            yield return (w.boneIndex0, w.weight0);
            yield return (w.boneIndex1, w.weight1);
            yield return (w.boneIndex2, w.weight2);
            yield return (w.boneIndex3, w.weight3);
        }

        public static float WeightOf(BoneWeight w, int bone) => Pairs(w).Where(p => p.bone == bone).Sum(p => p.weight);

        private static BoneWeight Pack(IEnumerable<(int bone, float weight)> all)
        {
            var top = all.Where(p => p.weight > 0f).OrderByDescending(p => p.weight).Take(4).ToList();
            float total = top.Sum(p => p.weight);
            while (top.Count < 4) top.Add((0, 0f));
            return new BoneWeight
            {
                boneIndex0 = top[0].bone, weight0 = top[0].weight / total, boneIndex1 = top[1].bone, weight1 = top[1].weight / total,
                boneIndex2 = top[2].bone, weight2 = top[2].weight / total, boneIndex3 = top[3].bone, weight3 = top[3].weight / total
            };
        }
    }
}
