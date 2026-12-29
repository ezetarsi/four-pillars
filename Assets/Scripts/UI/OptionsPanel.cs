using System;
using System.Collections.Generic;
using FourPillars.Match;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UI;

namespace FourPillars.UI
{
    /// <summary>Screen and keys. Every change is saved at once.</summary>
    public sealed class OptionsPanel : MonoBehaviour
    {
        private const int RowsPerColumn = 14;
        private const float RowHeight = 38f;

        private static readonly Vector2 Top = new Vector2(0.5f, 1f);

        private readonly Dictionary<string, Text> keys = new Dictionary<string, Text>();
        private GameObject screenPage, keysPage;
        private UiButton screenTab, keysTab;
        private Text help, fullscreen, size, sync, limit;
        private Action closed;
        private Vector2Int chosenSize;
        private string waiting;

        public static OptionsPanel Create(Transform parent, Action closed)
        {
            RectTransform root = MenuPage.Create(parent, "Options");
            OptionsPanel panel = root.gameObject.AddComponent<OptionsPanel>();
            panel.closed = closed;
            panel.Build(root);
            root.gameObject.SetActive(false);
            return panel;
        }

        public void Open()
        {
            gameObject.SetActive(true);
            chosenSize = new Vector2Int(Screen.width, Screen.height);
            ShowPage(screenPage);
        }

        private void Build(RectTransform root)
        {
            RectTransform box = HudStyle.Framed(root, "Box", MainMenu.Side, new Vector2(500f, -90f), new Vector2(820f, 800f));
            screenTab = HudStyle.Button(box, "Pantalla", Top, new Vector2(-150f, -62f), new Vector2(280f, 66f), () => ShowPage(screenPage));
            keysTab = HudStyle.Button(box, "Teclas", Top, new Vector2(150f, -62f), new Vector2(280f, 66f), () => ShowPage(keysPage));

            RectTransform display = HudStyle.Stretch(box, "Screen");
            screenPage = display.gameObject;
            fullscreen = Row(display, "Pantalla completa", 0, _ => Resize(chosenSize, !Screen.fullScreen));
            size = Row(display, "Resolución", 1, step => Resize(Next(DisplayOptions.Sizes, chosenSize, step), Screen.fullScreen));
            sync = Row(display, "Sincronización vertical", 2, _ => DisplayOptions.Sync = !DisplayOptions.Sync);
            limit = Row(display, "Cuadros por segundo", 3, step => DisplayOptions.Limit = Next(DisplayOptions.Limits, DisplayOptions.Limit, step));

            RectTransform list = HudStyle.Stretch(box, "Keys");
            keysPage = list.gameObject;
            int index = 0;
            foreach (string action in KeyBindings.Actions) KeyRow(list, action, index++);
            HudStyle.Button(list, "Teclas originales", Top, new Vector2(-150f, -738f), new Vector2(280f, 62f), ResetKeys).Look = ButtonLook.Quiet;

            help = HudStyle.Label(HudStyle.Box(box, "Help", Top, new Vector2(0f, -672f), new Vector2(740f, 44f)), 18, color: HudStyle.Muted);
            help.horizontalOverflow = HorizontalWrapMode.Wrap;
            HudStyle.Button(box, "Volver", Top, new Vector2(150f, -738f), new Vector2(280f, 62f), Close).Look = ButtonLook.Quiet;
        }

        private Text Row(Transform parent, string name, int row, Action<int> change)
        {
            float y = -180f - row * 84f;
            HudStyle.Label(HudStyle.Box(parent, name, Top, new Vector2(-190f, y), new Vector2(340f, 40f)), 26, TextAnchor.MiddleLeft).text = name;
            Text value = HudStyle.Number(HudStyle.Box(parent, name + " value", Top, new Vector2(195f, y), new Vector2(230f, 40f)), 24, color: HudStyle.Warning);
            void Change(int step)
            {
                change(step);
                Refresh();
            }
            HudStyle.Button(parent, "<", Top, new Vector2(50f, y), Vector2.one * 48f, () => Change(-1));
            HudStyle.Button(parent, ">", Top, new Vector2(340f, y), Vector2.one * 48f, () => Change(1));
            return value;
        }

        private void KeyRow(Transform parent, string action, int index)
        {
            float x = index / RowsPerColumn == 0 ? -195f : 195f, y = -132f - index % RowsPerColumn * RowHeight;
            HudStyle.Number(HudStyle.Box(parent, action + " name", Top, new Vector2(x - 70f, y), new Vector2(220f, 30f)), 19, TextAnchor.MiddleLeft).text = NameOf(action);
            UiButton button = HudStyle.Button(parent, action, Top, new Vector2(x + 110f, y), new Vector2(150f, 34f), () => Listen(action));
            // A plain plate: twenty-seven stone buttons would be too much.
            button.UsePlate();
            button.Look = ButtonLook.Quiet;
            keys[action] = button.transform.Find("Label").GetComponent<Text>();
        }

