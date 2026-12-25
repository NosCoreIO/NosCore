//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.UpgradeService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;

namespace NosCore.GameObject.Messaging.Handlers.UseItem
{
    [UsedImplicitly]
    [OnItemEffect(ItemEffectType.DivineSoulstone)]
    public sealed class DivineSoulstoneHandler(IInventoryService inventoryService)
    {
        private const byte UpgradeLevel = 15;
        private const byte JobLevel = 51;

        // Pet Trainer, Angler and the costume cards, none of which fights with its own stats.
        private const byte LifestyleSubType = 0;

        [UsedImplicitly]
        public async Task Handle(ItemUsedEvent evt)
        {
            if (evt.FindTarget() is not { } target)
            {
                return;
            }

            var session = evt.ClientSession;
            if (target.ItemInstance is not SpecialistInstance { Item.EquipmentSlot: EquipmentType.Sp, Upgrade: < UpgradeLevel } card
                || card.Item.ItemSubType == LifestyleSubType || card.Rare == SpecialistCardOperation.DestroyedSoulRare)
            {
                await evt.SendMessageAsync(Game18NConstString.UsableOnSpecialistUpgradeFourteenOrLess);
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
                    Question = Game18NConstString.SpecialistUpgradeToFifteenQuestion
                });
                return;
            }

            card.Upgrade = UpgradeLevel;
            card.SpLevel = Math.Max(card.SpLevel, JobLevel);
            await session.Character.UseUpOneAsync(inventoryService, evt.InventoryItem);
            await session.SendPacketAsync(target.GeneratePocketChange(target.Type.ToPocketType(), target.Slot));
            await evt.SendMessageAsync(Game18NConstString.UpgradeSuccessful);
        }
    }
}
