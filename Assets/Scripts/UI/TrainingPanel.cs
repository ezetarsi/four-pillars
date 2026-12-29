using FourPillars.Match;
using UnityEngine;

namespace FourPillars.UI
{
    /// <summary>What there is on top of the screen when training, in place of the clock and the score.</summary>
    public sealed class TrainingPanel
    {
        private readonly PlayerController player;
        private readonly TalentScreen talents;

        public TrainingPanel(Transform parent, PracticeSetup match, PlayerController player)
        {
            this.player = player;
            var top = new Vector2(0.5f, 1f);
            var size = new Vector2(160f, 40f);
            RectTransform box = HudStyle.Framed(parent, "Training", top, new Vector2(0f, -66f), new Vector2(380f, 96f));
            HudStyle.Title(HudStyle.Box(box, "Title", top, new Vector2(0f, -24f), new Vector2(360f, 30f)), 22).text = "Campo de práctica";
            HudStyle.Button(box, "Reiniciar", top, new Vector2(-88f, -66f), size, match.RestartTraining);
            HudStyle.Button(box, "Talentos (N)", top, new Vector2(88f, -66f), size, ToggleTalents);
            talents = new TalentScreen(parent, match);
        }

        public void Update()
        {
            if (player.Controls.Talents.WasPressedThisFrame()) ToggleTalents();
        }

        private void ToggleTalents()
        {
            if (talents.IsOpen) talents.Close();
            else talents.Open();
        }
    }
}
