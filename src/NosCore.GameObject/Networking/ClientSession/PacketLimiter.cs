//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Options;
using NosCore.Core.Configuration;
using System;
using System.Threading.RateLimiting;

namespace NosCore.GameObject.Networking.ClientSession
{
    public sealed class PacketLimiter(IOptions<PacketLimitConfiguration> configuration) : IDisposable
    {
        private readonly int _burst = configuration.Value.Burst;

        private readonly PartitionedRateLimiter<string> _connections = PartitionedRateLimiter.Create<string, string>(
            connection => RateLimitPartition.GetTokenBucketLimiter(connection, _ => new TokenBucketRateLimiterOptions
            {
                TokenLimit = configuration.Value.Burst,
                TokensPerPeriod = configuration.Value.PerSecond,
                ReplenishmentPeriod = TimeSpan.FromSeconds(1),
            }));

        // A frame that holds no readable packet still counts as one.
        public bool TryAccept(string connection, int packets)
        {
            if (packets > _burst)
            {
                return false;
            }

            using var lease = _connections.AttemptAcquire(connection, Math.Max(1, packets));
            return lease.IsAcquired;
        }

        public void Dispose() => _connections.Dispose();
    }
}
