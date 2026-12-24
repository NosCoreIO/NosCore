//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.GameObject.Services.InventoryService;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Messaging.Handlers.UseItem
{
    [UsedImplicitly]
    [OnItemEffect(ItemEffectType.RestoreDignity)]
    public sealed class DignityItemHandler(IInventoryService inventoryService)
    {
        private const int BlessedEffect = 48;

        [UsedImplicitly]
        public async Task Handle(ItemUsedEvent evt)
        {
            var item = evt.InventoryItem.ItemInstance.Item;
            var session = evt.ClientSession;
            var character = session.Character;
            if (item.ItemType != ItemType.Magical
                || character.Ladders.MaxDignity is not { } maximum)
            {
                return;
            }

            // At the maximum the item is used up all the same; only the line in the chat differs.
            var gained = (short)Math.Clamp(maximum - character.Dignity, 0, item.EffectValue);
            await character.UseUpOneAsync(inventoryService, evt.InventoryItem);

            if (gained == 0)
            {
                await session.SendPacketAsync(character.GenerateSayi(SayColorType.Red, Game18NConstString.DignityMaximum));
            }

            await character.GainDignityAsync(gained);
            await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.DignityIncreases));
            await character.MapInstance.SendPacketAsync(character.GenerateEff(BlessedEffect));
        }
    }
}
