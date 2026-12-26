using System.IO;
using FourPillars.Core;
using FourPillars.Match;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FourPillars.EditorTools
{
    /// <summary>Creates the base scenes. Never overwrites a scene that already exists.</summary>
    public static class BaseScenes
    {
        public const string BootPath = "Assets/Scenes/" + SceneNames.Boot + ".unity";
        public const string MainMenuPath = "Assets/Scenes/" + SceneNames.MainMenu + ".unity";
        public const string MatchPath = "Assets/Scenes/" + SceneNames.Match + ".unity";
        public const string ArenaPath = "Assets/Scenes/Arenas/" + SceneNames.ArenaFourPillars + ".unity";

        private static readonly string[] SandboxPaths =
        {
            "Assets/Scenes/Sandbox/Sandbox_Eze.unity",
            "Assets/Scenes/Sandbox/Sandbox_Seba.unity",
        };

        [MenuItem("Four Pillars/Open Match + Arena")]
        public static void OpenMatchWithArena()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(MatchPath, OpenSceneMode.Single);
            SceneManager.SetActiveScene(EditorSceneManager.OpenScene(ArenaPath, OpenSceneMode.Additive));
        }

        [MenuItem("Four Pillars/Setup/Create Missing Scenes")]
        public static void CreateMissing()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            Create(BootPath, () => new GameObject("BootLoader").AddComponent<BootLoader>());
            Create(MainMenuPath, () => AddCamera(new Vector3(0f, 1f, -10f), Quaternion.identity));
            Create(MatchPath, () =>
            {
                AddCamera(new Vector3(0f, 28f, -46f), Quaternion.Euler(32f, 0f, 0f));
                new GameObject("ArenaLoader").AddComponent<ArenaLoader>();
            });
            Create(ArenaPath, BuildArenaPlaceholder);
            foreach (string path in SandboxPaths)
            {
                Create(path, () =>
                {
                    AddCamera(new Vector3(0f, 3f, -8f), Quaternion.Euler(12f, 0f, 0f));
                    AddSun();
                });
            }

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(BootPath, true),
                new EditorBuildSettingsScene(MainMenuPath, true),
                new EditorBuildSettingsScene(MatchPath, true),
                new EditorBuildSettingsScene(ArenaPath, true),
            };
            AssetDatabase.SaveAssets();
        }

        private static void Create(string path, System.Action build)
        {
            if (File.Exists(path)) return;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            build();
            EditorSceneManager.SaveScene(scene, path);
        }

        private static void AddCamera(Vector3 position, Quaternion rotation)
        {
            var camera = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)) { tag = "MainCamera" };
            camera.transform.SetPositionAndRotation(position, rotation);
        }

        private static void AddSun()
        {
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color32(0xFF, 0xD9, 0xA0, 0xFF);
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(35f, -30f, 0f);
        }

        // Sizes, positions and names come from the programming manual, section 10.
        private static void BuildArenaPlaceholder()
        {
            AddSun();
            Transform root = new GameObject("Greybox").transform;

            GameObject floor = AddBlock(root, "Arena_Floor", new Vector3(0f, -0.5f, 0f), new Vector3(46f, 1f, 64f));
            floor.isStatic = true;

            Vector2[] pillars = { new(-10f, -9f), new(10f, -9f), new(10f, 9f), new(-10f, 9f) };
            for (int i = 0; i < pillars.Length; i++)
            {
                GameObject pillar = AddBlock(root, $"Arena_Pillar_{i + 1:00}",
                    new Vector3(pillars[i].x, 3.5f, pillars[i].y), new Vector3(3.2f, 7f, 3.2f));
                pillar.layer = LayerMask.NameToLayer("LoSBlocker");
                pillar.isStatic = true;
            }
        }

        private static GameObject AddBlock(Transform parent, string name, Vector3 position, Vector3 size)
        {
            GameObject block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            block.name = name;
            block.transform.SetParent(parent);
            block.transform.position = position;
            block.transform.localScale = size;
            return block;
        }
    }
}
