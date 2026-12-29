using System.Collections.Generic;
using FourPillars.Combat;
using FourPillars.Match;
using UnityEngine;

namespace FourPillars.Training
{
    /// <summary>
    /// The dummies of a training: one alone, to practise on a single target, and two groups for the abilities that reach several.
    /// They never fall. One that an ability moved goes back to its place.
    /// </summary>
    public sealed class TrainingGround : MonoBehaviour
    {
        private const int Team = 2;
        private const float MovedDistance = 0.4f, ReturnSeconds = 4f;

        private sealed class Dummy
        {
            public Fighter Fighter;
            public Vector3 Home;
            public Quaternion Facing;
            public float MovedAt = float.MaxValue;
        }

        [SerializeField] private PracticeSetup match;
        [SerializeField] private Fighter dummyPrefab;
        [Tooltip("Class whose health and defenses they have.")]
        [SerializeField] private string classId = "picaro";
        [Tooltip("The player starts past the gate, with everything in sight.")]
        [SerializeField] private Vector3 start = new Vector3(0f, 0f, -19f);
        [SerializeField] private Vector3 single = new Vector3(0f, 0f, -12f);
        [SerializeField] private Vector3 smallGroup = new Vector3(-8f, 0f, -3f);
        [SerializeField] private Vector3 bigGroup = new Vector3(8f, 0f, -3f);
        [SerializeField] private float spacing = 2f;

        private readonly List<Dummy> dummies = new List<Dummy>();

        private void OnEnable()
        {
            match.PlayerSpawned += Place;
            match.TrainingRestarted += Restart;
        }

        private void OnDisable()
        {
            match.PlayerSpawned -= Place;
            match.TrainingRestarted -= Restart;
        }

        private void Update()
        {
            foreach (Dummy dummy in dummies)
            {
                if (Vector3.ProjectOnPlane(dummy.Fighter.Unit.Position - dummy.Home, Vector3.up).magnitude < MovedDistance) dummy.MovedAt = float.MaxValue;
                else if (dummy.MovedAt == float.MaxValue) dummy.MovedAt = Time.time;
                else if (Time.time - dummy.MovedAt > ReturnSeconds) SendHome(dummy);
            }
        }

        private void Place(PlayerController player)
        {
            if (!match.IsTraining) return;
            PlacePlayer();
            Add("Muñeco", single);
            for (int i = 0; i < 3; i++) Add($"Grupo de 3 ({i + 1})", smallGroup + Around(i, 3) * spacing * 0.6f);
            Add("Grupo de 5 (1)", bigGroup);
            for (int i = 0; i < 4; i++) Add($"Grupo de 5 ({i + 2})", bigGroup + Around(i, 4) * spacing);
        }

        private static Vector3 Around(int index, int count) => Quaternion.Euler(0f, 360f * index / count, 0f) * Vector3.forward;

        private void Add(string label, Vector3 place)
        {
            Quaternion facing = Quaternion.LookRotation(Vector3.ProjectOnPlane(start - place, Vector3.up));
            Fighter fighter = Instantiate(dummyPrefab, place, facing, transform);
            fighter.name = label;
            fighter.Init(match.World, match.World.AddDummy(label, classId, Team));
            dummies.Add(new Dummy { Fighter = fighter, Home = place, Facing = facing });
        }

        private void PlacePlayer() => match.Player.Fighter.PlaceAt(start, Quaternion.LookRotation(Vector3.ProjectOnPlane(single - start, Vector3.up)));

        private void Restart()
        {
            PlacePlayer();
            foreach (Dummy dummy in dummies) SendHome(dummy);
        }

        private static void SendHome(Dummy dummy)
        {
            dummy.Fighter.PlaceAt(dummy.Home, dummy.Facing);
            dummy.MovedAt = float.MaxValue;
        }
    }
}
