//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Map;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Packets.Enumerations;
using System;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.EventService
{
    // The announcements that count down to an event's start.
    public static class EventCountdown
    {
        private static readonly (TimeSpan Before, Game18NConstString Delay, int Amount)[] Steps =
        [
            (TimeSpan.FromMinutes(5), Game18NConstString.InMinutes, 5),
            (TimeSpan.FromMinutes(1), Game18NConstString.InMinutes, 1),
            (TimeSpan.FromSeconds(30), Game18NConstString.InSeconds, 30),
            (TimeSpan.FromSeconds(10), Game18NConstString.InSeconds, 10),
        ];

        public static TimeSpan Length => Steps[0].Before;

        // Announces each step, then waits until the next one, and after the last until the start.
        public static async Task RunAsync(TimeProvider time, Func<Game18NConstString, int, Task> announce)
        {
            for (var i = 0; i < Steps.Length; i++)
            {
                var (before, delay, amount) = Steps[i];
                await announce(delay, amount);
                await Task.Delay(i + 1 < Steps.Length ? before - Steps[i + 1].Before : before, time);
            }
        }

        // Players inside an instance are neither told nor asked.
        public static bool OnABaseMap(ClientSession session) => session.HasPlayerEntity
            && session.Character.MapInstance?.MapInstanceType == MapInstanceType.BaseMapInstance;
    }
}
