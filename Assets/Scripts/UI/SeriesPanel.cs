using FourPillars.Match;
using UnityEngine;
using UnityEngine.UI;

namespace FourPillars.UI
{
    /// <summary>Clock, score and Crimson Tide, the countdown and the result.</summary>
    public sealed class SeriesPanel
    {
        private const float StartNotice = 1.5f;

        private readonly PracticeSetup match;
        private readonly PlayerController player;
        private readonly SeriesRunner runner;
        private readonly Text clock, score, tide, notice, detail, result;
        private readonly GameObject ready, final;

        public SeriesPanel(Transform parent, PracticeSetup match, PlayerController player)
        {
            this.match = match;
            this.player = player;
            runner = match.GetComponent<SeriesRunner>();
            var top = new Vector2(0.5f, 1f);
            var middle = new Vector2(0.5f, 0.5f);

            RectTransform box = HudStyle.Framed(parent, "Clock", top, new Vector2(0f, -56f), new Vector2(260f, 72f));
            clock = HudStyle.Label(HudStyle.Box(box, "Time", top, new Vector2(0f, -22f), new Vector2(250f, 34f)), 30);
            score = HudStyle.Label(HudStyle.Box(box, "Score", top, new Vector2(0f, -52f), new Vector2(250f, 22f)), 16, color: HudStyle.Muted);
            tide = HudStyle.Label(HudStyle.Box(parent, "Tide", top, new Vector2(0f, -108f), new Vector2(400f, 24f)), 18, color: HudStyle.Enemy);

            notice = HudStyle.Label(HudStyle.Box(parent, "Notice", middle, new Vector2(0f, 250f), new Vector2(900f, 90f)), 64);
            detail = HudStyle.Label(HudStyle.Box(parent, "Detail", middle, new Vector2(0f, 200f), new Vector2(900f, 30f)), 20, color: HudStyle.Muted);
            ready = Button(parent, "Listo (Enter)", middle, new Vector2(0f, 150f), Ready);

            RectTransform panel = HudStyle.Framed(parent, "Result", middle, new Vector2(0f, 60f), new Vector2(520f, 220f));
            result = HudStyle.Label(HudStyle.Box(panel, "Title", top, new Vector2(0f, -70f), new Vector2(500f, 90f)), 36);
            Button(panel, "Revancha", new Vector2(0.5f, 0f), new Vector2(-125f, 50f), () => match.PlayAgain(swapClasses: false));
            Button(panel, "Cambiar de clase", new Vector2(0.5f, 0f), new Vector2(125f, 50f), () => match.PlayAgain(swapClasses: true));
            final = panel.gameObject;
            final.SetActive(false);
        }

        public void Update()
        {
            Series series = runner.Series;
            if (series == null) return;
            if (player.Controls.Ready.WasPressedThisFrame()) Ready();

            int mine = player.Fighter.Unit.Team, other = 3 - mine, seconds = Mathf.CeilToInt(series.TimeLeft);
            clock.text = series.Phase == SeriesPhase.Finished ? "Fin" : $"{seconds / 60}:{seconds % 60:00}";
            score.text = $"Vos {series.WinsOf(mine)} - {series.WinsOf(other)} Rival   Ronda {series.Round}";
            tide.text = match.World.Tide > 0f ? $"Marea Carmesí: -{match.World.Tide * 100f:0} % de curación" : "";

            bool counting = series.Phase == SeriesPhase.Preparation && seconds <= Series.Countdown;
            ready.SetActive(series.Phase == SeriesPhase.Adjust || (series.Phase == SeriesPhase.Preparation && !counting));
            final.SetActive(series.Phase == SeriesPhase.Finished);
            string won = series.LastWinner == mine ? "Ganaste" : "Perdiste";
            detail.text = "";
            switch (series.Phase)
            {
                case SeriesPhase.Preparation:
                    notice.text = counting ? seconds.ToString() : "Preparate";
                    if (!counting) detail.text = "Podés usar habilidades sobre vos. La reja se abre al terminar la cuenta.";
                    break;
                case SeriesPhase.Combat:
                    notice.text = series.Rules.Round - series.TimeLeft < StartNotice ? "¡A pelear!" : "";
                    break;
                case SeriesPhase.RoundEnd:
                    notice.text = series.LastWinner == 0 ? "Empate: se repite" : won + " la ronda";
                    break;
                case SeriesPhase.Adjust:
                    notice.text = "";
                    detail.text = "La próxima ronda empieza enseguida.";
                    break;
                case SeriesPhase.Finished:
                    notice.text = "";
                    result.text = $"{won} la serie\n{series.WinsOf(mine)} a {series.WinsOf(other)}";
                    break;
            }
        }

        private void Ready() => runner.Series?.Ready();

        private static GameObject Button(Transform parent, string text, Vector2 anchor, Vector2 position, UnityEngine.Events.UnityAction action)
        {
            RectTransform root = HudStyle.Box(parent, text, anchor, position, new Vector2(220f, 44f));
            HudStyle.Fill(root, HudStyle.Teal, clickable: true);
            HudStyle.Label(HudStyle.Stretch(root, "Label"), 18).text = text;
            Button button = root.gameObject.AddComponent<Button>();
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(action);
            return root.gameObject;
        }
    }
}
