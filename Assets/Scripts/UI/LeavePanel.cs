using FourPillars.Core;
using FourPillars.Match;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FourPillars.UI
{
    /// <summary>Way out of a match. The fight goes on behind it.</summary>
    public sealed class LeavePanel
    {
        private readonly GameObject panel;

        public bool IsOpen => panel.activeSelf;

        public LeavePanel(Transform parent)
        {
            var top = new Vector2(0.5f, 1f);
            HudStyle.Button(parent, "Menú (Esc)", new Vector2(1f, 1f), new Vector2(-90f, -36f), new Vector2(140f, 40f), Toggle);
            RectTransform box = HudStyle.Framed(parent, "Leave", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(360f, 230f));
            var size = new Vector2(300f, 48f);
            HudStyle.Button(box, "Seguir jugando", top, new Vector2(0f, -50f), size, Toggle);
            HudStyle.Button(box, "Volver al menú", top, new Vector2(0f, -115f), size, Leave);
            HudStyle.Button(box, "Salir del juego", top, new Vector2(0f, -180f), size, Application.Quit);
            panel = box.gameObject;
            panel.SetActive(false);
        }

        private static void Leave()
        {
            if (OnlineMatch.Current != null) OnlineMatch.Current.Leave();
            SceneManager.LoadScene(SceneNames.MainMenu);
        }

        public void Toggle() => panel.SetActive(!IsOpen);
    }
}
