//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using NosCore.Packets.ClientPackets;
using NosCore.Packets.ClientPackets.CharacterSelectionScreen;
using NosCore.Packets.ClientPackets.Infrastructure;
using NosCore.Packets.ClientPackets.Login;
using NosCore.Packets.ClientPackets.Movement;
using NosCore.Packets.ClientPackets.Player;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.CharacterSelectionScreen;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Packets.ServerPackets.Login;
using NosCore.Packets.ServerPackets.MiniMap;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Shared.Enumerations;

namespace NosCore.EndToEnd.Tests.Infrastructure
{
    // A game client without the game: it logs in, opens the world session and exchanges packet
    // lines with the servers over real sockets, the way the client does.
    public sealed class TestClient : IAsyncDisposable
    {
        public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(10);

        // A world's first character loads what every later one reuses and takes several seconds
        // longer, which on a busy runner can pass the usual timeout.
        private static readonly TimeSpan ArrivalTimeout = TimeSpan.FromSeconds(30);

        // What the servers have to say about an expectation that fails, added to its message.
        // The argument is whether the server closed this client's connection.
        public static Func<bool, string>? ServerDiagnosis { get; set; }

        private readonly string _account;
        private readonly string _password;
        private readonly string _host;
        private readonly int _loginPort;
        private readonly List<Arrival> _received = new();
        private TaskCompletionSource _arrived = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly CancellationTokenSource _closing = new();
        private TcpClient? _world;
        private Task? _reading;
        private int _session;
        private int _counter = Random.Shared.Next(1000, 30000);
        private int _cursor;
        private bool _disconnected;
        private bool _left;
        private readonly ExchangeRecorder? _recorder = ExchangeRecorder.Create();

        private readonly int _channel;
        private byte _slot;
        private bool _comesBack = true;

        public TestClient(string host, int loginPort, string account, string password = "test", int channel = 0)
        {
            _host = host;
            _loginPort = loginPort;
            _account = account;
            _password = password;
            _channel = channel;
        }

        // The connection to the world servers, when it is not the plain one.
        public BadLine? Line { get; init; }

        public long CharacterId { get; private set; }

        public bool IsPlaying => CharacterId != 0 && !Volatile.Read(ref _disconnected);

        // The speed the server last gave this character, on entering or since.
        public int Speed => Since<CondPacket>(0).LastOrDefault(p => p.VisualType == VisualType.Player && p.VisualId == CharacterId)?.Speed ?? 0;

        // Every packet received so far, oldest first.
        public IReadOnlyList<IPacket> Received => Since(0);

        // The login server's answer to this account: the world to connect to, or the refusal.
        public async Task<LoginReply> LoginAsync()
        {
            var line = Wire.Serialize(new NoS0575Packet
            {
                SessionId = Random.Shared.Next(100000, 9999999),
                Username = _account,
                Password = Convert.ToHexString(SHA512.HashData(ClientCipher.Text.GetBytes(_password))),
                ClientId = Guid.NewGuid(),
                UnknownYet = "006548C6",
                RegionType = RegionType.EN,
                ClientVersion = new ClientVersionSubPacket { Major = 0, Minor = 9, Fix = 3, SubFix = 3125 },
                Md5String = "458E0876581FA9A6EFE00A28AA8E75F2",
            });
            using var login = new TcpClient();
            await InTimeAsync(token => login.ConnectAsync(_host, _loginPort, token), "The login server took no connection");
            var stream = login.GetStream();
            await InTimeAsync(token => stream.WriteAsync(ClientCipher.EncodeLogin(line), token), "The login server took no login");

            var bytes = new List<byte>();
            var buffer = new byte[8192];
            using var timeout = new CancellationTokenSource(DefaultTimeout);
            while (!ClientCipher.IsCompleteLoginReply(bytes.ToArray()))
            {
                int read;
                try
                {
                    read = await stream.ReadAsync(buffer, timeout.Token);
                }
                catch (OperationCanceledException)
                {
                    throw new TimeoutException($"No login reply within {DefaultTimeout.TotalSeconds:0.#} s." + ServerDiagnosis?.Invoke(true));
                }

                if (read == 0)
                {
                    break;
                }

                bytes.AddRange(buffer.AsSpan(0, read).ToArray());
            }

            return new LoginReply(bytes.Count == 0 ? null : Wire.Deserialize(ClientCipher.DecodeLoginReply(bytes.ToArray())));
        }

