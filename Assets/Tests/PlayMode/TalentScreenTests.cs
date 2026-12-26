using System.Collections;
using FourPillars.Combat;
using FourPillars.Core;
using FourPillars.Match;
using FourPillars.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace FourPillars.Tests
{
    public sealed class TalentScreenTests
    {
        private CombatUnit unit;
        private Transform screen;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            yield return TestMatch.Load();
            unit = TestMatch.Match.Player.Fighter.Unit;
            Transform hud = Object.FindAnyObjectByType<CombatHud>().transform;
            yield return null;
            Press(hud, "Talentos (N)");
            screen = hud.Find("Talents");
        }

        [TearDown]
        public void TearDown()
        {
            PlayerBuilds.Clear("cazador");
            PlayerBuilds.Clear("picaro");
        }

        private static void Press(Transform parent, string name) => parent.Find(name).GetComponent<Button>().onClick.Invoke();

        private void Click(string talent, PointerEventData.InputButton button) =>
            screen.Find("Trees/" + talent).GetComponent<TalentPointer>().OnPointerClick(new PointerEventData(EventSystem.current) { button = button });

        [UnityTest]
        public IEnumerator ClicksChangeTheTalentsOfThePlayer()
        {
            Assert.That(screen.gameObject.activeSelf, Is.True);
            Assert.That(unit.Build.Points, Is.EqualTo(TalentBuild.MaxPoints));
            Press(screen, "Vaciar");
            Assert.That(unit.Build.Points, Is.Zero);
            string first = unit.Build.Talents.Slots[0].Id;
            Click(first, PointerEventData.InputButton.Left);
            Click(first, PointerEventData.InputButton.Left);
            Click(first, PointerEventData.InputButton.Right);
            Assert.That(unit.TalentRank(first), Is.EqualTo(1));
            Assert.That(PlayerBuilds.Current(unit.Class.Id).Code, Is.EqualTo(unit.Build.Code));
            yield return null;
        }

        [UnityTest]
        public IEnumerator EachPlaceKeepsItsOwnBuild()
        {
            Press(screen, "2");
            Press(screen, "Vaciar");
            Press(screen, "1");
            Assert.That(PlayerBuilds.Current(unit.Class.Id).Points, Is.EqualTo(TalentBuild.MaxPoints));
            Press(screen, "2");
            Assert.That(PlayerBuilds.Current(unit.Class.Id).Points, Is.Zero);
            yield return null;
        }

        [UnityTest]
        public IEnumerator ItClosesWhenTheFightStarts()
        {
            Series series = TestMatch.Match.GetComponent<SeriesRunner>().Series;
            while (series.Phase != SeriesPhase.Combat) series.Tick(1f);
            yield return null;
            yield return null;
            Assert.That(screen.gameObject.activeSelf, Is.False);
        }
    }
}
