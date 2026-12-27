//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;

namespace NosCore.EndToEnd.Tests.Infrastructure
{
    // The master, login and world servers as the processes a deployment runs, built from this
    // checkout and pointed at a database of their own on ports of their own.
    public sealed class ServerStack : IAsyncDisposable
    {
        private static readonly TimeSpan StartTimeout = TimeSpan.FromSeconds(90);
        private static readonly TimeSpan ExitTimeout = TimeSpan.FromSeconds(30);

        private readonly List<ServerProcess> _servers = new();
        private readonly List<ServerProcess> _channels = new();
        private static int _listers;
        private readonly List<string> _configurations = new();

        private ServerStack(int loginPort)
        {
            LoginPort = loginPort;
        }

        public string Host => "127.0.0.1";

        public int LoginPort { get; }

        // The world started as the Act 4 channel; it is not in the channel list.
        public int Act4Port { get; private set; }

        private ServerProcess? _act4;
        private ServerProcess? _master;
        private ServerProcess? _login;

        // One world server per channel, on one master and one login server.
        public const string WorldServer = "NosCore.WorldServer";
        private const string MasterServer = "NosCore.MasterServer";
        private const string LoginServer = "NosCore.LoginServer";
        private const int RealTimeChannel = 0;
        private const int RecentLines = 200;
        private const string ClockAdvanced = "The clock moved forward to ";

        public static async Task<ServerStack> StartAsync(TestDatabase database, int channels = 2, bool act4 = true)
        {
            var root = RepositoryRoot();
            var binaries = Path.Combine(root, "build", "net11.0");
            var stack = new ServerStack(FreePort());
            var environment = new Dictionary<string, string>
            {
                ["MASTER_PORT"] = FreePort().ToString(),
                ["LOGIN_PORT"] = stack.LoginPort.ToString(),
            };

            try
            {
                var shared = stack.WriteConfiguration(root, database.Name, 0);
                stack._master = await stack.StartAsync(binaries, MasterServer, "Successfully Loaded", shared, environment);

                var login = stack.StartAsync(binaries, LoginServer, "Listening Port", shared, environment);
                var act4Starting = act4 ? stack.StartAct4Async(root, binaries, database.Name, environment) : null;
                var worlds = new List<Task<ServerProcess>>();
                for (var channel = 0; channel < channels; channel++)
                {
                    var port = FreePort();
                    var world = new Dictionary<string, string>(environment) { ["WORLD_PORT"] = port.ToString() };
                    worlds.Add(stack.StartAsync(binaries, WorldServer, "Successfully Loaded",
                        stack.WriteConfiguration(root, database.Name, port, testClock: true), world));
                }

                stack._channels.AddRange(await Task.WhenAll(worlds));
                stack._login = await login;
                stack._act4 = act4Starting == null ? null : await act4Starting;
                await stack.NumberChannelsAsListedAsync(database);
            }
            catch
            {
                await stack.DisposeAsync();
                throw;
            }

            return stack;
        }

        // The worlds load side by side, so they register with the master in no set order, and the login
        // server lists channels in the order they registered. A channel's number here is its place in that list.
        private async Task NumberChannelsAsListedAsync(TestDatabase database)
        {
            Player lister;
            await using (var context = database.CreateContext())
            {
                lister = await WorldData.AddPlayerAsync(context, $"Lister{Interlocked.Increment(ref _listers)}", WorldData.Town, 80, 116);
            }

            var waited = Stopwatch.StartNew();
            while (true)
            {
                await using var client = new TestClient(Host, LoginPort, lister.Account, WorldData.Password);
                IReadOnlyList<(string Host, int Port)> listed;
                try
                {
                    listed = (await client.LoginAsync()).Channels;
                }
                // The login server logs its port before it binds it.
                catch (SocketException) when (waited.Elapsed < StartTimeout)
                {
                    await Task.Delay(100);
                    continue;
                }

                if (listed.Count == _channels.Count)
                {
                    var order = listed.Select(channel => channel.Port).ToList();
                    _channels.Sort((a, b) => order.IndexOf(int.Parse(a.Variables["WORLD_PORT"]))
                        .CompareTo(order.IndexOf(int.Parse(b.Variables["WORLD_PORT"]))));
                    return;
                }

                if (waited.Elapsed > StartTimeout)
                {
                    throw new TimeoutException($"The login server lists {listed.Count} of {_channels.Count} channels.");
                }

                await Task.Delay(100);
            }
        }

