using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FourPillars.Tests
{
    /// <summary>A prefab has its own copy of the skeleton, so it has to be built again when its model changes.</summary>
    public sealed class CharacterPrefabTests
    {
        private static IEnumerable<string> Characters() => AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefabs/Characters" })
            .Select(AssetDatabase.GUIDToAssetPath)
            .Where(path => AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponentInChildren<SkinnedMeshRenderer>() != null);

        [TestCaseSource(nameof(Characters))]
        public void MatchesItsModel(string path)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var skin = prefab.GetComponentInChildren<SkinnedMeshRenderer>();
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GetAssetPath(skin.sharedMesh));
            SkinnedMeshRenderer source = model.GetComponentsInChildren<SkinnedMeshRenderer>().First(s => s.sharedMesh == skin.sharedMesh);
            Assert.That(skin.bones.All(b => b != null), Is.True);
            Assert.That(skin.bones.Select(b => b.name), Is.EqualTo(source.bones.Select(b => b.name)));
            Assert.That(skin.sharedMaterials.All(m => m != null), Is.True);

            var animator = prefab.GetComponent<Animator>();
            Assert.That(animator.avatar.isValid && animator.avatar.isHuman, Is.True);
            Assert.That(animator.runtimeAnimatorController, Is.Not.Null);
            foreach ((string prefix, string component) in new[] { ("Skirt", "SkirtMotion"), ("Cape", "CapeMotion") })
                Assert.That(prefab.GetComponent(component) != null, Is.EqualTo(prefab.GetComponentsInChildren<Transform>().Any(t => t.name == prefix + "01_1")), component);
        }
    }
}
