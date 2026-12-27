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
using NosCore.GameObject.Services.TalentArenaService;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using NosCore.GameObject.Services.InventoryService;

namespace NosCore.GameObject.Messaging.Handlers.UseItem
{
    [UsedImplicitly]
    [OnItemEffect(ItemEffectType.ArenaOfTalentsTicket)]
    public sealed class ArenaOfTalentsTicketHandler(IInventoryService inventoryService, IClock clock)
    {
        [UsedImplicitly]
        public async Task Handle(ItemUsedEvent evt)
        {
            var character = evt.ClientSession.Character;
            character.RefillTalentEntriesIfDue(clock.GetCurrentInstant());
            character.TalentEntriesLeft++;
            await character.UseUpOneAsync(inventoryService, evt.InventoryItem);
            await evt.ClientSession.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.ArenaTalenEntriesIncreased, 4, character.TalentEntriesLeft));
        }
    }
}
