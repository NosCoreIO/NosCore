//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.InventoryService;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;

namespace NosCore.GameObject.Messaging.Handlers.UseItem
{
    [UsedImplicitly]
    [OnItemEffect(ItemEffectType.PlayEffect)]
    public sealed class PlayEffectHandler(IInventoryService inventoryService)
    {
        [UsedImplicitly]
        public async Task Handle(ItemUsedEvent evt)
        {
            var item = evt.InventoryItem.ItemInstance.Item;
            var session = evt.ClientSession;
            var character = session.Character;
            await character.UseUpOneAsync(inventoryService, evt.InventoryItem);
            await character.MapInstance.SendPacketAsync(character.GenerateEff(item.EffectValue));
            if (item.UseSound > 0)
            {
                await character.MapInstance.SendPacketAsync(new GuriPacket
                {
                    Type = GuriPacketType.AfterSumming,
                    Argument = 1,
                    EntityId = character.CharacterId,
                    Value = (uint)item.UseSound,
                    SecondValue = 0,
                });
            }
        }
    }
}