        private static string NameOf(string action)
        {
            switch (action)
            {
                case "Forward": return "Avanzar";
                case "Back": return "Retroceder";
                case "TurnLeft": return "Girar a la izquierda";
                case "TurnRight": return "Girar a la derecha";
                case "StrafeLeft": return "Paso a la izquierda";
                case "StrafeRight": return "Paso a la derecha";
                case "Jump": return "Saltar";
                case "AutoRun": return "Correr solo";
                case "NextTarget": return "Objetivo siguiente";
                case "PreviousTarget": return "Objetivo anterior";
                case "BreakFree": return "Romper Cadenas";
            }
            int slot = int.Parse(action.Substring("Slot".Length));
            return slot <= ActionBar.MainSlots ? $"Habilidad {slot}" : $"Segunda barra {slot - ActionBar.MainSlots}";
        }

        private void ShowPage(GameObject page)
        {
            waiting = null;
            screenPage.SetActive(page == screenPage);
            keysPage.SetActive(page == keysPage);
            screenTab.Look = page == screenPage ? ButtonLook.Selected : ButtonLook.Quiet;
            keysTab.Look = page == keysPage ? ButtonLook.Selected : ButtonLook.Quiet;
            help.text = page == keysPage ? "Botón derecho del mouse: girar. Rueda: acercar. Enter: listo. N: talentos. P: habilidades. Escape: cancelar." : "";
            Refresh();
        }

        private void Refresh()
        {
            fullscreen.text = Screen.fullScreen ? "Sí" : "No";
            size.text = $"{chosenSize.x} x {chosenSize.y}";
            sync.text = DisplayOptions.Sync ? "Sí" : "No";
            limit.text = DisplayOptions.Sync ? "Los del monitor" : DisplayOptions.Limit == 0 ? "Sin límite" : DisplayOptions.Limit.ToString();
            using (var controls = new GameControls())
            {
                foreach (KeyValuePair<string, Text> key in keys)
                {
                    key.Value.text = key.Key == waiting ? "..." : HudText.KeyOf(controls.Find(key.Key));
                    key.Value.color = key.Key == waiting ? HudStyle.Warning : HudStyle.Text;
                }
            }
        }

        private void Resize(Vector2Int to, bool full)
        {
            chosenSize = to;
            Screen.SetResolution(to.x, to.y, full ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
        }

        private static T Next<T>(IReadOnlyList<T> all, T now, int step)
        {
            int index = 0;
            for (int i = 0; i < all.Count; i++) if (all[i].Equals(now)) index = i;
            return all[(index + step + all.Count) % all.Count];
        }

        private void ResetKeys()
        {
            waiting = null;
            KeyBindings.Reset();
            help.text = "Volvieron las teclas originales.";
            Refresh();
        }

        private void Listen(string action)
        {
            waiting = action;
            help.text = $"Apretá la tecla nueva para {NameOf(action)}. Escape la deja como está.";
            Refresh();
        }

        private void Update()
        {
            // Screen.fullScreen changes at the end of the frame.
            if (screenPage.activeSelf) fullscreen.text = Screen.fullScreen ? "Sí" : "No";
            string pressed = PressedKey();
            if (pressed == null) return;
            if (waiting != null) Assign(pressed);
            else if (pressed == "escape") Close();
        }

        /// <summary>The key goes to the action that was waiting for one.</summary>
        public void Assign(string key)
        {
            if (waiting == null) return;
            if (key != "escape" && !KeyBindings.Set(waiting, key))
            {
                help.text = "Esa tecla ya abre otra cosa. Probá con otra.";
                return;
            }
            help.text = "";
            waiting = null;
            Refresh();
        }

        private static string PressedKey()
        {
            Mouse mouse = Mouse.current;
            if (mouse != null && mouse.forwardButton.wasPressedThisFrame) return "mouse/forwardButton";
            if (mouse != null && mouse.backButton.wasPressedThisFrame) return "mouse/backButton";
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null || !keyboard.anyKey.wasPressedThisFrame) return null;
            foreach (KeyControl key in keyboard.allKeys)
            {
                if (key == null || !key.wasPressedThisFrame || IsModifier(key.keyCode)) continue;
                return keyboard.shiftKey.isPressed ? KeyBindings.Shift + key.name : key.name;
            }
            return null;
        }

        private static bool IsModifier(Key key) => key >= Key.LeftShift && key <= Key.RightMeta;

        private void Close()
        {
            waiting = null;
            gameObject.SetActive(false);
            closed();
        }
    }
}
