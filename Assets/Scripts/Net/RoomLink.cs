using System;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Multiplayer;
using UnityEngine;

namespace FourPillars.Net
{
    /// <summary>Something went wrong and the player has to know. The message is for them.</summary>
    public sealed class OnlineException : Exception
    {
        public OnlineException(string message, Exception inner = null) : base(message, inner) { }
    }

    /// <summary>How two PCs find each other. It starts the network manager and nothing else.</summary>
    internal interface IRoomLink
    {
        /// <returns>What the other player has to type.</returns>
        Task<string> Create();
        Task Join(string code);
        Task Leave();
    }

    /// <summary>Through the servers of Unity: a short code, and nobody has to open a port or show their address.</summary>
    internal sealed class RelayLink : IRoomLink
    {
        private ISession session;

        public async Task<string> Create()
        {
            await SignIn();
            session = await MultiplayerService.Instance.CreateSessionAsync(new SessionOptions { MaxPlayers = 2, IsPrivate = true }.WithRelayNetwork());
            return session.Code;
        }

        public async Task Join(string code)
        {
            await SignIn();
            session = await MultiplayerService.Instance.JoinSessionByCodeAsync(code);
        }

        public async Task Leave()
        {
            if (session == null) return;
            ISession leaving = session;
            session = null;
            if (leaving.IsHost) await leaving.AsHost().DeleteAsync();
            else await leaving.LeaveAsync();
        }

        /// <summary>Anonymous: it asks the player for nothing.</summary>
        private static async Task SignIn()
        {
            if (string.IsNullOrEmpty(Application.cloudProjectId))
                throw new OnlineException("Esta versión del juego todavía no está vinculada a Unity Cloud.");
            if (UnityServices.State != ServicesInitializationState.Initialized) await UnityServices.InitializeAsync(Options());
            if (!AuthenticationService.Instance.IsSignedIn) await AuthenticationService.Instance.SignInAnonymouslyAsync();
        }

        /// <summary>Two copies on the same PC need "-profile name", or Unity takes them for the same player.</summary>
        private static InitializationOptions Options()
        {
            var options = new InitializationOptions();
            string profile = CommandLine.Value("-profile");
            return profile == null ? options : options.SetProfile(profile);
        }
    }

    /// <summary>Two copies on the same PC, without internet. For tests: the game uses it with "-direct".</summary>
    internal sealed class DirectLink : IRoomLink
    {
        private const string Address = "127.0.0.1";

        private readonly NetworkManager manager;
        private readonly ushort port;

        public DirectLink(NetworkManager manager, ushort port)
        {
            this.manager = manager;
            this.port = port;
        }

        public Task<string> Create()
        {
            Transport.SetConnectionData(true, Address, port, Address);
            if (!manager.StartHost()) throw new OnlineException("No se pudo abrir la partida en esta PC.");
            return Task.FromResult("LOCAL1");
        }

        public Task Join(string code)
        {
            Transport.SetConnectionData(true, Address, port);
            if (!manager.StartClient()) throw new OnlineException("No se pudo entrar a la partida en esta PC.");
            return Task.CompletedTask;
        }

        public Task Leave()
        {
            manager.Shutdown();
            return Task.CompletedTask;
        }

        private UnityTransport Transport => (UnityTransport)manager.NetworkConfig.NetworkTransport;
    }

    internal static class CommandLine
    {
        public static bool Has(string name) => Array.IndexOf(Environment.GetCommandLineArgs(), name) >= 0;

        public static string Value(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, name);
            return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
        }
    }
}
