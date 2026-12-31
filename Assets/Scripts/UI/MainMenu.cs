using FourPillars.Combat;
using FourPillars.Match;
using FourPillars.Net;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace FourPillars.UI
{
    /// <summary>First screen: play online, practice with a class, change the options or leave. Positions are for 1920x1080.</summary>
    public sealed class MainMenu : MonoBehaviour
    {
        /// <summary>The column of the menu, from the middle of the left side.</summary>
        public static readonly Vector2 Side = new Vector2(0f, 0.5f);

        private const float FadeSeconds = 0.7f;

        [SerializeField] private Sprite background;
        [SerializeField] private Sprite logo;
        [SerializeField] private Sprite hunter;
        [SerializeField] private Sprite rogue;

        private MenuBackdrop backdrop;
        private GameObject home, practice;
        private UiButton againstMachine, withDummies;
        private Text practiceNote;
        private bool training;
        private OnlinePanel online;
        private OptionsPanel options;
        private Image curtain;
        private float openedAt;

        private void Awake()
        {
            new GameObject("EventSystem", typeof(EventSystem)).AddComponent<InputSystemUIInputModule>().AssignDefaultActions();

            var canvas = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster)).GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;

            Transform root = canvas.transform;
            backdrop = MenuBackdrop.Create(root, background, hunter, rogue);
            Image shade = HudStyle.Fill(HudStyle.Box(root, "Shade", Side, new Vector2(520f, 0f), new Vector2(1040f, 1200f)), new Color(0.06f, 0.07f, 0.17f, 0.93f));
            shade.sprite = UiTheme.Current.Shade;
            HudStyle.Picture(root, "Logo", new Vector2(0f, 1f), new Vector2(450f, -140f), new Vector2(720f, 100f), logo);

            RectTransform first = MenuPage.Create(root, "Home");
            home = first.gameObject;
            HudStyle.Button(first, "Jugar online", Side, new Vector2(340f, 130f), new Vector2(480f, 92f), () => OpenOnline()).Look = ButtonLook.Selected;
            HudStyle.Button(first, "Practicar", Side, new Vector2(340f, 20f), new Vector2(480f, 92f), () => Show(practice));
            HudStyle.Button(first, "Opciones", Side, new Vector2(340f, -90f), new Vector2(480f, 92f), OpenOptions).Look = ButtonLook.Quiet;
            HudStyle.Button(first, "Salir", Side, new Vector2(340f, -200f), new Vector2(480f, 92f), Application.Quit).Look = ButtonLook.Quiet;

            RectTransform second = MenuPage.Create(root, "Practice");
            practice = second.gameObject;
            HudStyle.Title(HudStyle.Box(second, "Choose", Side, new Vector2(380f, 290f), new Vector2(560f, 50f)), 40).text = "Elegí tu personaje";
            againstMachine = HudStyle.Button(second, "Contra la máquina", Side, new Vector2(235f, 215f), new Vector2(284f, 62f), () => Train(false));
            withDummies = HudStyle.Button(second, "Campo de práctica", Side, new Vector2(527f, 215f), new Vector2(284f, 62f), () => Train(true));
            practiceNote = HudStyle.Label(HudStyle.Box(second, "Note", Side, new Vector2(380f, 160f), new Vector2(580f, 30f)), 20, color: HudStyle.Muted);
            Train(false);
            Card(second, HunterKit.ClassId, RogueKit.ClassId, "Cazador", "Arco, trampas y un sabueso\nque pelea con vos", 50f);
            Card(second, RogueKit.ClassId, HunterKit.ClassId, "Pícaro", "Dagas, sigilo y golpes\npor la espalda", -130f);
            HudStyle.Button(second, "Volver", Side, new Vector2(380f, -270f), new Vector2(280f, 70f), Home).Look = ButtonLook.Quiet;

            online = new OnlinePanel(root, backdrop.Focus, Home);
            options = OptionsPanel.Create(root, Home);
            UpdatePanel.Create(root, () => home.activeSelf);

            curtain = HudStyle.Fill(HudStyle.Stretch(root, "Curtain"), Color.black);
            openedAt = Time.unscaledTime;
            Home();
            string notice = NetMatch.TakeNotice();
            if (notice != null) OpenOnline(notice);
        }

        private void Update()
        {
            float left = 1f - (Time.unscaledTime - openedAt) / FadeSeconds;
            curtain.enabled = left > 0f;
            curtain.color = new Color(0f, 0f, 0f, left);
        }

        private void Card(Transform parent, string classId, string rivalId, string name, string about, float y)
        {
            UiButton card = HudStyle.Button(parent, "Practicar con " + name, Side, new Vector2(380f, y), new Vector2(580f, 160f), () =>
            {
                if (training) PracticeSetup.Train(classId, rivalId);
                else PracticeSetup.Play(classId, rivalId);
            });
            card.Look = ButtonLook.Quiet;
            card.Pointed += inside => backdrop.Focus(inside ? classId : null);
            Transform root = card.transform;
            HudStyle.Picture(root, "Emblem", Side, new Vector2(118f, 0f), Vector2.one * 122f, UiTheme.Current.EmblemOf(classId));
            Text title = root.Find("Label").GetComponent<Text>();
            title.text = name;
            title.alignment = TextAnchor.MiddleLeft;
            title.rectTransform.offsetMin = new Vector2(200f, 54f);
            HudStyle.Label(HudStyle.Box(root, "About", Side, new Vector2(370f, -24f), new Vector2(340f, 60f)), 21, TextAnchor.MiddleLeft, HudStyle.Muted).text = about;
        }

        private void Train(bool dummies)
        {
            training = dummies;
            againstMachine.Look = dummies ? ButtonLook.Quiet : ButtonLook.Selected;
            withDummies.Look = dummies ? ButtonLook.Selected : ButtonLook.Quiet;
            practiceNote.text = dummies ? "Muñecos solos y en grupo, sin reloj ni rival" : "Una serie al mejor de tres";
        }

        private void Show(GameObject page)
        {
            home.SetActive(page == home);
            practice.SetActive(page == practice);
            if (page != null) backdrop.Focus(null);
        }

        private void Home() => Show(home);

        private void OpenOnline(string message = null)
        {
            Show(null);
            online.Open(message);
        }

        private void OpenOptions()
        {
            Show(null);
            options.Open();
        }
    }
}
