using System.Collections.Generic;
using FourPillars.Match;
using NUnit.Framework;
using UnityEngine;

namespace FourPillars.Tests
{
    public sealed class MotionTrackTests
    {
        private const float Speed = 7f, Frame = 1f / 60f;

        [Test]
        public void GoesAtAnEvenPaceWithAnUnevenNetwork()
        {
            var track = new MotionTrack(4f);
            var random = new System.Random(3);
            var coming = new List<(float at, float time)>();
            for (int i = 0; i < 100; i++)
                // One lost every now and then, and up to 30 ms of difference.
                if (i % 17 != 5) coming.Add((5f + i * 0.04f + 0.06f + (float)random.NextDouble() * 0.03f, 105f + i * 0.04f));

            float slowest = float.MaxValue, fastest = 0f;
            Vector3? before = null;
            for (float now = 5f; now < 8.8f; now += Frame)
            {
                while (coming.Count > 0 && coming[0].at <= now)
                {
                    float time = coming[0].time;
                    track.Add(time, now, Vector3.forward * (time - 105f) * Speed, Vector3.forward);
                    coming.RemoveAt(0);
                }
                if (!track.TryGet(now, out Vector3 position, out _)) continue;
                if (before != null && now > 6f)
                {
                    float speed = (position - before.Value).magnitude / Frame;
                    slowest = Mathf.Min(slowest, speed);
                    fastest = Mathf.Max(fastest, speed);
                }
                before = position;
            }
            Assert.That(slowest, Is.GreaterThan(Speed * 0.85f));
            Assert.That(fastest, Is.LessThan(Speed * 1.15f));
        }

        [Test]
        public void AppearsAtOnceWhenItIsNotAWalk()
        {
            var track = new MotionTrack(4f);
            for (int i = 0; i < 10; i++) track.Add(i * 0.04f, i * 0.04f, i < 5 ? Vector3.zero : Vector3.right * 20f, Vector3.forward);
            for (float now = 0.2f; now < 0.5f; now += 0.01f)
            {
                track.TryGet(now, out Vector3 position, out _);
                Assert.That(position.x, Is.EqualTo(0f).Or.EqualTo(20f));
            }
            track.TryGet(0.5f, out Vector3 last, out _);
            Assert.That(last.x, Is.EqualTo(20f));
        }

        [Test]
        public void StopsSoonIfNothingElseComes()
        {
            var track = new MotionTrack(4f);
            for (int i = 0; i < 10; i++) track.Add(i * 0.04f, i * 0.04f, Vector3.forward * i * 0.04f * Speed, Vector3.forward);
            track.TryGet(5f, out Vector3 position, out _);
            Assert.That(position.z, Is.EqualTo(0.36f * Speed).Within(0.06f * Speed + 0.01f));
        }
    }
}
