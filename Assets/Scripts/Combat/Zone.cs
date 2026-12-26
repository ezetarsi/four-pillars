using System;
using UnityEngine;

namespace FourPillars.Combat
{
    /// <summary>Something placed on the floor, such as a trap.</summary>
    public sealed class Zone
    {
        public string Id { get; }
        public CombatUnit Owner { get; }
        public Vector3 Position { get; }
        public float Radius { get; }
        public float Duration { get; }

        /// <summary>Seconds before it works.</summary>
        public float ArmTime;
        /// <summary>Runs with the first enemy inside, and the zone goes away.</summary>
        public Action<CombatUnit> Triggered;

        public double ArmedAt { get; internal set; }
        public double EndsAt { get; internal set; }

        public Zone(string id, CombatUnit owner, Vector3 position, float radius, float duration)
        {
            Id = id;
            Owner = owner;
            Position = position;
            Radius = radius;
            Duration = duration;
        }

        public bool Contains(Vector3 point) => Vector3.ProjectOnPlane(point - Position, Vector3.up).magnitude <= Radius;
    }
}
