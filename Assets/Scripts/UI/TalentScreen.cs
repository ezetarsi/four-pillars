using System;
using System.Collections.Generic;
using FourPillars.Combat;
using FourPillars.Core;
using FourPillars.Match;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace FourPillars.UI
{
    /// <summary>Talent trees of a class: left click adds a point and right click takes it back. Every change is saved.</summary>
    public sealed class TalentScreen
    {
        private const float TreeWidth = 470f, RowHeight = 98f, IconSize = 72f;

        private static readonly string[] ClassIds = { HunterKit.ClassId, RogueKit.ClassId };

        private readonly PracticeSetup match;
        private readonly RectTransform root;
        private readonly Text title, message, tipTitle, tipBody;
        private readonly Text[] treeTitles = new Text[3];
        private readonly Image[] tabs = new Image[ClassIds.Length], saved = new Image[PlayerBuilds.PerClass];
        private readonly GameObject playThis;
        private readonly RectTransform trees;
        private readonly List<Cell> cells = new List<Cell>();
        private readonly string playedClass;

        private TalentBuild build;

        public bool IsOpen => root.gameObject.activeSelf;

        public TalentScreen(Transform parent, PracticeSetup match)
        {
            this.match = match;
            playedClass = match.Player.Fighter.Unit.Class.Id;
            var middle = new Vector2(0.5f, 0.5f);
            var top = new Vector2(0.5f, 1f);
            var bottom = new Vector2(0.5f, 0f);

            root = HudStyle.Framed(parent, "Talents", middle, Vector2.zero, new Vector2(1500f, 960f));
            // The whole panel stops the clicks, so they do not reach the arena.
            root.GetComponent<Image>().raycastTarget = true;
            title = HudStyle.Label(HudStyle.Box(root, "Title", top, new Vector2(0f, -32f), new Vector2(700f, 40f)), 28);
            for (int i = 0; i < ClassIds.Length; i++)
            {
                string id = ClassIds[i];
                tabs[i] = HudStyle.Button(root, GameBalance.Current.Class(id).Name, top, new Vector2(-655f + i * 150f, -32f), new Vector2(140f, 36f), () => ShowClass(id));
            }
            HudStyle.Button(root, "Cerrar (N)", top, new Vector2(655f, -32f), new Vector2(140f, 36f), Close);

            trees = HudStyle.Box(root, "Trees", top, new Vector2(0f, -415f), new Vector2(1440f, 610f));
            for (int i = 0; i < treeTitles.Length; i++)
                treeTitles[i] = HudStyle.Label(HudStyle.Box(root, "Tree " + (i + 1), top, new Vector2((i - 1) * TreeWidth, -84f), new Vector2(TreeWidth, 28f)), 20);

            tipTitle = HudStyle.Label(HudStyle.Box(root, "Tip title", bottom, new Vector2(0f, 226f), new Vector2(1400f, 28f)), 20, color: HudStyle.Warning);
            tipBody = HudStyle.Label(HudStyle.Box(root, "Tip", bottom, new Vector2(0f, 176f), new Vector2(1300f, 66f)), 18, TextAnchor.UpperCenter);
            tipBody.horizontalOverflow = HorizontalWrapMode.Wrap;
            message = HudStyle.Label(HudStyle.Box(root, "Message", bottom, new Vector2(0f, 112f), new Vector2(1400f, 26f)), 18, color: HudStyle.Muted);

            for (int i = 0; i < saved.Length; i++)
            {
                int index = i;
                saved[i] = HudStyle.Button(root, (i + 1).ToString(), bottom, new Vector2(-690f + i * 48f, 50f), new Vector2(42f, 42f), () =>
                {
                    PlayerBuilds.Select(build.ClassId, index);
                    ShowClass(build.ClassId);
                });
            }
            HudStyle.Button(root, "Vaciar", bottom, new Vector2(-350f, 50f), new Vector2(150f, 42f), () => Replace(new TalentBuild(build.Talents)));
            HudStyle.Button(root, "Recomendado", bottom, new Vector2(-190f, 50f), new Vector2(150f, 42f), () => Replace(TalentBuild.Default(build.Talents)));
            HudStyle.Button(root, "Copiar código", bottom, new Vector2(-30f, 50f), new Vector2(150f, 42f), Copy);
            HudStyle.Button(root, "Pegar código", bottom, new Vector2(130f, 50f), new Vector2(150f, 42f), () => Import(GUIUtility.systemCopyBuffer));
            playThis = HudStyle.Button(root, "Jugar con esta clase", bottom, new Vector2(590f, 50f), new Vector2(240f, 42f), () => match.PlayAgain(swapClasses: true)).gameObject;
            root.gameObject.SetActive(false);
        }

        public void Open()
        {
            root.gameObject.SetActive(true);
            root.SetAsLastSibling();
            ShowClass(playedClass);
        }

        public void Close() => root.gameObject.SetActive(false);

        /// <summary>Loads a shared code, which can be of the other class.</summary>
        public void Import(string code)
        {
            if (!TalentBuild.TryParse(GameBalance.Current, code, out TalentBuild parsed, out string problem))
            {
                Say(problem, HudStyle.Enemy);
                return;
            }
            Replace(parsed);
            Say("Código cargado.", HudStyle.Friend);
        }

        private void Copy()
        {
            GUIUtility.systemCopyBuffer = build.Code;
            Say("Código copiado: " + build.Code, HudStyle.Friend);
        }

        private void ShowClass(string classId)
        {
            bool sameClass = build != null && build.ClassId == classId;
            build = PlayerBuilds.Current(classId);
            if (!sameClass) CreateCells();
            Tip(null);
            Say("Clic suma un punto y clic derecho lo quita. Se guarda solo.", HudStyle.Muted);
            Refresh();
        }

        private void Replace(TalentBuild other)
        {
            bool sameClass = build.ClassId == other.ClassId;
            build = other;
            if (!sameClass) CreateCells();
            Changed();
        }

        private void Changed()
        {
            PlayerBuilds.Save(build);
            if (build.ClassId == playedClass) match.ApplyBuild();
            Refresh();
        }

        private void Click(int slot, bool add)
        {
            if (add ? build.Add(slot) : build.Remove(slot))
            {
                Changed();
                Tip(build.Talents.Slots[slot]);
                return;
            }
            TalentData talent = build.Talents.Slots[slot];
            if (!add) Say(build.Rank(slot) > 0 ? "Otro talento depende de ese punto." : "", HudStyle.Enemy);
            else if (build.Rank(slot) < talent.MaxRank) Say(build.PointsLeft == 0 ? "No te quedan puntos." : Needs(talent), HudStyle.Enemy);
        }

        private static string Needs(TalentData talent)
        {
            string text = talent.PointsBefore > 0 ? $"Pide {talent.PointsBefore} puntos en las filas anteriores" : "";
            if (talent.Requires.Length == 0) return text;
            return $"{text} y {GameBalance.Current.Talent(talent.ClassId, talent.Requires).Name} al máximo";
        }

        private void Tip(TalentData talent)
        {
            tipTitle.text = talent == null ? "" : $"{talent.Name}  {build.Rank(talent.Id)}/{talent.MaxRank}";
            string needs = talent == null ? "" : Needs(talent);
            tipBody.text = talent == null ? "" : needs.Length == 0 ? talent.Description : $"{talent.Description}\n{needs}.";
        }

        private void Say(string text, Color color)
        {
            message.text = text;
            message.color = color;
        }

        private void Refresh()
        {
            title.text = $"{GameBalance.Current.Class(build.ClassId).Name}: {build.PointsLeft} de {TalentBuild.MaxPoints} puntos libres";
            for (int i = 0; i < treeTitles.Length; i++) treeTitles[i].text = $"{build.Talents.Trees[i]}  {build.PointsIn(i)}";
            for (int i = 0; i < tabs.Length; i++) tabs[i].color = ClassIds[i] == build.ClassId ? HudStyle.Teal : HudStyle.Idle;
            for (int i = 0; i < saved.Length; i++) saved[i].color = i == PlayerBuilds.CurrentIndex(build.ClassId) ? HudStyle.Teal : HudStyle.Idle;
            playThis.SetActive(build.ClassId != playedClass && OnlineMatch.Current == null);
            foreach (Cell cell in cells) cell.Refresh(build);
        }

        private void CreateCells()
        {
            // Destroy waits for the end of the frame, so the old ones hide now.
            foreach (Transform child in trees)
            {
                child.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(child.gameObject);
            }
            cells.Clear();
            for (int i = 0; i < build.Talents.Slots.Count; i++)
            {
                TalentData talent = build.Talents.Slots[i];
                int required = talent.Requires.Length > 0 ? build.Talents.SlotOf(talent.Requires) : -1;
                if (required >= 0) Link(PlaceOf(required), PlaceOf(i));
            }
            for (int i = 0; i < build.Talents.Slots.Count; i++)
            {
                int slot = i;
                cells.Add(new Cell(trees, PlaceOf(i), slot, build.Talents.Slots[i], add => Click(slot, add), Tip));
            }
        }

        private Vector2 PlaceOf(int slot)
        {
            TalentData talent = build.Talents.Slots[slot];
            bool alone = slot % ClassTalents.TalentsPerTree == ClassTalents.TalentsPerTree - 1;
            float x = (build.Talents.TreeOf(slot) - 1) * TreeWidth + (alone ? 0f : talent.Column == 1 ? -80f : 80f);
            return new Vector2(x, -55f - (talent.Row - 1) * RowHeight);
        }

        private void Link(Vector2 from, Vector2 to)
        {
            if (from.x != to.x)
            {
                Line(from, to);
                return;
            }
            // Around the talent in between, which has nothing to do with it.
            Vector2 aside = Vector2.right * (IconSize / 2f + 14f);
            Line(from, from + aside);
            Line(from + aside, to + aside);
            Line(to + aside, to);
        }

        private void Line(Vector2 from, Vector2 to)
        {
            Vector2 way = to - from;
            RectTransform line = HudStyle.Box(trees, "Line", new Vector2(0.5f, 1f), (from + to) / 2f, new Vector2(way.magnitude, 4f));
            line.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(way.y, way.x) * Mathf.Rad2Deg);
            HudStyle.Fill(line, HudStyle.Copper);
        }

        private sealed class Cell
        {
            private readonly int slot;
            private readonly TalentData talent;
            private readonly Image border, icon;
            private readonly Text rank;

            public Cell(Transform parent, Vector2 position, int slot, TalentData talent, Action<bool> click, Action<TalentData> tip)
            {
                this.slot = slot;
                this.talent = talent;
                RectTransform root = HudStyle.Box(parent, talent.Id, new Vector2(0.5f, 1f), position, Vector2.one * IconSize);
                border = HudStyle.Fill(root, HudStyle.Copper, clickable: true);
                HudStyle.Fill(HudStyle.Stretch(root, "Back", 3f), HudStyle.Panel);
                icon = HudStyle.Fill(HudStyle.Stretch(root, "Icon", 3f), Color.white);
                Text initials = HudStyle.Label(HudStyle.Stretch(root, "Initials"), 20);
                HudStyle.ShowIcon(icon, initials, talent.Id, talent.Name);
                rank = HudStyle.Label(HudStyle.Box(root, "Rank", new Vector2(1f, 0f), new Vector2(-18f, 13f), new Vector2(36f, 20f)), 16);
                TalentPointer pointer = root.gameObject.AddComponent<TalentPointer>();
                pointer.Clicked = click;
                pointer.Pointed = inside => tip(inside ? talent : null);
            }

            public void Refresh(TalentBuild build)
            {
                int points = build.Rank(slot);
                bool canAdd = build.CanAdd(slot);
                rank.text = $"{points}/{talent.MaxRank}";
                rank.color = points == talent.MaxRank ? HudStyle.Warning : points > 0 || canAdd ? HudStyle.Text : HudStyle.Muted;
                border.color = points == talent.MaxRank ? HudStyle.Warning : canAdd ? HudStyle.Friend : HudStyle.Copper;
                icon.color = points > 0 ? Color.white : canAdd ? new Color(0.65f, 0.65f, 0.65f) : new Color(0.4f, 0.4f, 0.4f);
            }
        }
    }

    /// <summary>Mouse over a talent.</summary>
    public sealed class TalentPointer : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
    {
        /// <summary>True for the left button and false for the right one.</summary>
        public Action<bool> Clicked;
        public Action<bool> Pointed;

        public void OnPointerClick(PointerEventData data)
        {
            if (data.button != PointerEventData.InputButton.Middle) Clicked?.Invoke(data.button == PointerEventData.InputButton.Left);
        }

        public void OnPointerEnter(PointerEventData data) => Pointed?.Invoke(true);
        public void OnPointerExit(PointerEventData data) => Pointed?.Invoke(false);
    }
}
