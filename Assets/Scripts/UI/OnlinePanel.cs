using System;
using FourPillars.Combat;
using FourPillars.Net;
using UnityEngine;
using UnityEngine.UI;

namespace FourPillars.UI
{
    /// <summary>Creates a match and shows its code, or enters one with it.</summary>
    public sealed class OnlinePanel
    {
        private const int CodeLength = 6;

        private readonly GameObject panel, choices, waiting;
        private readonly UiButton hunter, rogue;
        private readonly Text status, code;
        private readonly InputField typed;
        private readonly Action<string> focus;
        private readonly Action closed;

        private string classId = HunterKit.ClassId;
        private NetMatch room;

        /// <param name="focus">Shows the chosen class behind the panel.</param>
        /// <param name="closed">When the player goes back.</param>
        public OnlinePanel(Transform parent, Action<string> focus, Action closed)
        {
            this.focus = focus;
            this.closed = closed;
            var top = new Vector2(0.5f, 1f);
            RectTransform back = MenuPage.Create(parent, "Online");
            panel = back.gameObject;
            RectTransform box = HudStyle.Framed(back, "Room", MainMenu.Side, new Vector2(440f, -80f), new Vector2(680f, 620f));
            HudStyle.Title(HudStyle.Box(box, "OnlineTitle", top, new Vector2(0f, -58f), new Vector2(600f, 44f)), 40).text = "Jugar online";
            status = HudStyle.Label(HudStyle.Box(box, "OnlineStatus", top, new Vector2(0f, -474f), new Vector2(560f, 60f)), 20, color: HudStyle.Warning);
            status.horizontalOverflow = HorizontalWrapMode.Wrap;

            RectTransform first = HudStyle.Stretch(box, "Choices");
            choices = first.gameObject;
            var half = new Vector2(280f, 70f);
            hunter = ClassButton(first, "Cazador", HunterKit.ClassId, -148f);
            rogue = ClassButton(first, "Pícaro", RogueKit.ClassId, 148f);
            HudStyle.Button(first, "Crear partida", top, new Vector2(0f, -258f), new Vector2(576f, 78f), Create);
            HudStyle.Label(HudStyle.Box(first, "Or", top, new Vector2(0f, -326f), new Vector2(520f, 30f)), 20, color: HudStyle.Muted).text = "o escribí el código de tu rival";
            typed = CodeField(first, top, new Vector2(-148f, -396f), new Vector2(270f, 62f));
            HudStyle.Button(first, "Entrar", top, new Vector2(148f, -396f), half, Join);

            RectTransform second = HudStyle.Stretch(box, "Waiting");
            waiting = second.gameObject;
            code = HudStyle.Number(HudStyle.Box(second, "Code", top, new Vector2(0f, -230f), new Vector2(560f, 110f)), 100);
            HudStyle.Button(second, "Copiar código", top, new Vector2(0f, -360f), new Vector2(340f, 70f), () => GUIUtility.systemCopyBuffer = code.text);

            HudStyle.Button(box, "Volver", top, new Vector2(0f, -555f), new Vector2(260f, 64f), Back).Look = ButtonLook.Quiet;
            Choose(classId);
            Show(connecting: false);
            panel.SetActive(false);
        }

        public void Open(string message = null)
        {
            panel.SetActive(true);
            status.text = message ?? "";
            focus(classId);
        }

        private UiButton ClassButton(Transform parent, string name, string id, float x)
        {
            UiButton button = HudStyle.Button(parent, name, new Vector2(0.5f, 1f), new Vector2(x, -150f), new Vector2(280f, 90f), () =>
            {
                Choose(id);
                focus(id);
            });
            HudStyle.Picture(button.transform, "Emblem", MainMenu.Side, new Vector2(66f, 0f), Vector2.one * 76f, UiTheme.Current.EmblemOf(id));
            ((RectTransform)button.transform.Find("Label")).offsetMin = new Vector2(80f, 0f);
            return button;
        }

        private void Choose(string id)
        {
            classId = id;
            hunter.Look = id == HunterKit.ClassId ? ButtonLook.Selected : ButtonLook.Quiet;
            rogue.Look = id == RogueKit.ClassId ? ButtonLook.Selected : ButtonLook.Quiet;
        }

        private async void Create()
        {
            NetMatch opened = OpenRoom("Creando la partida...");
            opened.Rejected += reason => status.text = "Alguien quiso entrar y no pudo. " + reason;
            string made = await opened.Create();
            if (made == null || room != opened || panel == null) return;
            code.text = made;
            status.text = "Pasale este código a tu rival. La partida empieza cuando entre.";
        }

        private async void Join()
        {
            string text = typed.text.Trim().ToUpperInvariant();
            if (text.Length != CodeLength)
            {
                status.text = $"El código tiene {CodeLength} letras y números.";
                return;
            }
            await OpenRoom("Entrando...").Join(text);
        }

        private NetMatch OpenRoom(string message)
        {
            NetMatch opened = room = NetMatch.Open(classId);
            opened.Failed += reason =>
            {
                if (room != opened || panel == null) return;
                room = null;
                Show(connecting: false);
                status.text = reason;
            };
            Show(connecting: true);
            status.text = message;
            return opened;
        }

        private void Back()
        {
            if (room == null)
            {
                panel.SetActive(false);
                closed();
            }
            else room.Leave();
            room = null;
            Show(connecting: false);
            status.text = "";
        }

        private void Show(bool connecting)
        {
            code.text = "";
            choices.SetActive(!connecting);
            waiting.SetActive(connecting);
        }

        private static InputField CodeField(Transform parent, Vector2 anchor, Vector2 position, Vector2 size)
        {
            RectTransform box = HudStyle.Box(parent, "CodeField", anchor, position, size);
            Image back = HudStyle.Plate(box, HudStyle.Idle, clickable: true);
            HudStyle.Ring(box, HudStyle.Copper);
            Text text = HudStyle.Number(HudStyle.Stretch(box, "Typed", 6f), 34);
            text.supportRichText = false;
            Text hint = HudStyle.Label(HudStyle.Stretch(box, "Hint", 6f), 20, color: HudStyle.Muted);
            hint.text = "Código";
            var field = box.gameObject.AddComponent<InputField>();
            field.targetGraphic = back;
            field.textComponent = text;
            field.placeholder = hint;
            field.characterLimit = CodeLength;
            field.characterValidation = InputField.CharacterValidation.Alphanumeric;
            return field;
        }
    }
}
