using System;
using System.IO;
using System.Threading.Tasks;
using FourPillars.Combat;
using FourPillars.Core;
using FourPillars.Match;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Multiplayer;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FourPillars.Net
{
    /// <summary>
    /// A room for two and the matches they play in it. It lives across scenes until someone leaves.
    /// The host sends what the guest may see many times a second; the guest sends where it is and what it wants to do.
    /// </summary>
    [DefaultExecutionOrder(20)]
    public sealed class NetMatch : OnlineMatch
    {
        private enum Message : byte
        {
            // From the host.
            Start, Snapshot, Events, Relocate, Leap, Refused,
            // From the guest.
            Loaded, Move, Use, BreakFree, CancelCast, Ready, Again,
            // From both.
            Build
        }

        private const int StepsPerSnapshot = 2;
        // Bigger than this it does not fit in one packet, so it goes in parts.
        private const int PacketLimit = 1100;
        private const int TimeoutMilliseconds = 10000;
        // The guest moves its own body. This is how far it can get from what its speed allows.
        private const float SpeedSlack = 1.3f, FreeDistance = 3f, MaxDistance = 10f;

        private NetworkManager manager;
        private IRoomLink link;
        private Handshake mine;
        private ulong? guestId;
        private bool isGuest, closed;

        // Of the current match.
        private byte number;
        private PracticeSetup setup;
        private SeriesRunner runner;
        private SeriesPhase phase;
        private bool guestLoaded;
        private string guestBuild;
        private string nextHostClass, nextGuestClass;
        private int steps;
        private uint sent, received;
        private byte relocations;
        private float allowance, lastMoveAt;
        // When the bodies of this PC last moved.
        private float movedAt;
        private MemoryStream events;
        private BinaryWriter eventWriter;

        /// <summary>Why the last room ended, for the menu. Null once read or if the player left.</summary>
        private static string notice;

        public override bool IsGuest => isGuest;
        public override bool IsRivalLoaded => isGuest || guestLoaded;

        /// <summary>Someone tried to enter and could not. For the host, while it waits.</summary>
        public event Action<string> Rejected;
        /// <summary>The room is over before any match.</summary>
        public event Action<string> Failed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => notice = null;

        public static string TakeNotice()
        {
            string text = notice;
            notice = null;
            return text;
        }

        /// <summary>A room that is not connected yet.</summary>
        public static NetMatch Open(string classId) => Open(Handshake.Mine(classId), DirectPort());

        /// <summary>"-direct", with a port or without it. Zero if it is not there.</summary>
        private static ushort DirectPort() =>
            !CommandLine.Has("-direct") ? (ushort)0 : ushort.TryParse(CommandLine.Value("-direct"), out ushort port) ? port : (ushort)7777;

        /// <param name="directPort">Zero to go through Unity Relay.</param>
        internal static NetMatch Open(Handshake handshake, ushort directPort)
        {
            // Without focus the game would stop answering the other player.
            Application.runInBackground = true;
            var room = new GameObject("Online match");
            DontDestroyOnLoad(room);
            var transport = room.AddComponent<UnityTransport>();
            transport.DisconnectTimeoutMS = TimeoutMilliseconds;
            var match = room.AddComponent<NetMatch>();
            match.mine = handshake;
            match.manager = room.AddComponent<NetworkManager>();
            match.manager.NetworkConfig = new NetworkConfig
            {
                NetworkTransport = transport,
                ConnectionApproval = true,
                ConnectionData = handshake.ToBytes(),
                // Each PC loads its scenes and nothing in them is a network object.
                EnableSceneManagement = false
            };
            match.manager.SetSingleton();
            match.link = directPort == 0 ? new RelayLink() : (IRoomLink)new DirectLink(match.manager, directPort);
            return match;
        }

        /// <returns>The code for the other player.</returns>
        public async Task<string> Create()
        {
            manager.ConnectionApprovalCallback = Approve;
            Listen();
            return await Try(link.Create());
        }

        public async Task Join(string code)
        {
            isGuest = true;
            Listen();
            await Try(Joined(code));
        }

        private async Task<bool> Joined(string code)
        {
            await link.Join(code);
            return true;
        }

        private async Task<T> Try<T>(Task<T> connecting)
        {
            try
            {
                return await connecting;
            }
            catch (Exception problem)
            {
                // If the host refused, it already said why.
                if (closed) return default;
                if (!(problem is OnlineException)) Debug.LogWarning(problem);
                End(Explain(problem));
                return default;
            }
        }

        private static string Explain(Exception problem)
        {
            if (problem is OnlineException) return problem.Message;
            // With a letter that no code uses, Unity answers "Unknown" and only the message says it.
            if (problem is SessionException session && (session.Error == SessionError.SessionNotFound || session.Error == SessionError.InvalidSessionIdentifier || session.Error == SessionError.InvalidParameter
                || session.Message.Contains("session code")))
                return "No hay ninguna partida con ese código.";
            return "No se pudo conectar. Revisá la conexión a internet y probá otra vez.";
        }

        private void Listen()
        {
            manager.OnClientConnectedCallback += Connected;
            manager.OnClientDisconnectCallback += Disconnected;
            manager.OnTransportFailure += TransportFailed;
            manager.OnServerStarted += ListenToMessages;
            manager.OnClientStarted += ListenToMessages;
        }

        private void ListenToMessages()
        {
            // The host starts as both.
            manager.CustomMessagingManager.OnUnnamedMessage -= Receive;
            manager.CustomMessagingManager.OnUnnamedMessage += Receive;
        }

        private void Approve(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            response.CreatePlayerObject = false;
            if (request.ClientNetworkId == NetworkManager.ServerClientId)
            {
                response.Approved = true;
                return;
            }

            bool known = Handshake.TryRead(request.Payload, out Handshake guest);
            string problem = guestId != null ? "La partida ya está completa."
                : known ? guest.Problem(mine) : "Tienen versiones distintas del juego. Los dos necesitan la misma.";
            response.Approved = problem == null;
            response.Reason = problem;
            if (problem != null)
            {
                Rejected?.Invoke(problem);
                return;
            }
            guestId = request.ClientNetworkId;
            nextHostClass = mine.ClassId;
            nextGuestClass = guest.ClassId;
        }

        private void Connected(ulong client)
        {
            if (!isGuest && client == guestId) StartMatch();
        }

        private void Disconnected(ulong client)
        {
            if (isGuest) End(string.IsNullOrEmpty(manager.DisconnectReason) ? Current == this ? "Se cortó la conexión con tu rival." : "No se pudo entrar a la partida." : manager.DisconnectReason);
            else if (client == guestId) End("Tu rival salió de la partida.");
        }

        private void TransportFailed() => End("Se cortó la conexión.");

        public override void Leave() => Close();

        /// <summary>Tells the player why and goes back to the menu if there was a match.</summary>
        private void End(string reason)
        {
            if (closed) return;
            bool playing = Current == this;
            Close();
            if (playing)
            {
                notice = reason;
                SceneManager.LoadScene(SceneNames.MainMenu);
            }
            else Failed?.Invoke(reason);
        }

        private async void Close()
        {
            if (closed) return;
            closed = true;
            if (Current == this) Current = null;
            manager.OnClientConnectedCallback -= Connected;
            manager.OnClientDisconnectCallback -= Disconnected;
            manager.OnTransportFailure -= TransportFailed;
            try
            {
                await link.Leave();
            }
            catch (Exception problem)
            {
                // The room is lost anyway: Unity deletes it by itself after a while.
                Debug.LogWarning(problem);
            }
            if (this == null) return;
            if (manager.IsListening && !manager.ShutdownInProgress) manager.Shutdown();
            // It says goodbye on its next update.
            while (this != null && manager.ShutdownInProgress) await Task.Yield();
            if (this != null) Destroy(gameObject);
        }

        private void OnDestroy()
        {
            closed = true;
            if (Current == this) Current = null;
        }

        private void StartMatch()
        {
            number++;
            byte[] start = Pack(Message.Start, w =>
            {
                w.Write(nextHostClass);
                w.Write(nextGuestClass);
            });
            Send(start);
            Open(nextHostClass, nextGuestClass);
        }

        private void Open(string hostClass, string guestClass)
        {
            Current = this;
            HostClass = nextHostClass = hostClass;
            GuestClass = nextGuestClass = guestClass;
            setup = null;
            runner = null;
            guestLoaded = false;
            guestBuild = null;
            relocations = 0;
            sent = received = 0;
            events = new MemoryStream();
            eventWriter = new BinaryWriter(events);
            IsReady = IsRivalReady = false;
            phase = SeriesPhase.Preparation;
            SceneManager.LoadScene(SceneNames.Match);
        }

        private CombatWorld World => setup.World;
        private CombatUnit Me => setup.Player.Fighter.Unit;
        private CombatUnit RivalUnit => setup.Rival.Unit;

        public override void Begin(PracticeSetup match)
        {
            setup = match;
            runner = match.GetComponent<SeriesRunner>();
            if (isGuest)
            {
                SendBuild(Message.Loaded);
                return;
            }
            CombatWorld world = match.World;
            world.Happened += e =>
            {
                // Not the last ones of a match that already gave way to another.
                if (setup == match) world.Write(eventWriter, e);
            };
            setup.Rival.Relocated += Relocate;
            setup.Rival.Leapt += SendLeap;
            if (guestBuild != null) Welcome();
        }

        /// <summary>The guest is in the arena too.</summary>
        private void Welcome()
        {
            guestLoaded = true;
            UseBuild(guestBuild);
            SendBuild(Message.Build);
            Relocate();
        }

        public override void BuildChanged(TalentBuild build)
        {
            // While the arena loads, it goes with the first greeting.
            if (setup != null && IsRivalLoaded) SendBuild(Message.Build);
        }

        private void SendBuild(Message message) => Send(Pack(message, w => w.Write(PlayerBuilds.Current(Me.Class.Id).Code)));

        private void UseBuild(string code)
        {
            // Outside a fight only. The one of the host is always good, because it checked it.
            if (!isGuest && !World.Truce && runner.Series != null) return;
            if (TalentBuild.TryParse(GameBalance.Current, code, out TalentBuild build, out _) && build.ClassId == RivalUnit.Class.Id && build.Problem() == null)
                World.SetBuild(RivalUnit, build);
        }

        public override void Ready()
        {
            if (isGuest) Send(Pack(Message.Ready));
            else MarkReady(host: true);
        }

        public override void PlayAgain(bool swapClass)
        {
            if (setup == null) return;
            string classId = swapClass ? Other(Me.Class.Id) : Me.Class.Id;
            if (isGuest) Send(Pack(Message.Again, w => w.Write(classId)));
            else WantAgain(host: true, classId);
        }

        private static string Other(string classId) => classId == HunterKit.ClassId ? RogueKit.ClassId : HunterKit.ClassId;

        private void MarkReady(bool host)
        {
            Series series = runner == null ? null : runner.Series;
            if (series == null || (series.Phase != SeriesPhase.Preparation && series.Phase != SeriesPhase.Adjust)) return;
            if (!Agree(host)) return;
            IsReady = IsRivalReady = false;
            series.Ready();
        }

        private void WantAgain(bool host, string classId)
        {
            if (runner.Series?.Phase != SeriesPhase.Finished || !Handshake.HasClass(classId)) return;
            if (host) nextHostClass = classId;
            else nextGuestClass = classId;
            if (Agree(host)) StartMatch();
        }

        private bool Agree(bool host)
        {
            if (host) IsReady = true;
            else IsRivalReady = true;
            return IsReady && IsRivalReady;
        }

        public override CastResult Use(AbilityDefinition ability, CombatUnit target, Vector3 point)
        {
            // Another match is already on its way.
            if (setup == null) return CastResult.NotAllowed;
            if (ability.Target == TargetKind.Enemy && target != null) CombatWorld.FaceTarget(Me, target);
            CastResult result = World.CanUse(Me, ability, target, point);
            // A wait is for the host to decide: it may keep it for a moment later.
            if (result != CastResult.Started && result != CastResult.GlobalCooldown && result != CastResult.Busy) return result;
            Send(Pack(Message.Use, w =>
            {
                WritePlace(w);
                w.Write(ability.Id);
                Write(w, point);
            }));
            return CastResult.Queued;
        }

        public override void BreakFree() => Send(Pack(Message.BreakFree));
        public override void CancelCast() => Send(Pack(Message.CancelCast));

        /// <summary>An ability or a new round moved the guest: until it knows, what it says about its place is old.</summary>
        private void Relocate()
        {
            if (!guestLoaded) return;
            relocations++;
            allowance = FreeDistance;
            Send(Pack(Message.Relocate, w =>
            {
                w.Write(relocations);
                Write(w, RivalUnit.Position);
                Write(w, RivalUnit.Forward);
            }));
        }

        private void SendLeap(Leap leap)
        {
            if (!guestLoaded) return;
            allowance += leap.Displacement.magnitude * SpeedSlack;
            Send(Pack(Message.Leap, w =>
            {
                Write(w, leap.Displacement);
                w.Write(leap.Seconds);
            }));
        }

        // After the fighters.
        private void Update() => movedAt = Time.time;

        private void FixedUpdate()
        {
            if (closed || setup == null || !IsRivalLoaded) return;
            if (isGuest)
            {
                Send(Pack(Message.Move, WritePlace), reliable: false);
                return;
            }
            if (runner.Series == null) return;
            if (runner.Series.Phase != phase)
            {
                phase = runner.Series.Phase;
                IsReady = IsRivalReady = false;
            }
            if (events.Length > 0)
            {
                byte[] happened = events.ToArray();
                events.SetLength(0);
                Send(Pack(Message.Events, w => w.Write(happened)));
            }
            if (++steps % StepsPerSnapshot == 0) Send(Pack(Message.Snapshot, WriteSnapshot), reliable: false);
        }

        private void WriteSnapshot(BinaryWriter writer)
        {
            Series series = runner.Series;
            writer.Write(++sent);
            writer.Write(movedAt);
            writer.Write((byte)series.Phase);
            writer.Write(series.TimeLeft);
            writer.Write((byte)series.WinsOf(1));
            writer.Write((byte)series.WinsOf(2));
            writer.Write((byte)series.LastWinner);
            writer.Write(series.SidesSwapped);
            writer.Write(IsReady);
            writer.Write(IsRivalReady);
            World.Write(writer, RivalUnit);
        }

        private void ReadSnapshot(BinaryReader reader)
        {
            uint order = reader.ReadUInt32();
            float time = reader.ReadSingle();
            if (order <= received || runner.Series == null) return;
            received = order;
            var now = (SeriesPhase)reader.ReadByte();
            float timeLeft = reader.ReadSingle();
            int wins1 = reader.ReadByte(), wins2 = reader.ReadByte(), lastWinner = reader.ReadByte();
            bool sidesSwapped = reader.ReadBoolean();
            // The other way round: what the host calls its own is the rival here.
            IsRivalReady = reader.ReadBoolean();
            IsReady = reader.ReadBoolean();
            World.Read(reader, Me);
            foreach (CombatUnit unit in World.Units) unit.NetTime = time;
            runner.Series.Show(now, timeLeft, wins1, wins2, lastWinner, sidesSwapped);
        }

        private void WritePlace(BinaryWriter writer)
        {
            writer.Write(++sent);
            writer.Write(movedAt);
            writer.Write(relocations);
            Write(writer, Me.Position);
            Write(writer, Me.Forward);
            writer.Write(Me.IsMoving);
            writer.Write(World.IndexOf(Me.Target));
        }

        private void ReadPlace(BinaryReader reader)
        {
            uint order = reader.ReadUInt32();
            float time = reader.ReadSingle();
            byte known = reader.ReadByte();
            Vector3 position = ReadVector(reader), forward = ReadVector(reader);
            bool moving = reader.ReadBoolean();
            CombatUnit target = World.UnitAt(reader.ReadByte());
            if (order <= received) return;
            received = order;

            CombatUnit unit = RivalUnit;
            unit.Target = CombatWorld.CanTarget(unit, target) ? target : null;
            if (known != relocations || !IsNumber(position) || !IsNumber(forward) || forward.sqrMagnitude < 0.01f) return;
            float seconds = Time.fixedTime - lastMoveAt;
            lastMoveAt = Time.fixedTime;
            if (unit.CanMove || unit.Has(ControlCategory.Disorient))
                allowance = Mathf.Max(allowance, Mathf.Min(MaxDistance, allowance + World.MoveSpeed(unit) * SpeedSlack * seconds));
            float distance = Vector3.ProjectOnPlane(position - unit.NetPosition, Vector3.up).magnitude;
            if (distance > allowance)
            {
                Debug.Log($"The guest moved {distance:0.0} m and could only move {allowance:0.0}.");
                Relocate();
                return;
            }
            allowance -= distance;
            unit.NetTime = time;
            unit.NetPosition = position;
            unit.NetForward = Vector3.ProjectOnPlane(forward, Vector3.up).normalized;
            unit.IsMoving = moving;
        }

        private void Receive(ulong sender, FastBufferReader buffer)
        {
            if (closed || (!isGuest && sender != guestId)) return;
            var bytes = new byte[buffer.Length - buffer.Position];
            buffer.ReadBytesSafe(ref bytes, bytes.Length);
            var reader = new BinaryReader(new MemoryStream(bytes));
            var message = (Message)reader.ReadByte();
            byte match = reader.ReadByte();
            if (isGuest && message == Message.Start)
            {
                number = match;
                Open(reader.ReadString(), reader.ReadString());
                return;
            }
            // From a match that already ended.
            if (match != number) return;
            if (isGuest) FromHost(message, reader);
            else FromGuest(message, reader);
        }

        private void FromHost(Message message, BinaryReader reader)
        {
            if (setup == null) return;
            switch (message)
            {
                case Message.Snapshot:
                    ReadSnapshot(reader);
                    break;
                case Message.Events:
                    while (reader.BaseStream.Position < reader.BaseStream.Length) World.ReadEvent(reader);
                    break;
                case Message.Relocate:
                    relocations = reader.ReadByte();
                    Me.Position = ReadVector(reader);
                    Me.Forward = ReadVector(reader);
                    break;
                case Message.Leap:
                    Me.PendingLeap = new Leap(ReadVector(reader), reader.ReadSingle());
                    break;
                case Message.Refused:
                    AbilityDefinition ability = Me.FindAbility(reader.ReadString());
                    if (ability != null) Refuse(ability, (CastResult)reader.ReadByte());
                    break;
                case Message.Build:
                    UseBuild(reader.ReadString());
                    break;
            }
        }

        private void FromGuest(Message message, BinaryReader reader)
        {
            if (message == Message.Loaded)
            {
                guestBuild = reader.ReadString();
                if (setup != null) Welcome();
                return;
            }
            if (!guestLoaded) return;
            switch (message)
            {
                case Message.Move:
                    ReadPlace(reader);
                    break;
                case Message.Use:
                    ReadPlace(reader);
                    UseForGuest(reader.ReadString(), ReadVector(reader));
                    break;
                case Message.BreakFree:
                    World.BreakFree(RivalUnit);
                    break;
                case Message.CancelCast:
                    World.CancelCast(RivalUnit);
                    break;
                case Message.Ready:
                    MarkReady(host: false);
                    break;
                case Message.Again:
                    WantAgain(host: false, reader.ReadString());
                    break;
                case Message.Build:
                    UseBuild(reader.ReadString());
                    break;
            }
        }

        private void UseForGuest(string id, Vector3 point)
        {
            AbilityDefinition ability = RivalUnit.FindAbility(id);
            if (ability == null || !IsNumber(point)) return;
            RivalUnit.Forward = RivalUnit.NetForward;
            CastResult result = World.Use(RivalUnit, ability, point: point);
            if (result == CastResult.Started || result == CastResult.Queued) return;
            Send(Pack(Message.Refused, w =>
            {
                w.Write(id);
                w.Write((byte)result);
            }));
        }

        private byte[] Pack(Message message, Action<BinaryWriter> body = null)
        {
            var stream = new MemoryStream();
            var writer = new BinaryWriter(stream);
            writer.Write((byte)message);
            writer.Write(number);
            body?.Invoke(writer);
            return stream.ToArray();
        }

        /// <param name="reliable">Without it, one that gets lost does not matter: another comes right behind.</param>
        private void Send(byte[] bytes, bool reliable = true)
        {
            if (closed || !manager.IsListening || manager.ShutdownInProgress) return;
            NetworkDelivery delivery = reliable || bytes.Length > PacketLimit ? NetworkDelivery.ReliableFragmentedSequenced : NetworkDelivery.UnreliableSequenced;
            using (var writer = new FastBufferWriter(bytes.Length, Allocator.Temp))
            {
                writer.WriteBytesSafe(bytes);
                manager.CustomMessagingManager.SendUnnamedMessage(isGuest ? NetworkManager.ServerClientId : guestId.Value, writer, delivery);
            }
        }

        private static bool IsNumber(Vector3 value)
        {
            float sum = value.x + value.y + value.z;
            return !float.IsNaN(sum) && !float.IsInfinity(sum);
        }

        private static void Write(BinaryWriter writer, Vector3 value)
        {
            writer.Write(value.x);
            writer.Write(value.y);
            writer.Write(value.z);
        }

        private static Vector3 ReadVector(BinaryReader reader) => new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
    }
}
