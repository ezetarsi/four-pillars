using FourPillars.Match;
using UnityEngine;
using UnityEngine.UI;

namespace FourPillars.UI
{
    /// <summary>Clock, score and Crimson Tide, the countdown and the result.</summary>
    public sealed class SeriesPanel
    {
        private const float StartNotice = 1.5f;
        private static readonly Vector2 ButtonSize = new Vector2(220f, 44f);

        private readonly PracticeSetup match;
        private readonly PlayerController player;
        private readonly SeriesRunner runner;
        private readonly Text clock, score, tide, notice, detail, result, again;
        private readonly GameObject ready, choose, final;
        private readonly TalentScreen talents;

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
            ready = HudStyle.Button(parent, "Listo (Enter)", middle, new Vector2(-115f, 150f), ButtonSize, Ready).gameObject;
            choose = HudStyle.Button(parent, "Talentos (N)", middle, new Vector2(115f, 150f), ButtonSize, ToggleTalents).gameObject;

            RectTransform panel = HudStyle.Framed(parent, "Result", middle, new Vector2(0f, 60f), new Vector2(520f, 220f));
            result = HudStyle.Label(HudStyle.Box(panel, "Title", top, new Vector2(0f, -70f), new Vector2(500f, 90f)), 36);
            HudStyle.Button(panel, "Revancha", new Vector2(0.5f, 0f), new Vector2(-125f, 50f), ButtonSize, () => match.PlayAgain(swapClasses: false));
            HudStyle.Button(panel, "Cambiar de clase", new Vector2(0.5f, 0f), new Vector2(125f, 50f), ButtonSize, () => match.PlayAgain(swapClasses: true));
            again = HudStyle.Label(HudStyle.Box(panel, "Again", new Vector2(0.5f, 0f), new Vector2(0f, 92f), new Vector2(500f, 24f)), 16, color: HudStyle.Warning);
            final = panel.gameObject;
            final.SetActive(false);
            talents = new TalentScreen(parent, match);
        }

        public void Update()
        {
            Series series = runner.Series;
            if (series == null) return;
            if (player.Controls.Ready.WasPressedThisFrame()) Ready();
            if (player.Controls.Talents.WasPressedThisFrame()) ToggleTalents();
            if (talents.IsOpen && !CanChoose) talents.Close();

            int mine = player.Fighter.Unit.Team, other = 3 - mine, seconds = Mathf.CeilToInt(series.TimeLeft);
            clock.text = series.Phase == SeriesPhase.Finished ? "Fin" : $"{seconds / 60}:{seconds % 60:00}";
            score.text = $"Vos {series.WinsOf(mine)} - {series.WinsOf(other)} Rival   Ronda {series.Round}";
            tide.text = match.World.Tide > 0f ? $"Marea Carmesí: -{match.World.Tide * 100f:0} % de curación" : "";

            bool counting = series.Phase == SeriesPhase.Preparation && seconds <= Series.Countdown;
            ready.SetActive(series.Phase == SeriesPhase.Adjust || (series.Phase == SeriesPhase.Preparation && !counting));
            choose.SetActive(CanChoose);
            final.SetActive(series.Phase == SeriesPhase.Finished);
            OnlineMatch online = OnlineMatch.Current;
            again.text = online == null ? "" : online.IsReady ? "Esperando al rival" : online.IsRivalReady ? "El rival quiere jugar otra" : "";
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
            if (online == null || !ready.activeSelf) return;
            if (online.IsReady) detail.text = "Listo. Falta el rival.";
            else if (online.IsRivalReady) detail.text = "El rival ya está listo.";
        }

        private void Ready() => runner.Ready();

        private bool CanChoose => runner.Series != null && (runner.Series.Phase == SeriesPhase.Preparation || runner.Series.Phase == SeriesPhase.Adjust);

        private void ToggleTalents()
        {
            if (talents.IsOpen) talents.Close();
            else if (CanChoose) talents.Open();
        }
    }
}
