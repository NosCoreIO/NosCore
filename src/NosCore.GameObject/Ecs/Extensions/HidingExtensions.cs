//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NodaTime;
using NosCore.GameObject.Services.MateService;
using NosCore.Networking;

namespace NosCore.GameObject.Ecs.Extensions;

public static class HidingExtensions
{
    // Someone who arrived while the player was hidden was not sent their family badge, effects or NosMates, so
    // revealing them does it.
    public static async Task SetHiddenAsync(this PlayerComponentBundle player, bool hidden, Instant now,
        IPartnerSkillCatalog partnerSkillCatalog)
    {
        player.Camouflage = hidden;
        player.Invisible = hidden;
        await player.MapInstance.SendPacketAsync(player.GenerateInvisible());
        if (hidden)
        {
            return;
        }

        await player.MapInstance.SendPacketsAsync(player.Look.OnceVisible(now));
        foreach (var mate in player.Mates.Values)
        {
            await mate.AnnounceAsync(player, player.MapInstance, partnerSkillCatalog);
        }
    }
}