        // Logs in and opens the world session; the character list is in Received afterwards.
        public async Task ConnectAsync()
        {
            await OpenSessionAsync();
            await ExpectAsync<ClistEndPacket>();
        }

        // Goes no further than the account and the password, for an account that is asked for a code next.
        public async Task OpenSessionAsync()
        {
            var reply = await LoginAsync();
            if (reply.Channels.Count <= _channel)
            {
                throw new InvalidOperationException($"No channel {_channel} in the login reply: {reply}" + ServerDiagnosis?.Invoke(true));
            }

            _session = reply.Accepted?.SessionId ?? 0;
            await OpenWorldAsync(reply.Channels[_channel].Host, reply.Channels[_channel].Port);
            // The session opens with the account and the password as bare lines, before any packet.
            await SendLineAsync($"{_account} ORG 0");
            await SendLineAsync(_password);
        }

        // Selects the character in a slot and starts the game; returns what the server sent for it.
        public async Task<IReadOnlyList<IPacket>> EnterWorldAsync(byte slot)
        {
            if (_world == null)
            {
                await ConnectAsync();
            }

            var mark = Mark();
            await StartGameAsync(slot);
            await ArriveAsync();
            return Since(mark);
        }

        // Selects the character and goes no further, as a client that is still loading.
        public async Task SelectAsync(byte slot)
        {
            if (_world == null)
            {
                await ConnectAsync();
            }

            _slot = slot;
            await SendAsync(new SelectPacket { Slot = slot });
            await ExpectAsync<OkPacket>(timeout: ArrivalTimeout);
        }

        // Finishes the entry that SelectAsync began; returns what the server sent for it.
        public async Task<IReadOnlyList<IPacket>> FinishLoadingAsync()
        {
            var mark = Mark();
            await SendAsync(new GameStartPacket());
            await SendAsync(new LbsPacket { Type = 0 });
            await ArriveAsync();
            return Since(mark);
        }

        // Selects the character and starts the game, without waiting for the map: for a character
        // the world hands on to another channel.
        public async Task StartGameAsync(byte slot)
        {
            await SelectAsync(slot);
            await SendAsync(new GameStartPacket());
            await SendAsync(new LbsPacket { Type = 0 });
        }

        // Goes where an mz packet sends the character, as the client does: the world it leaves
        // closes the connection, a new one opens on the same session and dac picks the character up.
        public async Task<IReadOnlyList<IPacket>> FollowAsync(MzPacket destination)
        {
            // A login of someone in Glacernon is handed on to its channel first.
            _comesBack &= destination.Port != Harness.Stack.Act4Port;
            if (_reading != null)
            {
                await _reading.WaitAsync(DefaultTimeout);
            }

            var mark = await ClaimAsync(destination, _account);
            await ExpectAsync<OkPacket>(timeout: ArrivalTimeout);
            await SendAsync(new GameStartPacket());
            await SendAsync(new LbsPacket { Type = 0 });
            await ArriveAsync();
            return Since(mark);
        }

        // Opens a session of its own on the channel an mz packet names and asks for the character
        // handed over there under an account's name, as a client that is not the one handed over would.
        public async Task<int> ClaimAsync(MzPacket destination, string account)
        {
            _world?.Dispose();
            if (_reading != null)
            {
                await _reading.WaitAsync(DefaultTimeout);
            }

            _disconnected = false;
            await OpenWorldAsync(destination.Ip, destination.Port);
            var mark = Mark();
            await SendAsync(new DacPacket(account) { Slot = destination.CharacterSlot });
            return mark;
        }

        private async Task OpenWorldAsync(string host, int port)
        {
            var world = _world = await ConnectWorldAsync(host, port);
            await InTimeAsync(token => world.GetStream().WriteAsync(ClientCipher.EncodeSession(_counter++, _session), token),
                "The world server took no session");
            _reading = Task.Run(ReadLoopAsync);
            await Task.Delay(200);
        }

