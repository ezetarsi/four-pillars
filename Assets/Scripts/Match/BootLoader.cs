using FourPillars.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FourPillars.Match
{
    /// <summary>First scene of the build. Moves on to the main menu.</summary>
    public sealed class BootLoader : MonoBehaviour
    {
        private void Start() => SceneManager.LoadScene(SceneNames.MainMenu);
    }
}
