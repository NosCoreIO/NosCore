//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NodaTime;
using NosCore.GameObject.Services.MateService;
using NosCore.Networking;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Ecs.Extensions;

public static class HidingExtensions
{
    // Someone who arrived while the player was hidden was not sent their family badge, effects or NosMates, so
    // revealing them does it.
    public static async Task SetHidingAsync(this PlayerComponentBundle player, CamouflageType hiding, Instant now,
        IPartnerSkillCatalog partnerSkillCatalog)
    {
        var wasInvisible = player.Invisible;
        player.Camouflage = hiding;
        player.Invisible = hiding == CamouflageType.Hidden;
        await player.MapInstance.SendPacketAsync(player.GenerateInvisible());
        if (player.Invisible || !wasInvisible)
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
