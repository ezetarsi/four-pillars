using FourPillars.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FourPillars.Match
{
    /// <summary>First scene of the build. Moves on to the main menu.</summary>
    public sealed class BootLoader : MonoBehaviour
    {
        private void Start()
        {
            Debug.Log($"Balance {GameBalance.Current.Version}");
            SceneManager.LoadScene(SceneNames.MainMenu);
        }
    }
}
