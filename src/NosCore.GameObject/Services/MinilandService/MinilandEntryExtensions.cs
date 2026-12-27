//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Threading.Tasks;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Services.MinilandService;

public static class MinilandEntryExtensions
{
    // Closing the miniland sends home those already in it, not a visitor who was still on the way.
    public static async Task EnterMinilandAsync(this IMapChangeService mapChangeService, ClientSession visitor, Miniland miniland,
        MapSpotDto arrival, Func<Task<bool>> mayEnterPrivate)
    {
        await mapChangeService.ChangeMapInstanceAsync(visitor, miniland.MapInstanceId, arrival.MapX, arrival.MapY);
        var mayStay = miniland.State switch
        {
            MinilandState.Lock => false,
            MinilandState.Private => await mayEnterPrivate(),
            _ => true,
        };
        if (!mayStay && visitor.PlayerIs(player => player.MapInstanceId == miniland.MapInstanceId))
        {
            var character = visitor.Character;
            await mapChangeService.ChangeMapAsync(visitor, character.MapId, character.MapX, character.MapY,
                I18NPackets.Infoi(Game18NConstString.KickOwnerClosedTheMiniland));
        }
    }
}
