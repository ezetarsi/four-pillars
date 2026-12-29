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
        private readonly Image hunter, rogue;
        private readonly Text status, code;
        private readonly InputField typed;

        private string classId = HunterKit.ClassId;
        private NetMatch room;

        public OnlinePanel(Transform parent)
        {
            var top = new Vector2(0.5f, 1f);
            RectTransform back = HudStyle.Stretch(parent, "Online");
            HudStyle.Fill(back, HudStyle.Panel, clickable: true);
            panel = back.gameObject;
            RectTransform box = HudStyle.Framed(back, "Room", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(620f, 500f));
            HudStyle.Label(HudStyle.Box(box, "OnlineTitle", top, new Vector2(0f, -45f), new Vector2(560f, 44f)), 32).text = "Jugar online";
            status = HudStyle.Label(HudStyle.Box(box, "OnlineStatus", top, new Vector2(0f, -385f), new Vector2(560f, 60f)), 18, color: HudStyle.Warning);
            status.horizontalOverflow = HorizontalWrapMode.Wrap;

            RectTransform first = HudStyle.Stretch(box, "Choices");
            choices = first.gameObject;
            var half = new Vector2(250f, 56f);
            hunter = HudStyle.Button(first, "Cazador", top, new Vector2(-135f, -120f), half, () => Choose(HunterKit.ClassId));
            rogue = HudStyle.Button(first, "Pícaro", top, new Vector2(135f, -120f), half, () => Choose(RogueKit.ClassId));
            HudStyle.Button(first, "Crear partida", top, new Vector2(0f, -205f), new Vector2(520f, 56f), Create);
            HudStyle.Label(HudStyle.Box(first, "Or", top, new Vector2(0f, -258f), new Vector2(520f, 30f)), 18, color: HudStyle.Muted).text = "o escribí el código de tu rival";
            typed = CodeField(first, top, new Vector2(-135f, -310f), half);
            HudStyle.Button(first, "Entrar", top, new Vector2(135f, -310f), half, Join);

            RectTransform second = HudStyle.Stretch(box, "Waiting");
            waiting = second.gameObject;
            code = HudStyle.Label(HudStyle.Box(second, "Code", top, new Vector2(0f, -180f), new Vector2(560f, 90f)), 72);
            HudStyle.Button(second, "Copiar código", top, new Vector2(0f, -280f), half, () => GUIUtility.systemCopyBuffer = code.text);

            HudStyle.Button(box, "Volver", top, new Vector2(0f, -455f), half, Back);
            Choose(classId);
            Show(connecting: false);
            panel.SetActive(false);
        }

        public void Open(string message = null)
        {
            panel.SetActive(true);
            status.text = message ?? "";
        }

        private void Choose(string id)
        {
            classId = id;
            hunter.color = id == HunterKit.ClassId ? HudStyle.Copper : HudStyle.Idle;
            rogue.color = id == RogueKit.ClassId ? HudStyle.Copper : HudStyle.Idle;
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
            if (room == null) panel.SetActive(false);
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
            Image back = HudStyle.Fill(box, HudStyle.Idle, clickable: true);
            Text text = HudStyle.Label(HudStyle.Stretch(box, "Typed", 6f), 28);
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
