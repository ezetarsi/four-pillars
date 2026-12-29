using System;
using System.IO;
using FourPillars.Core;
using FourPillars.Match;
using UnityEngine;

namespace FourPillars.Net
{
    /// <summary>What a guest says when it knocks. Both must have the same game and the same balance, or the fight would not match.</summary>
    public readonly struct Handshake
    {
        /// <summary>Raise it with any change to the messages or to the snapshot of the fight.</summary>
        private const int Protocol = 3;

        public readonly string Game;
        public readonly int BalanceVersion;
        public readonly string BalanceFingerprint;
        public readonly string ClassId;

        public Handshake(string game, int balanceVersion, string balanceFingerprint, string classId)
        {
            Game = game;
            BalanceVersion = balanceVersion;
            BalanceFingerprint = balanceFingerprint;
            ClassId = classId;
        }

        public static Handshake Mine(string classId) =>
            new Handshake($"{Application.version}/{Protocol}", GameBalance.Current.Version, GameBalance.Fingerprint, classId);

        /// <returns>Why they cannot play together, or null if they can.</returns>
        public string Problem(Handshake host)
        {
            if (Game != host.Game) return "Tienen versiones distintas del juego. Los dos necesitan la misma.";
            if (BalanceVersion != host.BalanceVersion)
                return $"Tienen versiones distintas del balance: la {host.BalanceVersion} quien creó la partida y la {BalanceVersion} quien quiso entrar.";
            if (BalanceFingerprint != host.BalanceFingerprint) return "El archivo del balance no es igual en las dos PC.";
            return HasClass(ClassId) ? null : "La clase elegida no existe.";
        }

        public static bool HasClass(string id)
        {
            foreach (ClassData data in GameBalance.Current.Classes)
                if (data.Id == id) return true;
            return false;
        }

        public byte[] ToBytes()
        {
            var stream = new MemoryStream();
            var writer = new BinaryWriter(stream);
            writer.Write(Game);
            writer.Write(BalanceVersion);
            writer.Write(BalanceFingerprint);
            writer.Write(ClassId);
            return stream.ToArray();
        }

        /// <returns>False if it does not come from this game.</returns>
        public static bool TryRead(byte[] bytes, out Handshake handshake)
        {
            handshake = default;
            if (bytes == null) return false;
            try
            {
                var reader = new BinaryReader(new MemoryStream(bytes));
                handshake = new Handshake(reader.ReadString(), reader.ReadInt32(), reader.ReadString(), reader.ReadString());
                return true;
            }
            catch (Exception problem) when (problem is IOException || problem is FormatException || problem is ArgumentException)
            {
                return false;
            }
        }
    }
}