        private Task<ServerProcess> StartAct4Async(string root, string binaries, string databaseName,
            Dictionary<string, string> environment)
        {
            Act4Port = FreePort();
            var act4 = new Dictionary<string, string>(environment)
            {
                ["WORLD_PORT"] = Act4Port.ToString(),
                ["ACT4_CHANNEL"] = "true",
            };
            return StartAsync(binaries, WorldServer, "Successfully Loaded",
                WriteConfiguration(root, databaseName, Act4Port, testClock: true), act4);
        }

        // One server on its own, for a scenario about how a server starts: what it wrote by the
        // time the expected line arrived. It is stopped before this returns.
        public static async Task<IReadOnlyList<string>> StartAloneAsync(string name, string databaseName, string expectedLine,
            Dictionary<string, string>? variables = null, params string[] arguments)
        {
            var root = RepositoryRoot();
            await using var stack = new ServerStack(FreePort());
            var environment = new Dictionary<string, string>
            {
                ["MASTER_PORT"] = FreePort().ToString(),
                ["LOGIN_PORT"] = stack.LoginPort.ToString(),
                ["WORLD_PORT"] = FreePort().ToString(),
                ["API_PORT"] = FreePort().ToString(),
            };
            foreach (var (key, value) in variables ?? [])
            {
                environment[key] = value;
            }

            await stack.StartAsync(Path.Combine(root, "build", "net11.0"), name, expectedLine,
                stack.WriteConfiguration(root, databaseName, 0), environment, arguments);
            return stack._servers.SelectMany(s => s.Output).ToList();
        }

        // Runs a server with a command instead of starting it, and returns its exit code.
        public static async Task<int> RunAloneAsync(string name, string databaseName, params string[] arguments)
        {
            var root = RepositoryRoot();
            await using var stack = new ServerStack(FreePort());
            var start = new ProcessStartInfo("dotnet")
            {
                WorkingDirectory = Path.Combine(root, "build", "net11.0"),
                UseShellExecute = false,
            };
            start.ArgumentList.Add(name + ".dll");
            foreach (var argument in arguments)
            {
                start.ArgumentList.Add(argument);
            }

            start.ArgumentList.Add("--config");
            start.ArgumentList.Add(stack.WriteConfiguration(root, databaseName, 0));
            using var process = Process.Start(start) ?? throw new InvalidOperationException($"{name} did not start");
            using var timeout = new CancellationTokenSource(StartTimeout);
            await process.WaitForExitAsync(timeout.Token);
            return process.ExitCode;
        }

        // Ends a server the way a crash does, with no chance to save or say goodbye.
        public Task KillMasterAsync() => Running(_master).StopAsync();

        public Task KillChannelAsync(int channel) => _channels[channel].StopAsync();

        // Stops a server the way an operator does; it has to be gone by the end of the given time.
        public Task ShutDownMasterAsync(TimeSpan within) => Running(_master).ShutDownAsync(within);

        public Task ShutDownLoginAsync(TimeSpan within) => Running(_login).ShutDownAsync(within);

        public Task ShutDownChannelAsync(int channel, TimeSpan within) => _channels[channel].ShutDownAsync(within);

        // Holds a channel still, as a stalled machine or a cut network would, with its players on it.
        public Task FreezeChannelAsync(int channel) => _channels[channel].SignalAsync("STOP");

        public Task ThawChannelAsync(int channel) => _channels[channel].SignalAsync("CONT");

        // Starts a killed server again on the same ports, configuration and database.
        public async Task StartMasterAgainAsync() => _master = await StartAgainAsync(Running(_master));

        public async Task StartChannelAgainAsync(int channel) => _channels[channel] = await StartAgainAsync(_channels[channel]);

        public async Task RestartAct4Async() => _act4 = await StartAgainAsync(Running(_act4));

        public async Task RestartLoginAsync() => _login = await StartAgainAsync(Running(_login));

        private static ServerProcess Running(ServerProcess? server) =>
            server ?? throw new InvalidOperationException("That server was not started.");

        private async Task<ServerProcess> StartAgainAsync(ServerProcess server)
        {
            await server.StopAsync();
            return await StartAsync(server.Binaries, server.Name, server.ReadyLine, server.Configuration, server.Variables);
        }

        // The lines a server wrote, from every run of it, for a scenario about what it reports.
        public IEnumerable<string> Lines(string server) =>
            _servers.Where(s => s.Name == server).SelectMany(s => s.Output);

