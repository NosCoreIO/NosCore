//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using JetBrains.Annotations;
using NodaTime;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.MovementService;
using NosCore.GameObject.Services.SpeedCalculationService;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;

namespace NosCore.GameObject.Messaging.Handlers.UseItem
{
    [UsedImplicitly]
    [OnItemEffect(ItemEffectType.SpeedBooster)]
    public sealed class SpeedBoosterHandler(IInventoryService inventoryService, IBuffService buffService, ICardCatalog cardCatalog,
        ISpeedCalculationService speedCalculationService, IItemCatalog itemCatalog, List<MountMapSpeedDto> mountMapSpeeds,
        IRandomProvider random, IClock clock)
    {
        private const int TeleportAttempts = 100;

        [UsedImplicitly]
        public async Task Handle(ItemUsedEvent evt)
        {
            var session = evt.ClientSession;
            var character = session.Character;
            if (!character.IsVehicled)
            {
                await session.SendPacketAsync(character.GenerateSayi(SayColorType.Yellow, Game18NConstString.CanOnlyUseMounted));
                return;
            }

            if (itemCatalog.GetItem(character.VehicleVNum) is not { } mount
                || mount is { SpeedBoostDuration: 0, SpeedBoostTeleportsRandomly: false }
                || cardCatalog.GetItemCard(evt.InventoryItem.ItemInstance.ItemVNum) is not { } card)
            {
                return;
            }

            if (buffService.HasBuff(character, card.CardId))
            {
                await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.CantUseTwice));
                return;
            }

            var destination = mount.SpeedBoostTeleportsRandomly ? character.MapInstance.Map.RandomWalkableCell(random, TeleportAttempts) : null;
            if (mount.SpeedBoostTeleportsRandomly && destination is null)
            {
                return;
            }

            var booster = evt.InventoryItem.ItemInstance;
            if (booster.Item.ItemValidTime > 0)
            {
                booster.StartUsageTime(clock.GetCurrentInstant());
            }
            else
            {
                await character.UseUpOneAsync(inventoryService, evt.InventoryItem);
            }

            await character.MapInstance.SendPacketAsync(character.GenerateEff(booster.Item.EffectValue));

            if (mount.SpeedBoostDuration > 0)
            {
                await buffService.ApplyAsync(character, card, BoostEffects(card, mount, character.MapInstance.Map.MapId), character,
                    mount.SpeedBoostDuration * 1000);
                character.Speed = speedCalculationService.CalculateSpeed(character);
                await session.SendPacketAsync(character.GenerateCond());
            }

            if (mount.SpeedBoostRemovesDebuffsUpToLevel > 0)
            {
                await buffService.RemoveBadAsync(character, mount.SpeedBoostRemovesDebuffsUpToLevel);
            }

            if (mount.SpeedBoostStartCardId > 0 && cardCatalog.GetCard(mount.SpeedBoostStartCardId) is { } startCard)
            {
                await buffService.ApplyAsync(character, startCard, cardCatalog.GetCardBCards(startCard.CardId), character);
            }

            var restored = character.Level * mount.SpeedBoostRestoresPerLevel;
            await character.HealAsync(buffService, restored + character.Level * mount.SpeedBoostRestoresHpPerLevel, restored);

            if (mount.SpeedBoostDashCells > 0)
            {
                await DashAsync(character, mount.SpeedBoostDashCells);
            }

            if (destination is { } cell)
            {
                await character.TeleportAsync(cell.X, cell.Y);
                await character.MapInstance.SendPacketAsync(character.GenerateEff(mount.SpeedBoostTeleportEffect));
            }
        }

        // The dodge rides on the boost itself, so it ends with it.
        private IReadOnlyList<BCardDto> BoostEffects(CardDto card, ItemDto mount, short mapId)
        {
            var effects = cardCatalog.GetCardBCards(card.CardId).ToList();
            if (mount.SpeedBoostDodgeChance > 0)
            {
                effects.Add(new BCardDto
                {
                    Type = BCardEffect.GuarantedDodgeRangedAttackAlwaysDodgePropability.Type(),
                    SubType = BCardEffect.GuarantedDodgeRangedAttackAlwaysDodgePropability.SubType(),
                    FirstData = mount.SpeedBoostDodgeChance,
                });
            }

            if (mountMapSpeeds.Exists(s => s.ItemVNum == mount.VNum && s.MapId == mapId && s.BoostHides))
            {
                effects.Add(new BCardDto
                {
                    Type = BCardEffect.SpecialActionsHide.Type(),
                    SubType = BCardEffect.SpecialActionsHide.SubType(),
                });
            }

            return effects;
        }

        private static async Task DashAsync(PlayerComponentBundle character, int cells)
        {
            var (stepX, stepY) = Facing.Step(character.Direction);
            var (x, y) = ForcedMovement.Destination(character.PositionX, character.PositionY,
                (short)(character.PositionX + stepX * cells), (short)(character.PositionY + stepY * cells),
                cells, stepX, stepY, 0, character.MapInstance.Map.IsWalkable);
            if (x != character.PositionX || y != character.PositionY)
            {
                await character.TeleportAsync(x, y);
            }
        }
    }
}
