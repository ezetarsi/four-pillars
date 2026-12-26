using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace FourPillars.Match
{
    /// <summary>Paths around the pillars for whatever the machine controls. Built from the arena's colliders, whichever arena it is.</summary>
    public static class ArenaNavigation
    {
        private const float SnapDistance = 3f;

        private static NavMeshDataInstance instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() => instance = default;

        /// <summary>Call with the arena loaded and before adding fighters, which would count as walls.</summary>
        public static void Build()
        {
            if (instance.valid) instance.Remove();
            var bounds = new Bounds(Vector3.zero, new Vector3(200f, 40f, 200f));
            var sources = new List<NavMeshBuildSource>();
            NavMeshBuilder.CollectSources(bounds, Physics.DefaultRaycastLayers, NavMeshCollectGeometry.PhysicsColliders, 0, new List<NavMeshBuildMarkup>(), sources);
            instance = NavMesh.AddNavMeshData(NavMeshBuilder.BuildNavMeshData(NavMesh.GetSettingsByID(0), sources, bounds, Vector3.zero, Quaternion.identity));
        }

        /// <summary>Where to walk now to end up at a point. Without a path, straight to it.</summary>
        public static Vector3 NextStep(Vector3 from, Vector3 to, NavMeshPath path)
        {
            if (NavMesh.SamplePosition(from, out NavMeshHit start, SnapDistance, NavMesh.AllAreas)
                && NavMesh.SamplePosition(to, out NavMeshHit end, SnapDistance, NavMesh.AllAreas)
                && NavMesh.CalculatePath(start.position, end.position, NavMesh.AllAreas, path) && path.corners.Length > 1)
                return path.corners[1];
            return to;
        }
    }
}