        // What the servers wrote from their start until they were ready.
        public IEnumerable<string> StartupLines => _servers.SelectMany(server =>
            server.Output.TakeWhile(line => !line.Contains(server.ReadyLine, StringComparison.Ordinal))
                .Select(line => $"{server.Name}: {line}"));

        // Moves a channel's clock forward, with every timer and countdown on it, and returns the
        // time the channel reads afterwards. Scenarios on the first channel compare its times with the
        // real ones and with the master's, whichever scenarios ran before them, so its clock never moves.
        public Task<DateTimeOffset> AdvanceClockAsync(int channel, TimeSpan by) =>
            channel == RealTimeChannel && by != TimeSpan.Zero
                ? throw new ArgumentException("The first channel keeps the real time; play this scenario on another.", nameof(channel))
                : AdvanceClockAsync(_channels[channel], $"Channel {channel}", by);

        public Task<DateTimeOffset> AdvanceAct4ClockAsync(TimeSpan by) =>
            AdvanceClockAsync(_act4 ?? throw new InvalidOperationException("The Act 4 channel is not running."), "The Act 4 channel", by);

        private static async Task<DateTimeOffset> AdvanceClockAsync(ServerProcess world, string name, TimeSpan by)
        {
            while (world.ClockMoves.TryRead(out _))
            {
            }

            await world.WriteLineAsync($"advance {by:c}");
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            try
            {
                return await world.ClockMoves.ReadAsync(timeout.Token);
            }
            catch (OperationCanceledException)
            {
                throw new TimeoutException($"{name} did not move its clock forward.");
            }
        }

        // A connection the server closed is rarely explained by an error line, so that case also
        // gets the last lines of every level and the servers that are no longer running.
        public string Diagnose(bool connectionClosed)
        {
            var report = new StringBuilder();
            Append(report, "World server errors", Errors(WorldServer).TakeLast(6));
            Append(report, "Master server errors", Errors(MasterServer).TakeLast(6));
            Append(report, "Login server errors", Errors(LoginServer).TakeLast(6));
            if (connectionClosed)
            {
                Append(report, "Servers that stopped", _servers.Where(s => s.HasExited).Select(s => $"{s.Name} (exit code {s.ExitCode})"));
                Append(report, "World server log", _servers.Where(s => s.Name == WorldServer).SelectMany(s => s.Recent.TakeLast(25)));
                Append(report, "Login server log", _servers.Where(s => s.Name == LoginServer).SelectMany(s => s.Recent.TakeLast(25)));
            }

            return report.ToString();
        }

        private static void Append(StringBuilder report, string title, IEnumerable<string> lines)
        {
            var kept = lines.Select(line => "  " + (line.Length > 300 ? line[..300] : line)).ToList();
            if (kept.Count > 0)
            {
                report.AppendLine().Append(title).Append(':').AppendLine().AppendJoin(Environment.NewLine, kept);
            }
        }

        // An error line and the lines of its exception.
        public IEnumerable<string> Errors(string server)
        {
            foreach (var process in _servers.Where(s => s.Name == server))
            {
                var inError = false;
                foreach (var line in process.Output)
                {
                    var levelled = line.Length > 4 && line[4] == ' ' && line[..4].All(char.IsUpper);
                    inError = levelled ? line.StartsWith("EROR", StringComparison.Ordinal) : inError;
                    if (inError && !line.StartsWith("   at Microsoft.", StringComparison.Ordinal) && !line.StartsWith("   at System.", StringComparison.Ordinal))
                    {
                        yield return line.Length > 300 ? line[..300] : line;
                    }
                }
            }
        }

        private async Task<ServerProcess> StartAsync(string binaries, string name, string readyLine, string configuration,
            Dictionary<string, string> environment, params string[] arguments)
        {
            var assembly = Path.Combine(binaries, name + ".dll");
            if (!File.Exists(assembly))
            {
                throw new FileNotFoundException($"{name} is not built. Run 'dotnet build NosCore.sln' first.", assembly);
            }

            var start = new ProcessStartInfo("dotnet")
            {
                WorkingDirectory = binaries,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                RedirectStandardInput = true,
                UseShellExecute = false,
            };
            start.ArgumentList.Add(assembly);
            start.ArgumentList.Add("--config");
            start.ArgumentList.Add(configuration);
            foreach (var argument in arguments)
            {
                start.ArgumentList.Add(argument);
            }

            foreach (var (key, value) in environment)
            {
                start.Environment[key] = value;
            }

            var server = new ServerProcess(name, Process.Start(start) ?? throw new InvalidOperationException($"{name} did not start"))
            {
                Binaries = binaries,
                ReadyLine = readyLine,
                Configuration = configuration,
                Variables = environment,
            };
            _servers.Add(server);
            await server.WaitForAsync(readyLine, StartTimeout);
            return server;
        }