        private async Task<TcpClient> ConnectWorldAsync(string host, int port)
        {
            TcpClient? world = null;
            await InTimeAsync(async token => world = await ConnectAsync(token), "The world server took no connection");
            return world ?? throw new InvalidOperationException("Not connected to a world server");

            async Task<TcpClient> ConnectAsync(CancellationToken token)
            {
                if (Line != null)
                {
                    return await Line.ConnectAsync(host, port, token);
                }

                var plain = new TcpClient { NoDelay = true };
                await plain.ConnectAsync(host, port, token);
                return plain;
            }
        }

        private async Task ArriveAsync()
        {
            CharacterId = (await ExpectAsync<CInfoPacket>(timeout: ArrivalTimeout)).CharacterId;
            await ExpectAsync<CMapPacket>();
            await ExpectAsync<CondPacket>(p => p.VisualType == VisualType.Player, "own speed");
            // The map's packets come first and game_start carries on after them; the fish log right
            // after the title list is the last packet it always sends, so nothing of the login is
            // left to arrive once it is here. The server lets the player into events and the like
            // a moment later, when it is done with the entry.
            await ExpectAsync<FishPacket>();
            await HandledAsync();
            SeenAlikeCheck.Arrived(this);
        }

        // One step, as the client sends it: the cell, its checksum and the speed the server gave.
        public Task WalkAsync(short x, short y) => SendAsync(new WalkPacket
        {
            XCoordinate = x,
            YCoordinate = y,
            CheckSum = (byte)((x + y) % 3 % 2),
            Speed = (short)Speed,
        });

        // Returns once the server has handled every packet sent before this call: it handles one
        // client's packets in order, and a character's info card is only ever sent when asked for.
        public async Task HandledAsync()
        {
            var asked = Mark();
            await SendAsync(new ReqInfoPacket { ReqType = ReqInfoType.PlayerInfo, TargetVNum = CharacterId });
            await ExpectSinceAsync<TcInfoPacket>(asked, null, "own info card");
        }

        public Task SendAsync(IPacket packet) => SendLineAsync(Wire.Serialize(packet));

        private async Task SendLineAsync(string line)
        {
            var world = _world ?? throw new InvalidOperationException("Not connected to a world server");
            var counter = _counter;
            _counter = _counter >= 65534 ? 0 : _counter + 1;
            _recorder?.Record("Client", line);
            await InTimeAsync(token => world.GetStream().WriteAsync(ClientCipher.EncodeWorld($"{counter} {line}", _session), token),
                $"The world server did not take '{line.Split(' ')[0]}'");
        }

        // A server that no longer reads leaves a write waiting once the socket's buffers are full.
        private static async Task InTimeAsync(Func<CancellationToken, ValueTask> work, string failure)
        {
            using var timeout = new CancellationTokenSource(DefaultTimeout);
            try
            {
                await work(timeout.Token);
            }
            catch (OperationCanceledException)
            {
                throw new TimeoutException($"{failure} within {DefaultTimeout.TotalSeconds:0.#} s." + ServerDiagnosis?.Invoke(true));
            }
        }

        // A position in what has been received, to read from later with Since.
        public int Mark()
        {
            lock (_received)
            {
                return _received.Count;
            }
        }

        public IReadOnlyList<IPacket> Since(int mark)
        {
            lock (_received)
            {
                return _received.Skip(mark).Select(arrival => arrival.Packet).ToList();
            }
        }

        public IEnumerable<T> Since<T>(int mark) where T : class, IPacket => Since(mark).OfType<T>();

        // The next packet of this type, matching when a condition is given, after the last one an
        // Expect returned. Fails the test when none arrives in time.
        public async Task<T> ExpectAsync<T>(Func<T, bool>? matches = null, string? description = null, TimeSpan? timeout = null)
            where T : class, IPacket =>
            (T)(await ExpectAsync(Is(matches), description ?? typeof(T).Name, timeout)).Packet;

        // A packet received at or after a mark, wherever it falls among the others. For when two
        // packets answer one action and their order is not the point.
        public async Task<T> ExpectSinceAsync<T>(int mark, Func<T, bool>? matches = null, string? description = null, TimeSpan? timeout = null)
            where T : class, IPacket =>
            (T)(await ExpectSinceAsync(mark, Is(matches), description ?? typeof(T).Name, timeout)).Packet;

