using System;
using System.Collections;
using System.Collections.Generic;
using FourPillars.Combat;
using FourPillars.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FourPillars.Match
{
    /// <summary>Puts the player and its rival in the arena once it is loaded. The rival plays by itself, or from another PC.</summary>
    [RequireComponent(typeof(CombatRunner))]
    public sealed class PracticeSetup : MonoBehaviour
    {
        [SerializeField] private Fighter fighterPrefab;
        [SerializeField] private Fighter houndPrefab;
        [SerializeField] private string playerClass = "cazador";
        [SerializeField] private string rivalClass = "picaro";
        [SerializeField] private Vector3 spawn = new Vector3(0f, 0.1f, -26f);

        // Both see the other where it was a moment ago.
        private const float OnlineRangeTolerance = 1f, OnlineFrontSlack = 30f;

        private static string chosenPlayer, chosenRival;
        private static bool chosenTraining;

        private readonly List<Fighter> fighters = new List<Fighter>();

        public PlayerController Player { get; private set; }
        public Fighter Rival { get; private set; }
        /// <summary>Alone with the dummies, without rounds.</summary>
        public bool IsTraining { get; private set; }
        public CombatWorld World => GetComponent<CombatRunner>().World;

        /// <summary>The camera and the HUD follow this fighter.</summary>
        public event Action<PlayerController> PlayerSpawned;
        /// <summary>The training starts over.</summary>
        public event Action TrainingRestarted;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            chosenPlayer = chosenRival = null;
            chosenTraining = false;
        }

        /// <summary>Starts another practice, with the classes the other way round if asked.</summary>
        public void PlayAgain(bool swapClasses)
        {
            if (OnlineMatch.Current != null) OnlineMatch.Current.PlayAgain(swapClasses);
            else if (IsTraining) Train(swapClasses ? rivalClass : playerClass, swapClasses ? playerClass : rivalClass);
            else Play(swapClasses ? rivalClass : playerClass, swapClasses ? playerClass : rivalClass);
        }

        /// <summary>Opens the match with those classes.</summary>
        public static void Play(string player, string rival) => Open(player, rival, training: false);

        /// <summary>Opens the arena with dummies to hit.</summary>
        /// <param name="other">The class to change to.</param>
        public static void Train(string player, string other) => Open(player, other, training: true);

        /// <summary>Everything as when the training began.</summary>
        public void RestartTraining()
        {
            World.Restart();
            PlaceFighters(swapSides: false);
            TrainingRestarted?.Invoke();
        }

        private static void Open(string player, string rival, bool training)
        {
            chosenTraining = training;
            chosenPlayer = player;
            chosenRival = rival;
            SceneManager.LoadScene(SceneNames.Match);
        }

        /// <summary>Gives the player the talents saved for its class.</summary>
        public void ApplyBuild()
        {
            CombatUnit unit = Player.Fighter.Unit;
            TalentBuild build = PlayerBuilds.Current(unit.Class.Id);
            World.SetBuild(unit, build);
            if (OnlineMatch.Current != null) OnlineMatch.Current.BuildChanged(build);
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
            IsTraining = chosenTraining && OnlineMatch.Current == null;
        }

        private IEnumerator Start()
        {
            while (!SceneManager.GetSceneByName(SceneNames.ArenaFourPillars).isLoaded) yield return null;

            ArenaNavigation.Build();
            OnlineMatch online = OnlineMatch.Current;
            if (online != null)
            {
                // Both PCs add them in the same order, so a number is enough to name one.
                World.IsReplica = online.IsGuest;
                World.RangeTolerance = online.IsGuest ? 0f : OnlineRangeTolerance;
                Fighter host = Spawn(online.IsGuest ? "Rival" : "Player", online.HostClass, 1);
                Fighter guest = Spawn(online.IsGuest ? "Player" : "Rival", online.GuestClass, 2);
                Rival = online.IsGuest ? host : guest;
                if (!online.IsGuest) guest.Unit.FrontSlack = OnlineFrontSlack;
                Control(online.IsGuest ? guest : host);
                foreach (Fighter fighter in fighters) fighter.IsRemote = online.IsGuest ? fighter != Player.Fighter : fighter == Rival;
                PlaceFighters(swapSides: false);
                online.Begin(this);
                while (!online.IsRivalLoaded) yield return null;
                PlayerSpawned?.Invoke(Player);
                yield break;
            }

            if (IsTraining)
            {
                Control(Spawn("Player", playerClass, 1));
                PlaceFighters(swapSides: false);
                PlayerSpawned?.Invoke(Player);
                yield break;
            }

            Fighter rival = Spawn("Rival", rivalClass, 2);
            World.SetBuild(rival.Unit, TalentBuild.Default(new ClassTalents(GameBalance.Current, rivalClass)));
            rival.gameObject.AddComponent<RivalBrain>().Init(World);
            Rival = rival;
            Control(Spawn("Player", playerClass, 1));
            PlaceFighters(swapSides: false);
            PlayerSpawned?.Invoke(Player);
        }

        private void Control(Fighter fighter)
        {
            Player = fighter.gameObject.AddComponent<PlayerController>();
            Player.Init(GetComponent<CombatRunner>());
            ApplyBuild();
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
            if (!world.IsReplica) hound.gameObject.AddComponent<SummonBrain>();
            return fighter;
        }
    }
}
