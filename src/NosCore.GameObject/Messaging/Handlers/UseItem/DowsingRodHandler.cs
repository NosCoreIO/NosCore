//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NodaTime;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.HiddenTimeSpaceService;
using ClientGuriPacket = NosCore.Packets.ClientPackets.UI.GuriPacket;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;

namespace NosCore.GameObject.Messaging.Handlers.UseItem;

// The rod is used up only once its bar runs out, which the client answers with the search's guri.
[UsedImplicitly]
[OnItemEffect(ItemEffectType.DowsingRod)]
public sealed class DowsingRodHandler(IHiddenTimeSpaceService hiddenTimeSpaceService, IClock clock)
{
    private const int SearchDelay = 2000;

    [UsedImplicitly]
    public async Task Handle(ItemUsedEvent evt)
    {
        var character = evt.ClientSession.Character;
        if (!hiddenTimeSpaceService.CanSearch(character, evt.InventoryItem.ItemInstance.Item))
        {
            if (!character.MapInstance.Kind.IsOpenWorld)
            {
                await evt.SendMessageAsync(Game18NConstString.DowsingRodOnlyOrdinaryMap);
            }

            return;
        }

        await character.StartDelayAsync(new DelayPacket
        {
            Delay = SearchDelay,
            Type = DelayPacketType.Exploration,
            Packet = new ClientGuriPacket { Type = GuriPacketType.SearchHiddenTimeSpace }
        }, GuriPacketType.SearchHiddenTimeSpace, clock.GetCurrentInstant());
    }
}