        // Whether nothing matching has arrived since a mark, once the given time has passed. An
        // Expect moves past the packets before the one it returns, so an absence is asserted
        // from a mark taken before the action instead.
        public Task<bool> NoneSinceAsync<T>(int mark, Func<T, bool>? matches, TimeSpan after) where T : class, IPacket =>
            NoneSinceAsync(mark, Is(matches), after);

        // The next matching packet, or null when none arrives in time. Use it to assert that
        // something is not sent.
        public async Task<T?> WaitAsync<T>(Func<T, bool>? matches, TimeSpan timeout) where T : class, IPacket =>
            (await WaitAsync(Is(matches), timeout))?.Packet as T;

        // A packet received at or after a mark, or null when none arrives in time.
        public async Task<T?> WaitSinceAsync<T>(int mark, Func<T, bool>? matches, TimeSpan timeout) where T : class, IPacket =>
            (await WaitSinceAsync(mark, Is(matches), timeout))?.Packet as T;

        // Whether the server has closed the connection by the end of the given time.
        public async Task<bool> ClosedWithinAsync(TimeSpan timeout)
        {
            var waited = Stopwatch.StartNew();
            while (true)
            {
                var (_, next) = ArrivalsAndNext(int.MaxValue);
                if (Volatile.Read(ref _disconnected))
                {
                    return true;
                }

                if (!await ArrivesWithinAsync(next, timeout - waited.Elapsed))
                {
                    return Volatile.Read(ref _disconnected);
                }
            }
        }

        private static Func<Arrival, bool> Is<T>(Func<T, bool>? matches) where T : class, IPacket =>
            arrival => arrival.Packet is T packet && (matches == null || matches(packet));

        private async Task<Arrival> ExpectAsync(Func<Arrival, bool> matches, string description, TimeSpan? timeout)
        {
            var arrival = await WaitAsync(matches, timeout ?? DefaultTimeout);
            return arrival ?? throw NotReceived(description, timeout ?? DefaultTimeout, "Last packets", Arrivals(0).TakeLast(15));
        }

        private async Task<Arrival> ExpectSinceAsync(int mark, Func<Arrival, bool> matches, string description, TimeSpan? timeout)
        {
            var limit = timeout ?? DefaultTimeout;
            return await WaitSinceAsync(mark, matches, limit)
                ?? throw NotReceived(description, limit, "Received since", Arrivals(mark).TakeLast(15));
        }

        private async Task<Arrival?> WaitSinceAsync(int mark, Func<Arrival, bool> matches, TimeSpan timeout)
        {
            var waited = Stopwatch.StartNew();
            while (true)
            {
                var (arrivals, next) = ArrivalsAndNext(mark);
                var found = arrivals.FirstOrDefault(matches);
                if (found != null)
                {
                    return found;
                }

                if (!await ArrivesWithinAsync(next, timeout - waited.Elapsed))
                {
                    return null;
                }
            }
        }

        private async Task<bool> NoneSinceAsync(int mark, Func<Arrival, bool> matches, TimeSpan after)
        {
            await Task.Delay(after);
            return !Arrivals(mark).Any(matches);
        }

        private async Task<Arrival?> WaitAsync(Func<Arrival, bool> matches, TimeSpan timeout)
        {
            var waited = Stopwatch.StartNew();
            while (true)
            {
                Task next;
                lock (_received)
                {
                    next = _arrived.Task;
                    for (; _cursor < _received.Count; _cursor++)
                    {
                        if (matches(_received[_cursor]))
                        {
                            return _received[_cursor++];
                        }
                    }
                }

                if (!await ArrivesWithinAsync(next, timeout - waited.Elapsed))
                {
                    return null;
                }
            }
        }

        private List<Arrival> Arrivals(int mark) => ArrivalsAndNext(mark).Arrivals;

        // What has come since the mark, and a task that completes when anything more comes.
        private (List<Arrival> Arrivals, Task Next) ArrivalsAndNext(int mark)
        {
            lock (_received)
            {
                return (_received.Skip(mark).ToList(), _arrived.Task);
            }
        }

        private static async Task<bool> ArrivesWithinAsync(Task next, TimeSpan left)
        {
            if (left <= TimeSpan.Zero)
            {
                return false;
            }

            try
            {
                await next.WaitAsync(left);
                return true;
            }
            catch (TimeoutException)
            {
                return false;
            }
        }

