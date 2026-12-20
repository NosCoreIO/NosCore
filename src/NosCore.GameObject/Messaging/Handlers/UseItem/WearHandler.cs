//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Threading.Tasks;
using JetBrains.Annotations;
using Microsoft.Extensions.Options;
using NodaTime;
using NosCore.Core.Configuration;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.SpecialistCardService;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Messaging.Handlers.UseItem
{
    [UsedImplicitly]
    [OnItemType(ItemType.Weapon)]
    [OnItemType(ItemType.Jewelery)]
    [OnItemType(ItemType.Armor)]
    [OnItemType(ItemType.Fashion)]
    [OnItemType(ItemType.Specialist)]
    public sealed class WearHandler(
        IClock clock,
        IOptions<WorldConfiguration> worldConfiguration,
        Services.BattleService.IVitalityService vitalityService,
        Services.BattleService.IBattleStatsProvider battleStatsProvider,
        IGameEventDispatcher gameEvents)
    {
        [UsedImplicitly]
        public async Task Handle(ItemUsedEvent evt)
        {
            var session = evt.ClientSession;
            var itemInstance = evt.InventoryItem;
            var packet = evt.Packet;

            // An item offered in a trade or a private shop is taken by its id, worn or not.
            if (session.Character.InExchangeOrShop)
            {
                return;
            }

            if (itemInstance.ItemInstance.BoundCharacterId == null && packet.Mode == 0 && itemInstance.ItemInstance.Item.RequireBinding)
            {
                await session.SendPacketAsync(new QnaiPacket
                {
                    YesPacket = session.Character.GenerateUseItem(
                        itemInstance.Type.ToPocketType(),
                        itemInstance.Slot, 1, (byte)(packet.Parameter ?? 0)),
                    Question = Game18NConstString.CannotTradeAskWearing
                });
                return;
            }

            if (itemInstance.ItemInstance.Item.LevelMinimum > (itemInstance.ItemInstance.Item.IsHeroic
                    ? session.Character.HeroLevel : session.Character.Level)
                || !itemInstance.ItemInstance.Item.FitsGender(session.Character.Gender)
                || !itemInstance.ItemInstance.Item.FitsClass(session.Character.Class)
                || (itemInstance.ItemInstance.Item.ReputationMinimum > 0 &&
                    session.Character.ReputIconValue < itemInstance.ItemInstance.Item.ReputationMinimum))
            {
                await session.SendPacketAsync(new SayiPacket
                {
                    VisualType = VisualType.Player,
                    VisualId = session.Character.CharacterId,
                    Type = SayColorType.Yellow,
                    Message = Game18NConstString.CanNotWearThat
                });
                return;
            }

            if (session.Character.UseSp && itemInstance.ItemInstance.Item.EquipmentSlot == EquipmentType.Fairy)
            {
                var sp = session.Character.InventoryService.LoadBySlotAndType(
                    EquipmentType.Sp, NoscorePocketType.Wear);

                if (sp != null && sp.ItemInstance.Item.Element != 0
                    && itemInstance.ItemInstance.Item.Element != sp.ItemInstance.Item.Element
                    && itemInstance.ItemInstance.Item.Element != sp.ItemInstance.Item.SecondaryElement)
                {
                    await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.SpecialistAndFairyDifferentElement));
                    return;
                }
            }

            if (itemInstance.ItemInstance.Item.EquipmentSlot == EquipmentType.Sp)
            {
                var timeSpanSinceLastSpUsage = clock.GetCurrentInstant().Minus(session.Character.LastSp).TotalSeconds;
                var sp = session.Character.InventoryService.LoadBySlotAndType(
                    EquipmentType.Sp, NoscorePocketType.Wear);
                if (timeSpanSinceLastSpUsage < session.Character.SpCooldown && sp != null)
                {
                    await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.CantTrasformWithSideEffect,
                        4, session.Character.SpCooldown - (int)Math.Round(timeSpanSinceLastSpUsage)));
                    return;
                }

                if (session.Character.UseSp)
                {
                    await session.SendPacketAsync(new SayiPacket
                    {
                        VisualType = VisualType.Player,
                        VisualId = session.Character.CharacterId,
                        Type = SayColorType.Yellow,
                        Message = Game18NConstString.SpecialistCardsCannotBeTradedWhileTransformed
                    });
                    return;
                }

                if (itemInstance.ItemInstance.Rare == -2)
                {
                    await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.CantUseBecauseSoulDestroyed));
                    return;
                }
            }

            // The class gate is the combined check above, which sends CanNotWearThat; this one
            // is the job level and was answering with the class message.
            if (session.Character.JobLevel < itemInstance.ItemInstance.Item.LevelJobMinimum)
            {
                await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.CanNotBeWornLowJobLevel));
                return;
            }

            session.Character.InventoryService.MoveInPocket(packet.Slot, packet.Type.ToNoscorePocketType(),
                NoscorePocketType.Wear, (short)itemInstance.ItemInstance.Item.EquipmentSlot, true);
            var newItem = session.Character.InventoryService
                .LoadBySlotAndType(packet.Slot, packet.Type.ToNoscorePocketType());

            await gameEvents.RaiseAsync(new MovementConditionChangedEvent(session.Character));
            var fairy = session.Character.InventoryService
                .LoadBySlotAndType(EquipmentType.Fairy, NoscorePocketType.Wear)?.ItemInstance as WearableInstance;
            if (itemInstance.ItemInstance.Item.EquipmentSlot == EquipmentType.Fairy)
            {
                await session.Character.MapInstance.SendPacketAsync(session.Character.GeneratePairy(fairy));
            }
            else
            {
                await session.SendPacketAsync(session.Character.GeneratePairy(fairy));
            }

            vitalityService.Refresh(session.Character);
            await session.SendPacketAsync(session.Character.GenerateStat());
            await session.SendPacketAsync(session.Character.GenerateSc(battleStatsProvider));
            await gameEvents.RaiseAsync(new MovementConditionChangedEvent(session.Character));
            await session.SendPacketAsync(session.Character.GenerateEquipment());
            await session.SendPacketAsync(newItem.GeneratePocketChange(packet.Type, packet.Slot));
            if (itemInstance.ItemInstance.Item.EquipmentSlot == EquipmentType.MiniPet)
            {
                await session.Character.MapInstance.SendPacketAsync(session.Character.GenerateMinipet());
            }

            session.Character.RefreshWornEffect();
            await session.Character.MapInstance.SendPacketAsync(session.Character.GenerateEq());

            if (itemInstance.ItemInstance.Item.EquipmentSlot == EquipmentType.Sp)
            {
                await session.SendPacketAsync(session.Character.GenerateSpPoint(worldConfiguration));
            }

            if (itemInstance.ItemInstance.Item.EquipmentSlot == EquipmentType.Amulet)
            {
                await session.SendPacketAsync(session.Character.GenerateEff(39));
            }

            // Only an item that binds on wear is kept from changing hands. A weapon or an armour records its
            // first wearer as the owner of its shell options, which a later wearer takes over only with a perfume.
            var worn = itemInstance.ItemInstance.Item;
            if (worn.RequireBinding || worn.ItemType is ItemType.Weapon or ItemType.Armor)
            {
                itemInstance.ItemInstance.BoundCharacterId ??= session.Character.CharacterId;
            }

            if (itemInstance.ItemInstance.Item.ItemValidTime > 0 && itemInstance.ItemInstance.ItemDeleteTime == null)
            {
                itemInstance.ItemInstance.ItemDeleteTime =
                    clock.GetCurrentInstant().Plus(Duration.FromSeconds(itemInstance.ItemInstance.Item.ItemValidTime));
            }

            await gameEvents.RaiseAsync(new ItemWornEvent(session.Character, itemInstance.ItemInstance.ItemVNum));
        }
    }
}
