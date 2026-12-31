using System;
using UnityEngine;
using UnityEngine.UI;

namespace FourPillars.UI
{
    /// <summary>Offers the new version once per run of the game, over the first page of the menu.</summary>
    public sealed class UpdatePanel : MonoBehaviour
    {
        // The key comes from "Actualización al abrir el juego" in the project page.
        private const string Address = "https://projects.ezetarsi.com.ar/actualizar/CGgHWxKwizi9jnd7FUeobg";

        private static readonly Vector2 Middle = new Vector2(0.5f, 0.5f), Top = new Vector2(0.5f, 1f), Bottom = new Vector2(0.5f, 0f);
        private static bool offered;

        private GameUpdater updater;
        private Func<bool> free;
        private GameObject panel, track;
        private Text title, note, status;
        private UiButton accept, later;
        private Bar bar;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => offered = false;

        /// <param name="free">Whether the menu is on its first page. The offer waits for it.</param>
        public static UpdatePanel Create(Transform parent, Func<bool> free)
        {
            UpdatePanel panel = HudStyle.Stretch(parent, "Update").gameObject.AddComponent<UpdatePanel>();
            panel.free = free;
            panel.Build();
            return panel;
        }

        private void Build()
        {
            RectTransform root = HudStyle.Stretch(transform, "Panel");
            panel = root.gameObject;
            HudStyle.Fill(root, new Color(0f, 0f, 0f, 0.65f), clickable: true);
            RectTransform box = HudStyle.Framed(root, "Box", Middle, Vector2.zero, new Vector2(980f, 620f));
            title = HudStyle.Title(HudStyle.Box(box, "Title", Top, new Vector2(0f, -85f), new Vector2(860f, 60f)), 42);
            note = Wrapped(HudStyle.Label(HudStyle.Box(box, "Note", Middle, new Vector2(0f, 35f), new Vector2(800f, 250f)), 24, TextAnchor.UpperLeft, HudStyle.Muted));
            status = Wrapped(HudStyle.Label(HudStyle.Box(box, "Status", Bottom, new Vector2(0f, 180f), new Vector2(800f, 70f)), 25));
            RectTransform line = HudStyle.Box(box, "Progress", Bottom, new Vector2(0f, 95f), new Vector2(700f, 30f));
            track = line.gameObject;
            HudStyle.Fill(line, HudStyle.Idle);
            bar = new Bar(line, "Fill", HudStyle.Teal);
            accept = HudStyle.Button(box, "Actualizar", Bottom, new Vector2(-190f, 95f), new Vector2(340f, 76f), () => updater.Download());
            accept.Look = ButtonLook.Selected;
            later = HudStyle.Button(box, "Ahora no", Bottom, new Vector2(190f, 95f), new Vector2(340f, 76f), Close);
            later.Look = ButtonLook.Quiet;
            panel.SetActive(false);

            updater = gameObject.AddComponent<GameUpdater>();
            updater.Changed += Show;
            if (!offered) updater.Check(Address);
        }

        private static Text Wrapped(Text text)
        {
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            return text;
        }

        private void Close() => panel.SetActive(false);

        private void Show()
        {
            GameUpdater.Step step = updater.State;
            if (step == GameUpdater.Step.Offered)
            {
                title.text = "Versión nueva: " + updater.Offer.version;
                note.text = GameUpdater.PlainNote(updater.Offer.nota, 7, 480);
                status.text = "Se baja solo lo que cambió: " + GameUpdater.Weight(updater.Offer.bytes) + ".";
            }
            else if (step == GameUpdater.Step.Ready)
            {
                status.text = "Listo. El juego se cierra y en unos segundos vuelve a abrirse.";
                bar.Set(0f, 1f);
            }
            else if (step == GameUpdater.Step.Failed)
            {
                status.text = updater.Problem;
                accept.transform.Find("Label").GetComponent<Text>().text = "Reintentar";
            }
            bool busy = step == GameUpdater.Step.Downloading || step == GameUpdater.Step.Ready;
            track.SetActive(busy);
            accept.gameObject.SetActive(!busy);
            later.gameObject.SetActive(!busy);
        }

        private void Update()
        {
            if (!offered && updater.State == GameUpdater.Step.Offered && free())
            {
                offered = true;
                panel.SetActive(true);
            }
            if (updater.State != GameUpdater.Step.Downloading) return;
            status.text = $"Bajando... {Mathf.FloorToInt(updater.Progress * 100f)} %";
            bar.Set(0f, updater.Progress);
        }
    }
}