        private void Signal(Action? record = null)
        {
            TaskCompletionSource arrived;
            lock (_received)
            {
                record?.Invoke();
                arrived = _arrived;
                _arrived = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            }

            arrived.TrySetResult();
        }

        private TimeoutException NotReceived(string description, TimeSpan limit, string listed, IEnumerable<Arrival> arrivals) =>
            new($"No '{description}' packet within {limit.TotalSeconds:0.#} s" +
                $"{(_disconnected ? " (the server closed the connection)" : string.Empty)}. {listed}:{Environment.NewLine}" +
                string.Join(Environment.NewLine, arrivals.Select(arrival => "  " + arrival)) +
                ServerDiagnosis?.Invoke(_disconnected));

        private async Task ReadLoopAsync()
        {
            var world = _world ?? throw new InvalidOperationException("Not connected to a world server");
            var pending = new List<byte>();
            var buffer = new byte[16384];
            try
            {
                var stream = world.GetStream();
                while (!_closing.IsCancellationRequested)
                {
                    var read = await stream.ReadAsync(buffer, _closing.Token);
                    if (read == 0)
                    {
                        break;
                    }

                    pending.AddRange(buffer.AsSpan(0, read).ToArray());
                    var packets = ClientCipher.DecodeWorld(pending);
                    if (packets.Count == 0)
                    {
                        continue;
                    }

                    packets.ForEach(packet => _recorder?.Record("Server", packet));
                    var arrivals = packets.Select(Arrival.Of).ToList();
                    Signal(() => _received.AddRange(arrivals));
                }
            }
            catch (Exception ex) when (ex is OperationCanceledException or System.IO.IOException or ObjectDisposedException)
            {
            }

            _disconnected = true;
            Signal();
        }

        // The connection drops without the player leaving the game first.
        public async Task LoseConnectionAsync()
        {
            _world?.Dispose();
            if (_reading != null)
            {
                await _reading.WaitAsync(DefaultTimeout);
            }
        }

        // The same player at the login screen again, only there to be compared with this one.
        public TestClient Again() => new(_host, _loginPort, _account, _password, _channel) { _comesBack = false };

        public async ValueTask DisposeAsync()
        {
            if (_left)
            {
                return;
            }

            _left = true;
            SeenAlikeCheck.Gone(this);
            await ReportLeavingAsync();
            _closing.Cancel();
            _world?.Dispose();
            if (_reading != null)
            {
                await _reading;
            }

            _closing.Dispose();
            _recorder?.Dispose();
        }

        // Only a client that is still playing has windows to compare.
        private async Task ReportLeavingAsync()
        {
            if (!_comesBack || _disconnected || CharacterId == 0 || _loginPort != Harness.Stack.LoginPort)
            {
                return;
            }

            try
            {
                await HandledAsync();
                await SeenAlikeCheck.LeavingAsync(this);
                await ComingBackCheck.LeavingAsync(this, _slot);
            }
            catch (Exception ex) when (ex is TimeoutException or System.IO.IOException or ObjectDisposedException)
            {
            }
        }
    }

    // A packet as it came off the wire; the line is kept to describe the packet when an expectation fails.
    internal sealed record Arrival(IPacket Packet, string Line)
    {
        public static Arrival Of(string line) => new(Wire.Deserialize(line), line);

        public override string ToString()
        {
            var shown = Packet is UndecodedPacket undecoded ? $"{undecoded.Reason}: {Line}" : Line;
            return shown.Length <= 120 ? shown : shown[..120] + "...";
        }
    }

    public sealed record LoginReply(IPacket? Packet)
    {
        public NsTestPacket? Accepted => Packet as NsTestPacket;

        public FailcPacket? Refusal => Packet as FailcPacket;

        public IReadOnlyList<(string Host, int Port)> Channels =>
            Accepted?.SubPacket?.OfType<NsTeStSubPacket>()
                .Where(server => server is { Host: not null and not "-1", Port: > 0 })
                .Select(server => (server.Host ?? string.Empty, server.Port ?? 0)).ToList() ?? [];

        public (string Host, int Port)? World => Channels.Count > 0 ? Channels[0] : null;

        public override string ToString() => Packet == null ? "no reply" : Wire.Serialize(Packet);
    }
}
