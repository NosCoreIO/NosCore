//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Immutable;
using NodaTime;
using NosCore.GameObject.Ecs;

namespace NosCore.GameObject.Services.RaidService
{
    public class RaidHelpService(IClock clock) : IRaidHelpService
    {
        public bool TryRecord(PlayerComponentBundle player, short raidId)
        {
            var now = clock.GetCurrentInstant();
            var helps = player.RaidHelps ?? ImmutableDictionary<short, Instant>.Empty;
            if (helps.TryGetValue(raidId, out var helpedAt) && helpedAt.InUtc().Date == now.InUtc().Date)
            {
                return false;
            }

            player.RaidHelps = helps.SetItem(raidId, now);
            return true;
        }
    }
}
