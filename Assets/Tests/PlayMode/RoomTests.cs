using System.Collections;
using FourPillars.Combat;
using FourPillars.Match;
using FourPillars.Net;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace FourPillars.Tests
{
    /// <summary>Who may enter a room. Two rooms in the same process, one on each side.</summary>
    public sealed class RoomTests
    {
        private const ushort Port = 7791;

        private NetMatch host, guest;

        [UnityTearDown]
        public IEnumerator Close()
        {
            if (guest != null) guest.Leave();
            if (host != null) host.Leave();
            float limit = Time.realtimeSinceStartup + 5f;
            while ((host != null || guest != null) && Time.realtimeSinceStartup < limit) yield return null;
        }

        [UnityTest]
        public IEnumerator AnotherBalanceVersionCannotEnter()
        {
            Handshake mine = Handshake.Mine(RogueKit.ClassId);
            yield return Knock(new Handshake(mine.Game, mine.BalanceVersion + 1, mine.BalanceFingerprint, mine.ClassId), "versiones distintas del balance");
        }

        [UnityTest]
        public IEnumerator AnEditedBalanceCannotEnter()
        {
            Handshake mine = Handshake.Mine(RogueKit.ClassId);
            yield return Knock(new Handshake(mine.Game, mine.BalanceVersion, "edited", mine.ClassId), "no es igual en las dos PC");
        }

        [Test]
        public void TheSameGameCanEnter()
        {
            Assert.That(Handshake.TryRead(Handshake.Mine(RogueKit.ClassId).ToBytes(), out Handshake read), Is.True);
            Assert.That(read.Problem(Handshake.Mine(HunterKit.ClassId)), Is.Null);
            Assert.That(Handshake.TryRead(new byte[] { 200, 1 }, out _), Is.False);
        }

        private IEnumerator Knock(Handshake handshake, string expected)
        {
            string toHost = null, toGuest = null;
            host = NetMatch.Open(Handshake.Mine(HunterKit.ClassId), Port);
            host.Rejected += reason => toHost = reason;
            _ = host.Create();
            yield return null;
            guest = NetMatch.Open(handshake, Port);
            guest.Failed += reason => toGuest = reason;
            _ = guest.Join("");
            float limit = Time.realtimeSinceStartup + 8f;
            while (toGuest == null && Time.realtimeSinceStartup < limit) yield return null;
            Assert.That(toGuest, Does.Contain(expected));
            Assert.That(toHost, Is.EqualTo(toGuest));
            Assert.That(OnlineMatch.Current, Is.Null);
        }
    }
}
