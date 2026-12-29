using System.Collections.Generic;
using FourPillars.Combat;
using FourPillars.Match;
using UnityEngine;
using UnityEngine.UI;

namespace FourPillars.UI
{
    /// <summary>Every ability of the player, to take them to the bars.</summary>
    public sealed class SpellBook
    {
        private const int Rows = 10;
        private const float RowHeight = 54f, ColumnWidth = 300f;

        private static readonly Vector2 Top = new Vector2(0.5f, 1f), Bottom = new Vector2(0.5f, 0f);

        private readonly PlayerController player;
        private readonly AbilityHand hand;
        private readonly AbilityTip tip;
        private readonly RectTransform root;
        private readonly Text lockLabel;
        private readonly List<GameObject> rows = new List<GameObject>();
        private IReadOnlyList<AbilityDefinition> shown;

        public bool IsOpen => root.gameObject.activeSelf;

        public SpellBook(Transform parent, PlayerController player, AbilityHand hand, AbilityTip tip)
        {
            this.player = player;
            this.hand = hand;
            this.tip = tip;
            HudStyle.Button(parent, "Habilidades (P)", new Vector2(1f, 1f), new Vector2(-260f, -36f), new Vector2(180f, 40f), Toggle);
            root = HudStyle.Framed(parent, "Abilities", new Vector2(0f, 0.5f), new Vector2(360f, 130f), new Vector2(660f, 760f));
            // Stops the clicks, so they do not reach the arena.
            root.GetComponent<Image>().raycastTarget = true;
            HudStyle.Title(HudStyle.Box(root, "Title", Top, new Vector2(0f, -40f), new Vector2(400f, 40f)), 28).text = "Habilidades";
            Text help = HudStyle.Label(HudStyle.Box(root, "Help", Bottom, new Vector2(0f, 104f), new Vector2(580f, 44f)), 17, color: HudStyle.Muted);
            help.text = "Arrastrá una habilidad a cualquier casillero.\nPara sacarla de la barra, arrastrala afuera.";
            var size = new Vector2(190f, 42f);
            HudStyle.Button(root, "Orden original", Bottom, new Vector2(-200f, 46f), size, player.Bar.Reset);
            lockLabel = HudStyle.Button(root, "Lock", Bottom, new Vector2(0f, 46f), size, SwitchLock).transform.Find("Label").GetComponent<Text>();
            HudStyle.Button(root, "Cerrar (P)", Bottom, new Vector2(200f, 46f), size, Toggle);
            ShowLock();
            root.gameObject.SetActive(false);
        }

        public void Update()
        {
            if (player.Controls.Book.WasPressedThisFrame()) Toggle();
            // The talents can add or remove some.
            if (IsOpen && shown != player.Fighter.Unit.Abilities) CreateRows();
        }

        public void Toggle()
        {
            root.gameObject.SetActive(!IsOpen);
            if (IsOpen) root.SetAsLastSibling();
        }

        private void SwitchLock()
        {
            ActionLayout.IsLocked = !ActionLayout.IsLocked;
            ShowLock();
        }

        private void ShowLock() => lockLabel.text = ActionLayout.IsLocked ? "Mover: con Shift" : "Mover: libre";

        private void CreateRows()
        {
            shown = player.Fighter.Unit.Abilities;
            foreach (GameObject row in rows)
            {
                row.SetActive(false);
                Object.Destroy(row);
            }
            rows.Clear();
            for (int i = 0; i < shown.Count; i++) rows.Add(CreateRow(shown[i], i));
        }

        private GameObject CreateRow(AbilityDefinition ability, int index)
        {
            var position = new Vector2((index / Rows - 0.5f) * ColumnWidth, -96f - index % Rows * RowHeight);
            RectTransform row = HudStyle.Box(root, ability.Id, Top, position, new Vector2(ColumnWidth - 10f, RowHeight - 4f));
            HudStyle.Fill(row, Color.clear, clickable: true);
            RectTransform box = HudStyle.Box(row, "Box", new Vector2(0f, 0.5f), new Vector2(26f, 0f), Vector2.one * 46f);
            HudStyle.Plate(box, HudStyle.Panel);
            Image icon = HudStyle.Fill(HudStyle.Stretch(box, "Icon", 4f), Color.white);
            HudStyle.ShowIcon(icon, HudStyle.Label(HudStyle.Stretch(box, "Initials"), 16), ability.Id, ability.Data.Name);
            HudStyle.Ring(box, HudStyle.Copper);
            HudStyle.Label(HudStyle.Box(row, "Name", new Vector2(0f, 0.5f), new Vector2(172f, 0f), new Vector2(226f, 40f)), 18, TextAnchor.MiddleLeft).text = ability.Data.Name;

            Button button = row.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() => hand.Hold(hand.Held == ability ? null : ability));
            AbilityPointer pointer = row.gameObject.AddComponent<AbilityPointer>();
            pointer.Pointed = inside => tip.Point(row, inside ? () => ability : (System.Func<AbilityDefinition>)null);
            pointer.DragStarted = () => hand.Hold(ability, drag: true);
            pointer.DragEnded = place => hand.EndDrag(player.Bar, place);
            return row.gameObject;
        }
    }
}
