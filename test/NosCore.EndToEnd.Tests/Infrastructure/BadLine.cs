//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;

namespace NosCore.EndToEnd.Tests.Infrastructure
{
    // A player's internet connection: what passes takes between the shortest and the longest delay each
    // way, in order, and nothing passes while the line is stalled.
    public sealed class BadLine(TimeSpan shortest, TimeSpan longest) : IAsyncDisposable
    {
        private readonly CancellationTokenSource _closing = new();
        private readonly Lock _stall = new();
        private Task _flowing = Task.CompletedTask;

        public BadLine(TimeSpan delay) : this(delay, delay)
        {
        }

        // Holds both ways for that long; what was sent meanwhile then arrives together.
        public void Stall(TimeSpan duration)
        {
            lock (_stall)
            {
                _flowing = Task.Delay(duration);
            }
        }

        // Connects to a server over this line.
        public async Task<TcpClient> ConnectAsync(string host, int port, CancellationToken token)
        {
            using var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            var client = new TcpClient { NoDelay = true };
            var server = new TcpClient { NoDelay = true };
            try
            {
                await client.ConnectAsync((IPEndPoint)listener.LocalEndpoint, token);
                var near = await listener.AcceptTcpClientAsync(token);
                near.NoDelay = true;
                await server.ConnectAsync(host, port, token);
                _ = RelayAsync(near, server);
                _ = RelayAsync(server, near);
                return client;
            }
            catch
            {
                client.Dispose();
                server.Dispose();
                throw;
            }
        }

        private async Task RelayAsync(TcpClient from, TcpClient to)
        {
            var underway = Channel.CreateUnbounded<(DateTime Due, byte[] Bytes)>();
            var reading = ReadAsync(from, underway.Writer);
            try
            {
                await foreach (var (due, bytes) in underway.Reader.ReadAllAsync(_closing.Token))
                {
                    var left = due - DateTime.UtcNow;
                    if (left > TimeSpan.Zero)
                    {
                        await Task.Delay(left, _closing.Token);
                    }

                    await Flowing().WaitAsync(_closing.Token);
                    await to.GetStream().WriteAsync(bytes, _closing.Token);
                }
            }
            catch (Exception ex) when (ex is OperationCanceledException or System.IO.IOException or ObjectDisposedException or InvalidOperationException)
            {
            }

            to.Dispose();
            await reading;
        }

        private async Task ReadAsync(TcpClient from, ChannelWriter<(DateTime, byte[])> underway)
        {
            var buffer = new byte[16384];
            try
            {
                int read;
                while ((read = await from.GetStream().ReadAsync(buffer, _closing.Token)) > 0)
                {
                    var delay = shortest + (longest - shortest) * Random.Shared.NextDouble();
                    underway.TryWrite((DateTime.UtcNow + delay, buffer[..read]));
                }
            }
            catch (Exception ex) when (ex is OperationCanceledException or System.IO.IOException or ObjectDisposedException or InvalidOperationException)
            {
            }

            underway.TryComplete();
        }

        private Task Flowing()
        {
            lock (_stall)
            {
                return _flowing;
            }
        }

        public async ValueTask DisposeAsync()
        {
            await _closing.CancelAsync();
        }
    }
}
