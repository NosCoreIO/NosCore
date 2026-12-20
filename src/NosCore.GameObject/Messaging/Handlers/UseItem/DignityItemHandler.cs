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
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Messaging.Handlers.UseItem
{
    [UsedImplicitly]
    [OnItemEffect(ItemEffectType.RestoreDignity)]
    public sealed class DignityItemHandler(IInventoryService inventoryService)
    {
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

            if (character.Dignity >= maximum)
            {
                await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.DignityMaximum));
                return;
            }

            var gained = (short)Math.Min(item.EffectValue, maximum - character.Dignity);
            await character.UseUpOneAsync(inventoryService, evt.InventoryItem);

            var shownBefore = character.ShownIcon;
            character.Dignity += gained;
            await session.SendPacketAsync(character.GenerateFd());
            await session.SendPacketAsync(character.GenerateSayi(SayColorType.Green, Game18NConstString.DignityIncreased, 4, gained));
            await character.ShowIconChangeAsync(shownBefore);
        }
    }
}
