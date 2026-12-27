//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using JetBrains.Annotations;
using NodaTime;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Networking;
using NosCore.GameObject.Services.TransformationService;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.UI;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.MapInstanceGenerationService;

namespace NosCore.GameObject.Messaging.Handlers.UseItem
{
    [UsedImplicitly]
    public sealed class VehicleHandler(
        ITransformationService transformationService,
        IClock clock,
        IDao<RollGeneratedItemDto, short> rollGeneratedItemDao,
        IItemCatalog itemCatalog,
        IRandomProvider random,
        IBuffService buffService)
    {
        [UsedImplicitly]
        public async Task Handle(ItemUsedEvent evt)
        {
            var item = evt.InventoryItem.ItemInstance.Item;
            var legacyVehicle = item.Type != NoscorePocketType.Mount && item.ItemType == ItemType.Special && item.Effect == ItemEffectType.Vehicle;
            var mount = item.Type == NoscorePocketType.Mount && item.Speed > 0 && item.Morph > 0;
            var scrollMounts = item.Type == NoscorePocketType.Mount && !mount
                ? (await MapExecutor.StepAwayAsync(() => rollGeneratedItemDao.Where(r => r.OriginalItemVNum == item.VNum).ToListAsync()))
                    .Select(r => itemCatalog.GetItem(r.ItemGeneratedVNum))
                    .OfType<ItemDto>()
                    .OrderBy(i => i.VNum)
                    .ToList()
                : [];
            if (!evt.ClientSession.Character.IsAlive || (!legacyVehicle && !mount && scrollMounts.Count == 0))
            {
                return;
            }

            var session = evt.ClientSession;
            var itemInstance = evt.InventoryItem;
            var packet = evt.Packet;

            var character = session.Character;
            if (packet.Mode is 0 or 1 or 2 && !character.IsVehicled
                && buffService.GetActiveBuffs(character).Any(buff => buff.BuffType == BuffType.Bad))
            {
                await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.CantTrasformBadEffect));
                return;
            }

            if (packet.Mode is 0 or 1 && !character.IsVehicled)
            {
                if (item.LevelMaximum > 0 && character.Level > item.LevelMaximum)
                {
                    await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.LevelTooHigh));
                    return;
                }

                if (character.IsSitting)
                {
                    await character.StandUpAsync();
                }

                await character.StartDelayAsync(new DelayPacket
                {
                    Type = DelayPacketType.Locomotion,
                    Delay = 3000,
                    Packet = character.GenerateUseItem(itemInstance.Type.ToPocketType(), itemInstance.Slot, 2, 0)
                }, itemInstance.ItemInstanceId, clock.GetCurrentInstant());
                return;
            }

            character = session.Character;
            if (packet.Mode == 2 && !character.IsVehicled)
            {
                if (!character.TryCompleteDelay(DelayPacketType.Locomotion, itemInstance.ItemInstanceId, clock.GetCurrentInstant()))
                {
                    return;
                }

                if (scrollMounts.Count == 0)
                {
                    await transformationService.ChangeVehicleAsync(session, item, item);
                    return;
                }

                var drawn = scrollMounts[random.Next(0, scrollMounts.Count)];
                if (item.ConsumedOnMount && !character.Inventory.TryConsume(itemInstance, 1))
                {
                    return;
                }

                await transformationService.ChangeVehicleAsync(session, item.Speed > 0 ? item : drawn, drawn);
                if (item.ConsumedOnMount)
                {
                    await session.SendPacketAsync(character.Inventory.LoadBySlotAndType(itemInstance.Slot, itemInstance.Type)
                        .GeneratePocketChange(itemInstance.Type.ToPocketType(), itemInstance.Slot));
                }

                return;
            }

            await transformationService.RemoveVehicleAsync(session);
        }
    }
}
