//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Options;
using NosCore.Algorithm.BazaarFeeService;
using NosCore.Core.Configuration;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.InterChannelCommunication.Hubs.BazaarHub;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.ShellOptionService;
using NosCore.Packets.ClientPackets.Bazaar;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Bazaar;
using NosCore.Shared.Enumerations;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NosCore.Data.Enumerations.Audit;
using NosCore.GameObject.Services.PlayerActionLogService;

namespace NosCore.GameObject.Services.BazaarService
{
    public interface IBazaarClaimService
    {
        Task ClaimAsync(ClientSession session, CScalcPacket claim);
    }

    // A seller collecting what a listing earned, and what is left of it once it sold out, expired or is withdrawn.
    public class BazaarClaimService(IBazaarTradeService trade, IInventoryService inventoryService, IOptions<WorldConfiguration> configuration,
            IBazaarHub bazaarHub, IDao<IItemInstanceDto?, Guid> itemInstanceDao, IShellOptionService shellOptionService,
            IBazaarFeeService bazaarFeeService, IItemGenerationService itemProvider, IBazaarListService bazaarList,
            IPlayerActionLogService playerActionLog)
        : IBazaarClaimService
    {
        public async Task ClaimAsync(ClientSession session, CScalcPacket claimPacket)
        {
            var bz = (await bazaarHub.GetBazaar(claimPacket.BazaarId, null, null, null, null, null, null, null, null)).FirstOrDefault();
            if ((bz?.BazaarItem == null) || (bz.ItemInstance == null) ||
                (bz.BazaarItem.SellerId != session.Character.CharacterId))
            {
                await session.SendPacketAsync(new RCScalcPacket
                { Type = VisualType.Player, Price = 0, RemainingAmount = 0, Amount = 0, Taxes = 0, Total = 0 });
                return;
            }

            // Sales can still land until the claim, so the checks assume the best case for gold
            // and the worst case for space.
            if ((bz.ItemInstance.Amount > 0) &&
                !inventoryService.CanAddItem(session.Character, bz.ItemInstance.ItemVNum))
            {
                await session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.NotEnoughSpace));
                await SendClaimFailureAsync(session, bz.BazaarItem, bz.ItemInstance.ItemVNum);
                return;
            }

            var maxGold = configuration.Value.MaxGoldAmount;
            if (session.Character.Gold + Payout(bz.BazaarItem, bz.BazaarItem.Amount) > maxGold)
            {
                await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.MaxGoldReached));
                await SendClaimFailureAsync(session, bz.BazaarItem, bz.ItemInstance.ItemVNum);
                return;
            }

            List<PlacedStack>? placed = null;
            var (state, claim) = await trade.TradeAsync(session, LogLanguageKey.BAZAAR_DELETE_ERROR,
                operationId => bazaarHub.ClaimBazaarAsync(operationId, claimPacket.BazaarId, session.Character.CharacterId),
                answer => answer != null,
                async answer =>
                {
                    if (answer is null || !BazaarHubOperations.CanApply(session) || (session.Character.Gold + answer.Gold > maxGold))
                    {
                        return null;
                    }

                    IItemInstance? item = null;

                    if (answer.Item != null)
                    {
                        // Read back from the database: the claim crossed the bus as the base item type.
                        var listedId = answer.Item.Id;
                        var listed = await itemInstanceDao.FirstOrDefaultAsync(s => s.Id == listedId);
                        item = itemProvider.Convert(listed ?? answer.Item);
                        item.Id = Guid.NewGuid();
                        item.Amount = answer.ReturnedAmount;
                        if (!await BazaarHubOperations.CarryOptionsAsync(shellOptionService, itemInstanceDao, item, listedId))
                        {
                            return null;
                        }

                        placed = inventoryService.PlaceItem(session.Character,
                            InventoryItemInstance.Create(item, session.Character.CharacterId));
                        if (placed is not { Count: > 0 })
                        {
                            await BazaarHubOperations.DropAsync(itemInstanceDao, item);
                            return null;
                        }
                    }

                    session.Character.Gold += answer.Gold;
                    return async () =>
                    {
                        session.Character.Gold -= answer.Gold;
                        if (placed != null && item != null)
                        {
                            await trade.TakeBackAsync(session, placed, item);
                        }
                    };
                });

            if (state != BazaarTradeState.Settled || claim == null)
            {
                if (state != BazaarTradeState.NotApplied || BazaarHubOperations.CanApply(session))
                {
                    await SendClaimFailureAsync(session, bz.BazaarItem, bz.ItemInstance.ItemVNum);
                }

                return;
            }

            // A sold-out listing hands back gold only; its row keeps the listed instance to tie it to the listing.
            var claimed = placed is { Count: > 0 }
                ? PlayerAction.OfPlaced(PlayerActionType.BazaarClaimed, placed, gold: claim.Gold)
                : [new PlayerAction(PlayerActionType.BazaarClaimed)
                {
                    ItemVNum = bz.ItemInstance.ItemVNum,
                    ItemInstanceId = bz.ItemInstance.Id,
                    Amount = claim.ReturnedAmount,
                    Gold = claim.Gold
                }];
            foreach (var action in claimed)
            {
                playerActionLog.Record(session.Character, action);
            }

            var newInv = placed?.Select(p => p.Stack).ToList();
            var listing = claim.Listing;
            await session.SendPacketAsync(session.Character.GenerateSayi(SayColorType.Yellow, Game18NConstString.PurchaseCompleted,
                2, bz.ItemInstance.ItemVNum.ToString(), claim.ReturnedAmount));
            await session.SendPacketAsync(session.Character.GenerateSayi(SayColorType.Yellow, Game18NConstString.PurchaseCompletedWithGoldUsed,
                4, claim.Gold));
            await session.SendPacketAsync(session.Character.GenerateGold());
            if (newInv != null)
            {
                await session.SendPacketAsync(newInv.GeneratePocketChange());
            }

            await session.SendPacketAsync(new RCScalcPacket
            {
                Type = VisualType.Player,
                Price = listing.Price,
                RemainingAmount = claim.SoldAmount,
                Amount = listing.Amount,
                Taxes = (short)claim.Taxes,
                Total = claim.Gold + claim.Taxes,
                ItemVNum = bz.ItemInstance.ItemVNum
            });
            await bazaarList.SendOwnListingsAsync(session, new CSListPacket { Index = 0, Filter = BazaarStatusType.Default });
        }

        private long Payout(BazaarItemDto listing, short soldAmount)
        {
            var gross = listing.Price * soldAmount;
            return gross - bazaarFeeService.GetSaleTax(gross, listing.MedalUsed);
        }

        private static Task SendClaimFailureAsync(ClientSession session, BazaarItemDto listing, short itemVNum) =>
            session.SendPacketAsync(new RCScalcPacket
            {
                Type = VisualType.Player, Price = listing.Price, RemainingAmount = 0,
                Amount = listing.Amount, Taxes = 0, Total = 0, ItemVNum = itemVNum
            });
    }
}
