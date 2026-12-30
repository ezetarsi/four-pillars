using System;
using System.Collections.Generic;
using System.Linq;
using FourPillars.Presentation;
using UnityEditor;
using UnityEngine;

namespace FourPillars.EditorTools
{
    /// <summary>
    /// Closes the hands of the characters around their weapons and leaves each weapon fixed in its fist.
    /// Run it again after changing the model of a character or the handle of a weapon.
    /// </summary>
    public static class WeaponFitter
    {
        private const string Characters = "Assets/Prefabs/Characters/";
        private const float CurlStep = 7.5f, LiftStep = 0.001f;
        // Against how far a finger is from the handle: being inside of it, bending one joint much more than the other,
        // and bending less or more than the other fingers.
        private const float InsideCost = 3f, Evenness = 1.5f, Alikeness = 1f;
        private static readonly float[] MaxCurl = { 95f, 105f, 75f }, Hook = { 20f, 80f, 50f }, Relaxed = { 18f, 22f, 15f };
        private const float ThumbLimit = 50f;
        private const int Places = 15;
        // A place farther from the palm has to be this much tighter, against how thick the fingers are.
        private const float PlaceCost = 0.05f;

        /// <summary>The part of a weapon that goes in the hand, in the space of the weapon. The handle goes along its y axis.</summary>
        private readonly struct Handle
        {
            public readonly Vector3 Center;
            public readonly float Radius, LeanDegrees;
            public Handle(Vector3 center, float radius, float leanDegrees)
            {
                Center = center;
                Radius = radius;
                LeanDegrees = leanDegrees;
            }
        }

        private static readonly Dictionary<string, Handle> Handles = new Dictionary<string, Handle>
        {
            ["Bow"] = new Handle(new Vector3(0f, 0f, 0.04f), 0.02f, 0f),
            ["Dagger"] = new Handle(new Vector3(0f, -0.005f, 0f), 0.014f, 14f)
        };

