//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NosCore.Core.Configuration;
using NosCore.GameObject.Services.SaveService;
using NosCore.GameObject.Services.ShellOptionService;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Shared.I18N;
using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.TransferService
{
    public class TransferService(IInventoryService inventoryService, IOptions<WorldConfiguration> worldConfiguration, ILogger<TransferService> logger,
            ILogLanguageLocalizer<LogLanguageKey> logLanguage, ISaveService saveService, IShellOptionService shellOptionService)
        : ITransferService
    {
        private sealed record Side(PlayerComponentBundle Giver, TransferOffer Offer, PlayerComponentBundle Receiver);

        private sealed class Changes
        {
            public List<KeyValuePair<long, IvnPacket>> Packets { get; } = new();
            public List<Side> Gold { get; } = new();
            public List<MovedItem> Moved { get; } = new();
        }

        private sealed record MovedItem(Side Side, InventoryItemInstance Item, short VNum, short Amount)
        {
            public IReadOnlyCollection<PlacedStack> Placed { get; set; } = [];
        }

        public async Task<List<KeyValuePair<long, IvnPacket>>?> TransferAsync(PlayerComponentBundle first,
            TransferOffer firstOffer, PlayerComponentBundle second, TransferOffer secondOffer)
        {
            var sides = new[] { new Side(first, firstOffer, second), new Side(second, secondOffer, first) };
            if (!sides.All(IsCovered))
            {
                logger.LogWarning(logLanguage[LogLanguageKey.INVALID_EXCHANGE]);
                return null;
            }

            await shellOptionService.AttachAsync(sides.SelectMany(s => s.Offer.Items.Keys).Select(i => i.ItemInstance));
            var changes = new Changes();
            try
            {
                if (Apply(sides, changes)
                    && await MapExecutor.StepAwayAsync(() => saveService.SaveTogetherAsync(first, second)))
                {
                    return changes.Packets;
                }
            }
            catch
            {
                Undo(changes);
                throw;
            }

            Undo(changes);
            logger.LogWarning(logLanguage[LogLanguageKey.INVALID_EXCHANGE]);
            return null;
        }

        private bool IsCovered(Side side)
        {
            var offer = side.Offer;
            var config = worldConfiguration.Value;
            if (offer.Gold < 0 || offer.BankGold < 0 || offer.Gold > side.Giver.Gold || offer.BankGold > side.Giver.BankGold
                || side.Receiver.Gold + offer.Gold > config.MaxGoldAmount
                || side.Receiver.BankGold + offer.BankGold > config.MaxBankGoldAmount)
            {
                return false;
            }

            return offer.Items.All(item => item.Value > 0
                && side.Giver.Inventory.TryGetValue(item.Key.ItemInstanceId, out var live)
                && ReferenceEquals(live, item.Key)
                && live.ItemInstance.Amount >= item.Value);
        }

        private bool Apply(IReadOnlyList<Side> sides, Changes changes)
        {
            foreach (var side in sides)
            {
                var giver = side.Giver;
                var receiver = side.Receiver;
                giver.Gold -= side.Offer.Gold;
                receiver.Gold += side.Offer.Gold;
                giver.BankGold -= side.Offer.BankGold;
                receiver.BankGold += side.Offer.BankGold;
                changes.Gold.Add(side);

                foreach (var (item, amount) in side.Offer.Items)
                {
                    if (!giver.Inventory.TryConsume(item, amount))
                    {
                        return false;
                    }

                    var moved = new MovedItem(side, item, item.ItemInstance.ItemVNum, amount);
                    changes.Moved.Add(moved);
                    var remaining = giver.Inventory.TryGetValue(item.ItemInstanceId, out var left) ? left : null;
                    changes.Packets.Add(new KeyValuePair<long, IvnPacket>(giver.VisualId,
                        remaining.GeneratePocketChange(item.Type.ToPocketType(), item.Slot)));
                }
            }

            foreach (var moved in changes.Moved.ToList())
            {
                var (side, item, _, amount) = moved;
                var clone = CloneForReceiver(item.ItemInstance, amount);
                var placed = inventoryService.PlaceItem(side.Receiver, InventoryItemInstance.Create(clone, side.Receiver.VisualId)) ?? [];
                moved.Placed = placed;
                if (placed.Sum(p => p.Added) != amount)
                {
                    return false;
                }

                changes.Packets.AddRange(placed.Select(p => new KeyValuePair<long, IvnPacket>(side.Receiver.VisualId,
                    p.Stack.GeneratePocketChange(p.Stack.Type.ToPocketType(), p.Stack.Slot))));
            }

            return true;
        }

        // Undoes only what this exchange moved, so anything either character gained or spent meanwhile stays. What a
        // receiver has already used is not taken back, and the giver is not paid back for it either.
        private void Undo(Changes changes)
        {
            var returnable = new List<MovedItem>();
            foreach (var moved in Enumerable.Reverse(changes.Moved))
            {
                if (moved.Side.Receiver.Inventory.TryUndoPlacement(moved.Placed))
                {
                    returnable.Add(moved);
                    continue;
                }

                logger.LogError(logLanguage[LogLanguageKey.EXCHANGE_ITEM_NOT_RETURNED], moved.VNum, moved.Amount,
                    moved.Side.Receiver.CharacterId, moved.Side.Giver.CharacterId);
            }

            foreach (var moved in returnable)
            {
                inventoryService.RestoreConsumed(moved.Side.Giver, moved.Item, moved.Amount);
            }

            foreach (var side in Enumerable.Reverse(changes.Gold))
            {
                var (giver, offer, receiver) = side;
                var gold = Math.Min(offer.Gold, Math.Max(0, receiver.Gold));
                receiver.Gold -= gold;
                giver.Gold += gold;
                if (gold != offer.Gold)
                {
                    logger.LogError(logLanguage[LogLanguageKey.EXCHANGE_GOLD_NOT_RETURNED], gold, offer.Gold,
                        receiver.CharacterId, giver.CharacterId);
                }

                var bankGold = Math.Min(offer.BankGold, Math.Max(0, receiver.BankGold));
                receiver.BankGold -= bankGold;
                giver.BankGold += bankGold;
                if (bankGold != offer.BankGold)
                {
                    logger.LogError(logLanguage[LogLanguageKey.EXCHANGE_BANK_GOLD_NOT_RETURNED], bankGold, offer.BankGold,
                        receiver.CharacterId, giver.CharacterId);
                }

                foreach (var character in new[] { giver, receiver })
                {
                    character.Account.BankMoney = character.BankGold;
                }
            }
        }

        private static IItemInstance CloneForReceiver(IItemInstance source, short amount)
        {
            var clone = (IItemInstance)source.Clone();
            clone.Id = Guid.NewGuid();
            clone.Amount = amount;
            if (clone is IItemWithOptions { EquipmentOptions: { } equipmentOptions } wearable)
            {
                wearable.EquipmentOptions = equipmentOptions.Select(o => o.CopyFor(clone.Id)).ToList();
                wearable.HasChangedOptions = equipmentOptions.Count > 0;
            }

            return clone;
        }
    }
}
