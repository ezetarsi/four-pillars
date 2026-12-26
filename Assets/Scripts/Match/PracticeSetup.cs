using System;
using System.Collections;
using System.Collections.Generic;
using FourPillars.Combat;
using FourPillars.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FourPillars.Match
{
    /// <summary>Puts the player and a rival that plays by itself in the arena once it is loaded.</summary>
    [RequireComponent(typeof(CombatRunner))]
    public sealed class PracticeSetup : MonoBehaviour
    {
        [SerializeField] private Fighter fighterPrefab;
        [SerializeField] private Fighter houndPrefab;
        [SerializeField] private string playerClass = "cazador";
        [SerializeField] private string rivalClass = "picaro";
        [SerializeField] private Vector3 spawn = new Vector3(0f, 0.1f, -26f);

        private static string chosenPlayer, chosenRival;

        private readonly List<Fighter> fighters = new List<Fighter>();

        public PlayerController Player { get; private set; }
        public CombatWorld World => GetComponent<CombatRunner>().World;

        /// <summary>The camera and the HUD follow this fighter.</summary>
        public event Action<PlayerController> PlayerSpawned;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => chosenPlayer = chosenRival = null;

        /// <summary>Starts another practice, with the classes the other way round if asked.</summary>
        public void PlayAgain(bool swapClasses) =>
            Play(swapClasses ? rivalClass : playerClass, swapClasses ? playerClass : rivalClass);

        /// <summary>Opens the match with those classes.</summary>
        public static void Play(string player, string rival)
        {
            chosenPlayer = player;
            chosenRival = rival;
            SceneManager.LoadScene(SceneNames.Match);
        }

        /// <summary>Gives the player the talents saved for its class.</summary>
        public void ApplyBuild()
        {
            CombatUnit unit = Player.Fighter.Unit;
            World.SetBuild(unit, PlayerBuilds.Current(unit.Class.Id));
        }

        /// <summary>Everyone to the start of their side, facing the center.</summary>
        public void PlaceFighters(bool swapSides)
        {
            foreach (Fighter fighter in fighters)
            {
                Quaternion side = Quaternion.Euler(0f, (fighter.Unit.Team == 1) == swapSides ? 180f : 0f, 0f);
                Vector3 beside = fighter.Unit.Owner != null ? Vector3.right * 1.5f : Vector3.zero;
                fighter.PlaceAt(side * (spawn + beside), side);
            }
        }

        private void Awake()
        {
            playerClass = chosenPlayer ?? playerClass;
            rivalClass = chosenRival ?? rivalClass;
        }

        private IEnumerator Start()
        {
            while (!SceneManager.GetSceneByName(SceneNames.ArenaFourPillars).isLoaded) yield return null;

            ArenaNavigation.Build();
            Fighter rival = Spawn("Rival", rivalClass, 2);
            World.SetBuild(rival.Unit, TalentBuild.Default(new ClassTalents(GameBalance.Current, rivalClass)));
            rival.gameObject.AddComponent<RivalBrain>().Init(World);
            Player = Spawn("Player", playerClass, 1).gameObject.AddComponent<PlayerController>();
            Player.Init(GetComponent<CombatRunner>());
            ApplyBuild();
            PlaceFighters(swapSides: false);
            PlayerSpawned?.Invoke(Player);
        }

        private Fighter Spawn(string label, string classId, int team)
        {
            Fighter fighter = Instantiate(fighterPrefab, transform);
            fighter.name = label;
            CombatWorld world = World;
            CombatUnit unit = world.AddUnit(GameBalance.Current.Class(classId).Name, classId, team);
            fighter.Init(world, unit);
            fighters.Add(fighter);

            CombatUnit summon = world.SummonOf(unit);
            if (summon == null) return fighter;
            Fighter hound = Instantiate(houndPrefab, transform);
            hound.name = label + " hound";
            hound.Init(world, summon);
            fighters.Add(hound);
            hound.gameObject.AddComponent<SummonBrain>();
            return fighter;
        }
    }
}
