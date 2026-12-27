//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Services.ImprovementRules;
using System;
using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.UpgradeService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;

namespace NosCore.GameObject.Messaging.Handlers.UseItem
{
    [UsedImplicitly]
    [OnItemEffect(ItemEffectType.DivineSoulstone)]
    [OnItemEffect(ItemEffectType.SpecialistSoulstone)]
    public sealed class SoulstoneHandler(IInventoryService inventoryService, IItemCatalog itemCatalog)
    {
        private const byte CardsPerStone = 4;

        // Pet Trainer, Angler and the costume cards, none of which fights with its own stats.
        private const byte LifestyleSubType = 0;

        private static readonly Soulstone Divine = new(15, 51, Game18NConstString.SpecialistUpgradeToFifteenQuestion,
            Game18NConstString.UsableOnSpecialistUpgradeFourteenOrLess, Game18NConstString.UpgradeSuccessful);

        private static readonly Soulstone Plain = new(9, 41, Game18NConstString.ThisItemIncreasesTheSpecialistCard,
            Game18NConstString.CantUpgradeSpecialist, Game18NConstString.TheSpecialistCardSUpgradeLevel);

        [UsedImplicitly]
        public async Task Handle(ItemUsedEvent evt)
        {
            if (evt.FindTarget() is not { } target)
            {
                return;
            }

            var session = evt.ClientSession;
            var item = evt.InventoryItem.ItemInstance.Item;
            var stone = item.Effect == ItemEffectType.DivineSoulstone ? Divine : Plain;
            if (target.ItemInstance is not SpecialistInstance { Item.EquipmentSlot: EquipmentType.Sp } card
                || card.Upgrade >= stone.Upgrade || card.Item.ItemSubType == LifestyleSubType || !IsFor(item, card.Item)
                || Improvement.UseSoulstone.RefusalFor(card, session.Character.CharacterId) != null)
            {
                await evt.SendMessageAsync(stone.Refusal);
                return;
            }

            if (session.Character.JobLevel < card.Item.LevelJobMinimum)
            {
                await evt.SendMessageAsync(Game18NConstString.JobLevelTooLowForSpecialistCard);
                return;
            }

            if (evt.Packet.Mode == 0)
            {
                await session.SendPacketAsync(new QnaiPacket
                {
                    YesPacket = evt.ConfirmedUse(),
                    Question = stone.Question
                });
                return;
            }

            card.Upgrade = stone.Upgrade;
            card.SpLevel = Math.Max(card.SpLevel, stone.JobLevel);
            await session.Character.UseUpOneAsync(inventoryService, evt.InventoryItem);
            await session.SendPacketAsync(target.GeneratePocketChange(target.Type.ToPocketType(), target.Slot));
            await evt.SendMessageAsync(stone.Success);
        }

        private bool IsFor(ItemDto stone, ItemDto card)
        {
            var last = stone.EffectValue;
            var number = itemCatalog.GetSpecialistNumber(card);
            return last == 0 || (number > last - CardsPerStone && number <= last);
        }

        private readonly record struct Soulstone(byte Upgrade, byte JobLevel, Game18NConstString Question, Game18NConstString Refusal,
            Game18NConstString Success);
    }
}