        // Every scenario moves its channel's clock, so a scheduled event can fall in any of them and its
        // countdown lands lines and windows in the middle of the scenario. Scenarios start the events they
        // test with $Event; only the ship, which announces nothing, keeps its schedule for the Act 4 crossing.
        private static readonly Regex ScheduledEventsButTheShip = new(@"(?m)^- Type: (?!Act4Ship\b)\w+\r?\n(?:[ \t]+\S.*\r?\n)*");

        // The address a world server announces is in its file, so each channel has its own copy.
        private string WriteConfiguration(string root, string databaseName, int worldPort, bool testClock = false)
        {
            var target = Path.Combine(Path.GetTempPath(), "noscore-e2e-" + Guid.NewGuid().ToString("N")[..8]);
            Directory.CreateDirectory(target);
            _configurations.Add(target);
            foreach (var file in Directory.GetFiles(Path.Combine(root, "configuration"), "*.yml"))
            {
                var text = File.ReadAllText(file);
                text = Regex.Replace(text, @"(?m)^(\s*)Database: noscore\s*$", "$1Database: " + databaseName);
                text = Regex.Replace(text, @"(?m)^DisplayPort: \d+\s*$", "DisplayPort: " + worldPort);
                if (Path.GetFileName(file) == "world.yml")
                {
                    text = ScheduledEventsButTheShip.Replace(text, string.Empty);

                    // A test client fights without ever pausing, far faster than a player.
                    text = text.Replace("  PerSecond: 100", "  PerSecond: 500");
                }

                if (testClock && Path.GetFileName(file) == "world.yml")
                {
                    text += Environment.NewLine + "TestClock: true" + Environment.NewLine;
                }

                File.WriteAllText(Path.Combine(target, Path.GetFileName(file)), text);
            }

            return target;
        }

        internal static string RepositoryRoot()
        {
            for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory != null; directory = directory.Parent)
            {
                if (File.Exists(Path.Combine(directory.FullName, "NosCore.sln")))
                {
                    return directory.FullName;
                }
            }

            throw new DirectoryNotFoundException("NosCore.sln was not found above " + AppContext.BaseDirectory);
        }

        // A world loads its maps before it binds its port, so a port is taken from below the
        // kernel's ephemeral range: the connections the servers open meanwhile cannot claim it.
        private const int FirstPort = 20000;
        private const int PortCount = 12000;
        private static int _portOffset = FirstPortOffset();

        // Test runs side by side on one machine each take their own slice of the range, so they
        // cannot both find a port free before either binds it.
        private static int FirstPortOffset() =>
            int.TryParse(Environment.GetEnvironmentVariable("NOSCORE_E2E_WORKER"), out var worker)
            && int.TryParse(Environment.GetEnvironmentVariable("NOSCORE_E2E_WORKERS"), out var workers) && workers > 0
                ? worker % workers * (PortCount / workers)
                : Random.Shared.Next(PortCount);

        private static int FreePort()
        {
            for (var attempt = 0; attempt < PortCount; attempt++)
            {
                var port = FirstPort + (int)((uint)Interlocked.Increment(ref _portOffset) % PortCount);
                try
                {
                    using var listener = new TcpListener(IPAddress.Any, port);
                    listener.Start();
                    return port;
                }
                catch (SocketException)
                {
                }
            }

            throw new InvalidOperationException("No free port below the ephemeral range.");
        }

        public async ValueTask DisposeAsync()
        {
            try
            {
                await Task.WhenAll(_servers.Select(server => server.StopAsync()));
            }
            finally
            {
                foreach (var configuration in _configurations)
                {
                    try
                    {
                        Directory.Delete(configuration, true);
                    }
                    catch (IOException)
                    {
                    }
                }
            }
        }

        private sealed class ServerProcess
        {
            private readonly Process _process;
            private readonly Channel<DateTimeOffset> _clockMoves = Channel.CreateUnbounded<DateTimeOffset>();

            public ServerProcess(string name, Process process)
            {
                Name = name;
                _process = process;
                // A test host that is stopped half way must not leave servers behind.
                AppDomain.CurrentDomain.ProcessExit += (_, _) => KillQuietly();
                _process.OutputDataReceived += (_, e) => Keep(e.Data);
                _process.ErrorDataReceived += (_, e) => Keep(e.Data);
                _process.BeginOutputReadLine();
                _process.BeginErrorReadLine();
            }

