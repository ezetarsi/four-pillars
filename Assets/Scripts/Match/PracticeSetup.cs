using System;
using System.Collections;
using FourPillars.Combat;
using FourPillars.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FourPillars.Match
{
    /// <summary>Puts the player and a still rival in the arena once it is loaded.</summary>
    [RequireComponent(typeof(CombatRunner))]
    public sealed class PracticeSetup : MonoBehaviour
    {
        [SerializeField] private Fighter fighterPrefab;
        [SerializeField] private string playerClass = "cazador";
        [SerializeField] private string rivalClass = "picaro";
        [SerializeField] private Vector3 playerSpawn = new Vector3(0f, 0.1f, -20f);
        [SerializeField] private Vector3 rivalSpawn = new Vector3(0f, 0.1f, 0f);

        public PlayerController Player { get; private set; }

        /// <summary>The camera and the HUD follow this fighter.</summary>
        public event Action<PlayerController> PlayerSpawned;

        private IEnumerator Start()
        {
            while (!SceneManager.GetSceneByName(SceneNames.ArenaFourPillars).isLoaded) yield return null;

            Spawn("Rival", rivalClass, 2, rivalSpawn, Quaternion.Euler(0f, 180f, 0f));
            Player = Spawn("Player", playerClass, 1, playerSpawn, Quaternion.identity).gameObject.AddComponent<PlayerController>();
            Player.Init(GetComponent<CombatRunner>());
            PlayerSpawned?.Invoke(Player);
        }

        private Fighter Spawn(string label, string classId, int team, Vector3 position, Quaternion rotation)
        {
            Fighter fighter = Instantiate(fighterPrefab, position, rotation, transform);
            fighter.name = label;
            CombatWorld world = GetComponent<CombatRunner>().World;
            fighter.Init(world, world.AddUnit(GameBalance.Current.Class(classId).Name, classId, team));
            return fighter;
        }
    }
}