        [MenuItem("Four Pillars/Fit Weapons")]
        public static void FitAll()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { Characters.TrimEnd('/') }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponentInChildren<SkinnedMeshRenderer>() == null) continue;
                GameObject root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    Fit(root);
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }
        }

        private static void Fit(GameObject root)
        {
            var skin = root.GetComponentInChildren<SkinnedMeshRenderer>();
            TakeBones(root, skin);
            foreach (string side in new[] { "Left", "Right" })
            {
                int index = Array.FindIndex(skin.bones, b => b.name == side + "Hand");
                Transform bone = skin.bones[index];
                if (skin.bones.Any(b => b.name == side + "ThumbProximal"))
                {
                    // Fingers of its own, which the animator moves with the rest of the body: a pose left here would not last.
                    if (bone.Cast<Transform>().Any(w => Handles.ContainsKey(w.name))) Debug.LogWarning($"{root.name} has fingers of its own and will not close them on its weapon.");
                    continue;
                }
                int[] fingerBones = Enumerable.Range(0, skin.bones.Length).Where(i => i != index && skin.bones[i].IsChildOf(bone)).ToArray();
                FingerRig.Hand hand = fingerBones.Length == 0 ? null : FingerRig.Read(skin.sharedMesh, index, side == "Left", fingerBones);
                if (hand == null)
                {
                    Debug.LogWarning($"{root.name} has no fingers in the {side.ToLowerInvariant()} hand.");
                    continue;
                }
                Transform weapon = bone.Cast<Transform>().FirstOrDefault(t => Handles.ContainsKey(t.name));
                var pose = new HandPose(hand, skin, side);
                // The second dagger points down from the fist: that way it stays clear of the face and the chest.
                if (weapon != null) Hold(pose, weapon, Handles[weapon.name], weapon.name == "Dagger" && side == "Left");
                else if (side == "Right" && root.TryGetComponent(out Archer archer)) PullString(pose, archer);
                else pose.Curl(Relaxed);
            }
        }

        /// <summary>The prefab has its own copy of the skeleton, which may be older than the fingers of the model.</summary>
        private static void TakeBones(GameObject root, SkinnedMeshRenderer skin)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GetAssetPath(skin.sharedMesh));
            SkinnedMeshRenderer source = model.GetComponentsInChildren<SkinnedMeshRenderer>().First(s => s.sharedMesh == skin.sharedMesh);
            Dictionary<string, Transform> own = root.GetComponentsInChildren<Transform>(true).GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
            foreach (Transform bone in source.bones)
            {
                if (!own.TryGetValue(bone.name, out Transform mine))
                {
                    mine = own[bone.name] = new GameObject(bone.name).transform;
                    mine.SetParent(own[bone.parent.name], false);
                }
                else if (!bone.name.Contains("Finger") && !bone.name.Contains("Thumb")) continue;
                mine.localPosition = bone.localPosition;
                mine.localRotation = bone.localRotation;
            }
            skin.bones = source.bones.Select(b => own[b.name]).ToArray();
        }

        private static void Hold(HandPose pose, Transform weapon, Handle handle, bool pointsDown)
        {
            FingerRig.Hand hand = pose.Hand;
            Quaternion lean = Quaternion.AngleAxis(handle.LeanDegrees, Vector3.Cross(hand.Thumbward, hand.Forward));
            Vector3 center = pose.Grab(handle.Radius, lean * hand.Thumbward);
            weapon.localRotation = lean * Quaternion.LookRotation(hand.Forward, pointsDown ? -hand.Thumbward : hand.Thumbward);
            weapon.localPosition = center - weapon.localRotation * handle.Center;
        }

        private static void PullString(HandPose pose, Archer archer)
        {
            pose.Curl(Hook);
            Quaternion[] hooked = pose.Rotations;
            Vector3 hook = pose.HookPoint();
            pose.Curl(Relaxed);
            var data = new SerializedObject(archer);
            void Fill<T>(string name, IReadOnlyList<T> values, Action<SerializedProperty, T> set)
            {
                SerializedProperty list = data.FindProperty(name);
                list.arraySize = values.Count;
                for (int i = 0; i < values.Count; i++) set(list.GetArrayElementAtIndex(i), values[i]);
            }
            Fill("stringFingers", pose.Bones, (p, v) => p.objectReferenceValue = v);
            Fill("hooked", hooked, (p, v) => p.quaternionValue = v);
            Fill("relaxed", pose.Rotations, (p, v) => p.quaternionValue = v);
            data.FindProperty("hook").vector3Value = hook;
            data.FindProperty("hookRotation").quaternionValue = Quaternion.LookRotation(pose.Hand.Forward, pose.Hand.Thumbward);
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>The fingers of one hand, bent joint by joint. Everything is in the space of the hand.</summary>
        private sealed class HandPose
        {
            public readonly FingerRig.Hand Hand;
            private readonly Dictionary<FingerRig.Finger, Transform[]> bones = new Dictionary<FingerRig.Finger, Transform[]>();
            // The points that go mostly with each bone.
            private readonly Dictionary<Transform, Vector3[]> skinOf = new Dictionary<Transform, Vector3[]>();
            private readonly Vector3 knuckles;
            private readonly float thickness;
            // The handle, from the little finger to the thumb.
            private Vector3 along;

            public HandPose(FingerRig.Hand hand, SkinnedMeshRenderer skin, string side)
            {
                Hand = hand;
                BoneWeight[] weights = skin.sharedMesh.boneWeights;
                foreach (FingerRig.Finger finger in hand.Fingers)
                {
                    bones[finger] = Enumerable.Range(0, finger.Joints.Length).Select(j => skin.bones.First(b => b.name == FingerRig.Hand.BoneName(side, finger, j))).ToArray();
                    foreach (Transform bone in bones[finger])
                    {
                        int index = Array.IndexOf(skin.bones, bone);
                        skinOf[bone] = Enumerable.Range(0, weights.Length).Where(i => FingerRig.WeightOf(weights[i], index) > 0.6f).Select(i => hand.Points[i]).ToArray();
                        bone.localRotation = Quaternion.identity;
                    }
                }
                knuckles = Average(hand.Long.Select(f => f.Joints[0]));
                thickness = hand.Long.Average(f => f.Radius);
            }

            public Transform[] Bones => Hand.Fingers.SelectMany(f => bones[f]).ToArray();
            public Quaternion[] Rotations => Bones.Select(b => b.localRotation).ToArray();

            private static Vector3 Average(IEnumerable<Vector3> points) => points.Aggregate(Vector3.zero, (sum, p) => sum + p) / points.Count();
            private Vector3 Axis(FingerRig.Finger finger) => Vector3.Cross(finger.Direction, Hand.Palm).normalized;

            /// <summary>Tries the handle from the middle of the palm to the fingers. Deep in the palm is firmer, if the fingers still reach it.</summary>
            /// <returns>The center of the handle.</returns>
            public Vector3 Grab(float radius, Vector3 direction)
            {
                along = direction;
                Vector3 best = Vector3.zero;
                float least = float.MaxValue;
                for (int i = 0; i <= Places; i++)
                {
                    Vector3 center = HandleCenter(radius, Mathf.Lerp(1f, -0.5f, (float)i / Places) * (thickness + radius));
                    // The open fingers are not flat either: the handle rests on them too, but the farther from the palm, the looser.
                    Curl(new float[MaxCurl.Length]);
                    float lift = 0f;
                    while (lift < thickness * 2f && Hand.Long.Any(f => Enumerable.Range(0, f.Joints.Length).Any(j => Touches(f, j, center + Hand.Palm * lift, radius)))) lift += LiftStep;
                    center += Hand.Palm * lift;
                    CloseAround(center, radius);
                    float gap = (lift + Hand.Long.Average(f => Mathf.Min(thickness * 2f, Misfit(f, 1, center, radius) + Misfit(f, 2, center, radius)))) / thickness;
                    if (gap + i * PlaceCost >= least) continue;
                    least = gap + i * PlaceCost;
                    best = center;
                }
                CloseAround(best, radius);
                return best;
            }

            /// <summary>Against the palm.</summary>
            /// <param name="back">From the knuckles to the wrist.</param>
            private Vector3 HandleCenter(float radius, float back)
            {
                Vector3 behind = knuckles - Hand.Forward * back;
                float half = Hand.Long.Max(f => Mathf.Abs(Vector3.Dot(f.Joints[0] - knuckles, Hand.Thumbward)));
                var inFinger = new HashSet<int>(Hand.Fingers.SelectMany(f => f.Vertices));
                float[] palm = Hand.Points.Where((p, i) => Hand.IsHand[i] && !inFinger.Contains(i) && Mathf.Abs(Vector3.Dot(p - behind, Hand.Forward)) < radius + thickness * 0.5f && Mathf.Abs(Vector3.Dot(p - behind, Hand.Thumbward)) < half)
                    .Select(p => Vector3.Dot(p - behind, Hand.Palm)).Where(d => d > 0f).OrderBy(d => d).ToArray();
                float surface = palm.Length == 0 ? thickness : palm[palm.Length / 2];
                return behind + Hand.Palm * (surface + radius);
            }

            public void Curl(float[] degrees)
            {
                foreach (FingerRig.Finger finger in Hand.Long) Bend(finger, degrees);
                foreach (Transform bone in bones[Hand.Thumb]) bone.localRotation = Quaternion.identity;
            }

            private void CloseAround(Vector3 center, float radius)
            {
                // First each one on its own, and then all alike: a fist has no finger that sticks out.
                float[][] alone = Hand.Long.Select(f => Wrap(f, center, radius, null)).ToArray();
                float[] usual = Enumerable.Range(0, MaxCurl.Length).Select(j => alone.Select(bend => bend[j]).OrderBy(d => d).ElementAt(alone.Length / 2)).ToArray();
                foreach (FingerRig.Finger finger in Hand.Long) Wrap(finger, center, radius, usual);

                // The thumb goes over the handle, next to the first finger.
                FingerRig.Finger thumb = Hand.Thumb, first = Hand.Long.First();
                Vector3 goal = center + Hand.Palm * (radius + thumb.Radius * 0.8f)
                    + Hand.Thumbward * (Vector3.Dot(first.Joints[0] - center, Hand.Thumbward) + first.Radius + thumb.Radius * 0.6f);
                Transform[] chain = bones[thumb];
                for (int turn = 0; turn < 12; turn++)
                    for (int j = chain.Length - 1; j >= 0; j--)
                    {
                        Matrix4x4 now = ToHand(thumb, j);
                        Vector3 joint = now.MultiplyPoint3x4(Vector3.zero), tip = ToHand(thumb, 2).MultiplyPoint3x4(thumb.Tip - thumb.Joints[2]);
                        Quaternion parent = now.rotation * Quaternion.Inverse(chain[j].localRotation);
                        Quaternion turned = Quaternion.Inverse(parent) * Quaternion.FromToRotation(tip - joint, goal - joint) * now.rotation;
                        chain[j].localRotation = Quaternion.RotateTowards(Quaternion.identity, turned, ThumbLimit);
                    }
            }

            /// <summary>The bend that leaves the whole finger closest to the handle, without going into it nor into the palm.</summary>
            private float[] Wrap(FingerRig.Finger finger, Vector3 center, float radius, float[] usual)
            {
                float[] best = null;
                float least = float.MaxValue;
                void Try(float first, float second, float third)
                {
                    float[] bend = { Mathf.Clamp(first, 0f, MaxCurl[0]), Mathf.Clamp(second, 0f, MaxCurl[1]), Mathf.Clamp(third, 0f, MaxCurl[2]) };
                    Bend(finger, bend);
                    float cost = Mathf.Abs(bend[0] / MaxCurl[0] - bend[1] / MaxCurl[1]) * thickness * Evenness;
                    for (int j = 0; j < bend.Length; j++)
                    {
                        cost += Misfit(finger, j, center, radius);
                        if (usual != null) cost += Mathf.Abs(bend[j] - usual[j]) / MaxCurl[j] * thickness * Alikeness;
                    }
                    if (cost >= least) return;
                    least = cost;
                    best = bend;
                }

                for (float first = 0f; first <= MaxCurl[0]; first += CurlStep)
                    for (float second = 0f; second <= MaxCurl[1]; second += CurlStep)
                        for (float share = 0.4f; share < 1f; share += 0.2f) Try(first, second, second * share);
                for (float step = CurlStep / 2f; step > 1f; step /= 2f)
                {
                    float[] from = best;
                    for (int a = -1; a <= 1; a++)
                        for (int b = -1; b <= 1; b++)
                            for (int c = -1; c <= 1; c++) Try(from[0] + a * step, from[1] + b * step, from[2] + c * step);
                }
                Bend(finger, best);
                return best;
            }

            private void Bend(FingerRig.Finger finger, float[] degrees)
            {
                for (int j = 0; j < degrees.Length; j++) bones[finger][j].localRotation = Quaternion.AngleAxis(degrees[j], Axis(finger));
            }

            /// <summary>Meters between a part of a finger and the handle. Being inside of it, or of the palm, is worse.</summary>
            private float Misfit(FingerRig.Finger finger, int joint, Vector3 center, float radius)
            {
                Matrix4x4 now = ToHand(finger, joint);
                float palm = Vector3.Dot(center, Hand.Palm) - radius, gap = float.MaxValue, inPalm = 0f;
                foreach (Vector3 rest in skinOf[bones[finger][joint]])
                {
                    Vector3 p = now.MultiplyPoint3x4(rest - finger.Joints[joint]) - center;
                    gap = Mathf.Min(gap, Vector3.ProjectOnPlane(p, along).magnitude - radius);
                    if (joint > 0 && Vector3.Dot(p, Hand.Forward) < 0f) inPalm = Mathf.Max(inPalm, palm - Vector3.Dot(p + center, Hand.Palm));
                }
                if (gap == float.MaxValue) gap = 0f;
                return (gap < 0f ? -gap * InsideCost : gap) + inPalm * InsideCost;
            }

            /// <summary>Between the two last joints of the first fingers, on the side of the wrist.</summary>
            public Vector3 HookPoint() => Average(Hand.Long.Take(2).Select(f =>
                (ToHand(f, 1).MultiplyPoint3x4(Vector3.zero) + ToHand(f, 2).MultiplyPoint3x4(Vector3.zero)) / 2f - Hand.Forward * f.Radius));

            private Matrix4x4 ToHand(FingerRig.Finger finger, int joint)
            {
                Matrix4x4 all = Matrix4x4.identity;
                for (int j = 0; j <= joint; j++) all *= Matrix4x4.TRS(bones[finger][j].localPosition, bones[finger][j].localRotation, Vector3.one);
                return all;
            }

            private bool Touches(FingerRig.Finger finger, int joint, Vector3 center, float radius)
            {
                Matrix4x4 now = ToHand(finger, joint);
                float palm = Vector3.Dot(center, Hand.Palm) - radius;
                foreach (Vector3 rest in skinOf[bones[finger][joint]])
                {
                    Vector3 p = now.MultiplyPoint3x4(rest - finger.Joints[joint]) - center;
                    if (Vector3.ProjectOnPlane(p, along).magnitude < radius) return true;
                    // Neither into the palm.
                    if (joint > 0 && Vector3.Dot(p, Hand.Forward) < 0f && Vector3.Dot(p + center, Hand.Palm) < palm) return true;
                }
                return false;
            }
        }
    }
}
