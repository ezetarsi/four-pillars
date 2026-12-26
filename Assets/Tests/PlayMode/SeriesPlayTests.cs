using System.Collections;
using FourPillars.Match;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace FourPillars.Tests
{
    public sealed class SeriesPlayTests
    {
        [TearDown]
        public void TearDown() => Time.timeScale = 1f;

        [UnityTest]
        public IEnumerator TheGatesHoldEveryoneDuringThePreparation()
        {
            yield return TestMatch.Load();
            Fighter player = TestMatch.Match.Player.Fighter;
            TestMatch.Match.Player.enabled = false;
            player.MoveInput = Vector2.up;
            yield return new WaitForSeconds(1.5f);
            Assert.That(player.transform.position.z, Is.LessThan(-20f));
        }

        [UnityTest]
        public IEnumerator PlayAgainCanSwapTheClasses()
        {
            yield return TestMatch.Load();
            string mine = TestMatch.Match.Player.Fighter.Unit.Class.Id, other = TestMatch.Rival.Unit.Class.Id;
            TestMatch.Match.PlayAgain(swapClasses: true);
            yield return TestMatch.WaitForPlayers();
            Assert.That(TestMatch.Match.Player.Fighter.Unit.Class.Id, Is.EqualTo(other));
            Assert.That(TestMatch.Rival.Unit.Class.Id, Is.EqualTo(mine));
            TestMatch.Match.PlayAgain(swapClasses: true);
            yield return TestMatch.WaitForPlayers();
            Assert.That(TestMatch.Match.Player.Fighter.Unit.Class.Id, Is.EqualTo(mine));
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator TwoMachinesPlayAWholeSeries()
        {
            yield return TestMatch.Load();
            PracticeSetup match = TestMatch.Match;
            match.Player.enabled = false;
            match.Player.gameObject.AddComponent<RivalBrain>().Init(match.World);
            Series series = match.GetComponent<SeriesRunner>().Series;
            float combat = 0f, limit = Time.realtimeSinceStartup + 60f;
            Time.timeScale = 10f;
            while (series.Phase != SeriesPhase.Finished && Time.realtimeSinceStartup < limit)
            {
                series.Ready();
                yield return null;
                if (series.Phase == SeriesPhase.Combat) combat += Time.deltaTime;
            }
            Debug.Log($"SERIES {series.WinsOf(1)} - {series.WinsOf(2)}, {combat:0} s of combat");
            Assert.That(series.Phase, Is.EqualTo(SeriesPhase.Finished));
        }
    }
}
