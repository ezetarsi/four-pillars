using FourPillars.Combat;
using FourPillars.Match;
using FourPillars.Net;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace FourPillars.UI
{
    /// <summary>First screen: choose a class for the practice, play online, read the keys or leave. Positions are for 1920x1080.</summary>
    public sealed class MainMenu : MonoBehaviour
    {
        private const string Keys =
            "W y S: avanzar y retroceder      A y D: girar      Q y E: moverse de costado      Espacio: saltar\n" +
            "Botón derecho del mouse: girar la cámara y el personaje      Rueda: acercar o alejar\n" +
            "Tab o clic: elegir objetivo      1 a 6, R, F, C y V: habilidades      Shift + 1 a 6: segunda barra\n" +
            "G: Romper Cadenas      N: talentos      Enter: listo      Escape: cancelar o abrir el menú";

        private OnlinePanel online;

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
            HudStyle.Fill(HudStyle.Stretch(root, "Back"), HudStyle.Panel);
            var middle = new Vector2(0.5f, 0.5f);
            var size = new Vector2(420f, 64f);
            HudStyle.Label(HudStyle.Box(root, "Title", middle, new Vector2(0f, 300f), new Vector2(1200f, 110f)), 84).text = "Four Pillars";
            HudStyle.Label(HudStyle.Box(root, "Subtitle", middle, new Vector2(0f, 220f), new Vector2(1200f, 40f)), 24, color: HudStyle.Muted).text = "1v1";
            HudStyle.Button(root, "Practicar con Cazador", middle, new Vector2(0f, 110f), size, () => PracticeSetup.Play(HunterKit.ClassId, RogueKit.ClassId));
            HudStyle.Button(root, "Practicar con Pícaro", middle, new Vector2(0f, 30f), size, () => PracticeSetup.Play(RogueKit.ClassId, HunterKit.ClassId));
            HudStyle.Button(root, "Jugar online", middle, new Vector2(0f, -50f), size, () => online.Open());
            HudStyle.Button(root, "Salir", middle, new Vector2(0f, -130f), size, Application.Quit);
            Text keys = HudStyle.Label(HudStyle.Box(root, "Keys", middle, new Vector2(0f, -290f), new Vector2(1500f, 160f)), 22, color: HudStyle.Muted);
            keys.text = Keys;
            keys.lineSpacing = 1.4f;
            online = new OnlinePanel(root);
            string notice = NetMatch.TakeNotice();
            if (notice != null) online.Open(notice);
        }
    }
}
