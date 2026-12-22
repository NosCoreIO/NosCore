//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Networking;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using NosCore.GameObject.Services.BattleService;

namespace NosCore.GameObject.Messaging.Handlers.UseItem
{
    [UsedImplicitly]
    [OnItemType(ItemType.Magical)]
    public sealed class HairDieHandler(IInventoryService inventoryService, IRandomProvider random)
    {
        [UsedImplicitly]
        public async Task Handle(ItemUsedEvent evt)
        {
            var item = evt.InventoryItem.ItemInstance.Item;
            var isColor = item.Effect == ItemEffectType.ApplyHairDie;
            var isStyle = item.Effect == ItemEffectType.ApplyHairStyle;
            if (!isColor && !isStyle)
            {
                return;
            }

            var session = evt.ClientSession;
            if (session.Character.IsVehicled)
            {
                await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.OnlyPotionInVehicle));
                return;
            }

            if (isColor)
            {
                var next = item.EffectValue == 99
                    ? (byte)random.Next(0, 128)
                    : (byte)item.EffectValue;
                session.Character.HairColor = Enum.IsDefined(typeof(HairColorType), next)
                    ? (HairColorType)next
                    : HairColorType.DarkPurple;
            }
            else
            {
                var next = (byte)item.EffectValue;
                session.Character.HairStyle = Enum.IsDefined(typeof(HairStyleType), next)
                    ? (HairStyleType)next
                    : HairStyleType.HairStyleA;
            }

            await session.SendPacketAsync(session.Character.GenerateEq());
            await session.Character.MapInstance.SendPacketAsync(session.Character.GenerateIn());

            await session.Character.UseUpOneAsync(inventoryService, evt.InventoryItem);
        }
    }
}
