using FourPillars.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FourPillars.Match
{
    /// <summary>
    /// Loads the arena on top of the Match scene, so gameplay and scenery live in separate files.
    /// The arena becomes the active scene because it owns the lighting settings.
    /// </summary>
    public sealed class ArenaLoader : MonoBehaviour
    {
        [SerializeField] private string arenaScene = SceneNames.ArenaFourPillars;

        private void Start()
        {
            Scene arena = SceneManager.GetSceneByName(arenaScene);
            if (arena.isLoaded)
            {
                SceneManager.SetActiveScene(arena);
                return;
            }

            SceneManager.LoadSceneAsync(arenaScene, LoadSceneMode.Additive).completed +=
                _ => SceneManager.SetActiveScene(SceneManager.GetSceneByName(arenaScene));
        }
    }
}