            public string Name { get; }

            public required string Binaries { get; init; }

            public required string ReadyLine { get; init; }

            public required string Configuration { get; init; }

            public required Dictionary<string, string> Variables { get; init; }

            // A server the stack stopped on purpose has not exited by itself.
            public bool HasExited => !_stopped && _process.HasExited;

            public int ExitCode => _process.ExitCode;

            public ConcurrentQueue<string> Output { get; } = new();

            // The time each "advance" left the clock at, read as the server reports it.
            public ChannelReader<DateTimeOffset> ClockMoves => _clockMoves.Reader;

            // The last lines at every level, for the report on a closed connection.
            public ConcurrentQueue<string> Recent { get; } = new();

            public async Task WaitForAsync(string text, TimeSpan timeout)
            {
                var waited = Stopwatch.StartNew();
                while (waited.Elapsed < timeout)
                {
                    if (Output.Any(line => line.Contains(text, StringComparison.Ordinal)))
                    {
                        return;
                    }

                    if (HasExited)
                    {
                        break;
                    }

                    await Task.Delay(200);
                }

                throw new InvalidOperationException(
                    $"{Name} did not report '{text}' within {timeout.TotalSeconds:0} s." +
                    $"{Environment.NewLine}{string.Join(Environment.NewLine, Output.TakeLast(30))}");
            }

            public async Task WriteLineAsync(string line)
            {
                await _process.StandardInput.WriteLineAsync(line);
                await _process.StandardInput.FlushAsync();
            }

            public async Task StopAsync()
            {
                if (_stopped)
                {
                    return;
                }

                _stopped = true;
                if (!_process.HasExited)
                {
                    _process.Kill(true);
                }

                await WaitForExitAsync(ExitTimeout);
                _process.Dispose();
            }

            // Asks the server to stop the way an operator does, and waits for it to have done so.
            public async Task ShutDownAsync(TimeSpan within)
            {
                await SignalAsync("TERM");
                await WaitForExitAsync(within);
            }

            public async Task SignalAsync(string signal)
            {
                using var kill = Process.Start("kill", [$"-{signal}", _process.Id.ToString()]);
                await kill.WaitForExitAsync();
            }

            // The exit is only seen once the output is closed too, which a child process of the server can hold open.
            private async Task WaitForExitAsync(TimeSpan within)
            {
                using var timeout = new CancellationTokenSource(within);
                try
                {
                    await _process.WaitForExitAsync(timeout.Token);
                }
                catch (OperationCanceledException)
                {
                    throw new TimeoutException(
                        $"{Name} {(_process.HasExited ? "exited but its output stayed open" : "was still running")} after {within.TotalSeconds:0} s." +
                        $"{Environment.NewLine}{string.Join(Environment.NewLine, Recent.TakeLast(30))}");
                }
            }

            private bool _stopped;

            private void KillQuietly()
            {
                try
                {
                    if (!_process.HasExited)
                    {
                        _process.Kill(true);
                    }
                }
                catch (InvalidOperationException)
                {
                }
            }

            // The message bus reports every message it moves at debug level, several a second.
            // That is left out everywhere; other debug lines only go to the recent tail.
            private static readonly string[] BusChatter =
            [
                "message(s) from", "Successfully processed message", "Enqueued for sending", " from local://", " from postgresql://",
                "Started processing", "Finished processing", "reply listener", "Sending requested reply"
            ];

            private void Keep(string? line)
            {
                if (line == null)
                {
                    return;
                }

                var debug = line.StartsWith("DBUG", StringComparison.Ordinal);
                if (!debug)
                {
                    Output.Enqueue(line);
                    var moved = line.IndexOf(ClockAdvanced, StringComparison.Ordinal);
                    if (moved >= 0)
                    {
                        _clockMoves.Writer.TryWrite(DateTimeOffset.Parse(line[(moved + ClockAdvanced.Length)..].Trim(),
                            System.Globalization.CultureInfo.InvariantCulture));
                    }
                }

                if (debug && BusChatter.Any(phrase => line.Contains(phrase, StringComparison.Ordinal)))
                {
                    return;
                }

                Recent.Enqueue(line);
                while (Recent.Count > RecentLines)
                {
                    Recent.TryDequeue(out _);
                }
            }
        }
    }
}
