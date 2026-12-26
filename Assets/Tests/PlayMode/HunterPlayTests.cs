using System.Collections;
using FourPillars.Combat;
using FourPillars.Core;
using FourPillars.Match;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace FourPillars.Tests
{
    public sealed class HunterPlayTests
    {
        private Fighter player, hound, rival;
        private CombatWorld world;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            SceneManager.LoadScene(SceneNames.Match);
            yield return null;
            PracticeSetup match = Object.FindAnyObjectByType<PracticeSetup>();
            float limit = Time.realtimeSinceStartup + 15f;
            while (match.Player == null && Time.realtimeSinceStartup < limit) yield return null;
            player = match.Player.Fighter;
            match.Player.enabled = false;
            hound = GameObject.Find("Player hound").GetComponent<Fighter>();
            rival = GameObject.Find("Rival").GetComponent<Fighter>();
            world = match.GetComponent<CombatRunner>().World;
            yield return new WaitForSeconds(0.2f);
        }

        [UnityTest]
        public IEnumerator RetreatMovesTheBody()
        {
            player.Unit.Position = new Vector3(0f, 0.1f, 10f);
            yield return new WaitForSeconds(0.2f);
            world.Use(player.Unit, player.Unit.Ability(HunterKit.Retreat));
            yield return new WaitForSeconds(HunterKit.RetreatSeconds + 0.2f);
            Assert.That(player.transform.position.z, Is.EqualTo(10f - HunterKit.RetreatDistance).Within(0.5f));
        }

        [UnityTest]
        public IEnumerator HoundGoesAroundAPillarToBiteTheTarget()
        {
            hound.Unit.Position = new Vector3(10f, 0.1f, -13f);
            rival.Unit.Position = new Vector3(10f, 0.1f, -5f);
            player.Unit.Position = new Vector3(-20f, 0.1f, -30f);
            yield return null;
            player.Unit.Target = rival.Unit;
            yield return new WaitForSeconds(3f);
            Assert.That(Vector3.Distance(hound.transform.position, rival.transform.position), Is.LessThan(2f));
            Assert.That(rival.Unit.Health, Is.LessThan(rival.Unit.MaxHealth));
        }
    }
}
