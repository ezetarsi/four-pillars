using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace FourPillars.Tests
{
    public sealed class ProjectSetupTests
    {
        [Test]
        public void UrpIsTheActivePipeline()
        {
            Assert.That(GraphicsSettings.currentRenderPipeline, Is.Not.Null);
            Assert.That(GraphicsSettings.currentRenderPipeline.GetType().Name, Is.EqualTo("UniversalRenderPipelineAsset"));
        }

        [Test]
        public void LineOfSightLayerExists() => Assert.That(LayerMask.NameToLayer("LoSBlocker"), Is.EqualTo(6));

        [Test]
        public void EveryBuildSceneExists()
        {
            Assert.That(EditorBuildSettings.scenes, Is.Not.Empty);
            string[] missing = EditorBuildSettings.scenes.Select(s => s.path)
                .Where(p => AssetDatabase.LoadAssetAtPath<SceneAsset>(p) == null).ToArray();
            Assert.That(missing, Is.Empty);
        }
    }
}
