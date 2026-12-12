//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Logging;
using NodaTime;
using NosCore.Algorithm.BankService;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.Enumerations;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.InterChannelCommunication.Hubs.BlacklistHub;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BankService;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.TransferService;
using NosCore.Packets.ClientPackets.Exchanges;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Exchanges;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Shared.I18N;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Threading;
using System;

namespace NosCore.GameObject.Services.ExchangeService
{
    public class TradeService(IExchangeService exchangeService, ILogger<TradeService> logger,
            IBlacklistHub blacklistHttpClient, ILogLanguageLocalizer<LogLanguageKey> logLanguage,
            ISessionRegistry sessionRegistry, ITransferService transferService, IClock clock, IBankService bankService)
        : ITradeService
    {
        private static readonly HashSet<PocketType> TradablePockets =
        [
            PocketType.Equipment, PocketType.Main, PocketType.Etc, PocketType.Specialist, PocketType.Costume
        ];

        public async Task RequestAsync(ClientSession clientSession, long? targetId)
        {
            if (!TryFindTarget(clientSession, targetId, out var target, out var hasTarget))
            {
                return;
            }

            if (clientSession.Character.InExchange || (hasTarget && target.InExchange))
            {
                await clientSession.SendPacketAsync(new Infoi2Packet
                {
                    Message = Game18NConstString.TradingWithSomeoneElse,
                    ArgumentType = 1,
                    Game18NArguments = { hasTarget ? target.Name : "" }
                });
                return;
            }

            if (!hasTarget || target.ExchangeBlocked || (target.VisualId == clientSession.Character.VisualId))
            {
                await clientSession.SendPacketAsync(new Infoi2Packet
                {
                    Message = Game18NConstString.BlockingTrades,
                    ArgumentType = 1,
                    Game18NArguments = { hasTarget ? target.Name : "" }
                });
                return;
            }

            if (await IsBlacklistedByAsync(clientSession.Character.VisualId, target.VisualId))
            {
                await clientSession.SendPacketAsync(clientSession.Character.GenerateSayi(SayColorType.Yellow, Game18NConstString.AlreadyBlacklisted));
                return;
            }

            if (clientSession.Character.InShop || target.InShop)
            {
                await clientSession.SendPacketAsync(new InfoiPacket
                {
                    Message = Game18NConstString.CanNotTradeShopOwners
                });
                return;
            }

            var now = clock.GetCurrentInstant();
            if (clientSession.Character.IsInCombat(now))
            {
                await clientSession.SendPacketAsync(new InfoiPacket { Message = Game18NConstString.CanNotTradeDuringCombat });
                return;
            }

            if (target.IsInCombat(now))
            {
                await clientSession.SendPacketAsync(new InfoiPacket { Message = Game18NConstString.CanNotTradeSomeoneInCombat });
                return;
            }

            if (await IsBlacklistedByAsync(target.VisualId, clientSession.Character.VisualId))
            {
                await clientSession.SendPacketAsync(new Infoi2Packet
                {
                    Message = Game18NConstString.BlockingTrades,
                    ArgumentType = 1,
                    Game18NArguments = { target.Name }
                });
                return;
            }

            var cooldown = exchangeService.GetRequestCooldown(clientSession.Character);
            if (cooldown.HasValue)
            {
                await clientSession.SendPacketAsync(new InfoiPacket
                {
                    Message = Game18NConstString.CannotSendInvite,
                    ArgumentType = 4,
                    Game18NArguments = { (int)Math.Ceiling(cooldown.Value.TotalSeconds) }
                });
                return;
            }

            exchangeService.RegisterRequest(clientSession.Character, target.VisualId);

            await clientSession.SendPacketAsync(new Infoi2Packet
            {
                Message = Game18NConstString.YouInvitedToTrade,
                ArgumentType = 1,
                Game18NArguments = { target.Name }
            });

            await target.SendPacketAsync(new Dlgi2Packet
            {
                YesPacket = new ExchangeRequestPacket
                { RequestType = RequestExchangeType.List, VisualId = clientSession.Character.VisualId },
                NoPacket = new ExchangeRequestPacket
                { RequestType = RequestExchangeType.Declined, VisualId = clientSession.Character.VisualId },
                Question = Game18NConstString.WantAcceptTrade,
                ArgumentType = 2,
                Game18NArguments = { $"{clientSession.Character.Level}", clientSession.Character.Name ?? "" }
            });
        }

        public async Task AcceptAsync(ClientSession clientSession, long? requesterId)
        {
            if (!TryFindTarget(clientSession, requesterId, out var target, out var hasTarget))
            {
                return;
            }

            if (!hasTarget || !exchangeService.TakeRequest(target, clientSession.Character.VisualId))
            {
                logger.LogError(logLanguage[LogLanguageKey.INVALID_EXCHANGE]);
                return;
            }

            if (clientSession.Character.ExchangeBlocked || target.ExchangeBlocked
                || await IsBlacklistedByAsync(clientSession.Character.VisualId, target.VisualId)
                || await IsBlacklistedByAsync(target.VisualId, clientSession.Character.VisualId))
            {
                return;
            }

            if (!exchangeService.OpenExchange(clientSession.Character, target))
            {
                return;
            }

            // Each window is titled with the partner's name, taken from the id it is opened with.
            await clientSession.SendPacketAsync(target.GenerateServerExcListPacket(null, null, null));
            await target.SendPacketAsync(clientSession.Character.GenerateServerExcListPacket(null, null, null));
            await clientSession.SendPacketAsync(clientSession.Character.GenerateGbex(bankService));
            await target.SendPacketAsync(target.GenerateGbex(bankService));
        }

        public async Task DeclineAsync(ClientSession clientSession, long? requesterId)
        {
            if (!TryFindTarget(clientSession, requesterId, out var target, out var hasTarget))
            {
                return;
            }

            if (!hasTarget || !exchangeService.TakeRequest(target, clientSession.Character.VisualId))
            {
                logger.LogError(logLanguage[LogLanguageKey.INVALID_EXCHANGE]);
                return;
            }

            await target.SendPacketAsync(target.GenerateSayi2(SayColorType.Yellow, Game18NConstString.CancelledTrade, 1, clientSession.Character.Name ?? ""));
            await clientSession.SendPacketAsync(clientSession.Character.GenerateSayi(SayColorType.Yellow, Game18NConstString.TradeCancelled2));
        }

        public async Task ConfirmAsync(ClientSession clientSession)
        {
            if (clientSession.Character.InShop)
            {
                logger.LogError(logLanguage[LogLanguageKey.PLAYER_IN_SHOP]);
                return;
            }

            var targetId = clientSession.Character.Exchange?.PartnerId;

            if (!targetId.HasValue)
            {
                logger.LogError(logLanguage[LogLanguageKey.INVALID_EXCHANGE]);
                return;
            }

            if (!sessionRegistry.TryGetCharacter(s =>
                (s.VisualId == targetId.Value) && (s.MapInstance == clientSession.Character.MapInstance), out var exchangeTarget))
            {
                logger.LogError(logLanguage[LogLanguageKey.CANT_FIND_CHARACTER]);
                return;
            }

            var claim = exchangeService.ConfirmExchange(clientSession.Character);
            if (claim == null)
            {
                await clientSession.SendPacketAsync(new InfoiPacket
                {
                    Message = Game18NConstString.TradeWaitingConfirm
                });
                return;
            }

            // The caller holds its own session's packet lock. Only the side whose
            // confirmation claimed the trade gets here, and a player is in one trade at a
            // time, so taking the partner's lock as well cannot wait in a cycle.
            // Taken while the partner is still in the trade: once the close below completes, a
            // partner who is leaving can have its entity cleared.
            var partnerSender = exchangeTarget.Sender;
            var result = ExchangeResultType.Failure;
            try
            {
                var partnerSession = sessionRegistry.GetSessionByCharacterId(exchangeTarget.VisualId);
                if (partnerSession != null)
                {
                    using var timeout = new CancellationTokenSource(ExchangeService.PartnerLockWait);
                    using (await partnerSession.AcquirePacketLockAsync(timeout.Token))
                    {
                        result = await SettleAsync(clientSession, exchangeTarget, claim);
                    }
                }
            }
            catch (OperationCanceledException)
            {
                logger.LogError(logLanguage[LogLanguageKey.INVALID_EXCHANGE]);
            }
            finally
            {
                var settled = exchangeService.CloseExchange(clientSession.Character, result);
                await clientSession.SendPacketAsync(settled);
                if (partnerSender != null)
                {
                    await partnerSender.SendPacketAsync(settled);
                }
            }
        }

        public async Task CancelAsync(ClientSession clientSession)
        {
            if (clientSession.Character.InShop)
            {
                logger.LogError(logLanguage[LogLanguageKey.PLAYER_IN_SHOP]);
                return;
            }

            var cancelId = clientSession.Character.Exchange?.PartnerId;
            if (!cancelId.HasValue)
            {
                logger.LogError(logLanguage[LogLanguageKey.USER_NOT_IN_EXCHANGE]);
                return;
            }

            var cancelled = exchangeService.CancelExchange(clientSession.Character);
            if (cancelled == null)
            {
                return;
            }

            if (sessionRegistry.TryGetCharacter(s => s.VisualId == cancelId.Value, out var cancelTarget))
            {
                await cancelTarget.SendPacketAsync(cancelled);
            }
            await clientSession.SendPacketAsync(cancelled);
        }

        public async Task OfferAsync(ClientSession clientSession, long gold, long bankGold, IReadOnlyList<ExcListSubPacket?>? items)
        {
            var character = clientSession.Character;
            var targetId = character.Exchange?.PartnerId;
            if (!targetId.HasValue)
            {
                logger.LogError(logLanguage[LogLanguageKey.USER_NOT_IN_EXCHANGE]);
                return;
            }

            if ((gold < 0) || (bankGold < 0)
                || (gold > character.Gold) || (bankGold > character.BankGold / BankUnits.GoldPerUnit))
            {
                logger.LogError(logLanguage[LogLanguageKey.NOT_ENOUGH_GOLD]);
                return;
            }

            var subPacketList = new List<ServerExcListSubPacket?>();
            var offer = new OrderedDictionary<InventoryItemInstance, short>();

            var hasTarget = sessionRegistry.TryGetCharacter(s =>
                (s.VisualId == targetId.Value) &&
                (s.MapInstanceId == character.MapInstanceId), out var target);

            if ((items?.Count > 0) && hasTarget)
            {
                byte i = 0;
                foreach (var value in items)
                {
                    var item = value == null || value.Amount <= 0 || value.Slot < 0 || !TradablePockets.Contains(value.PocketType)
                        ? null
                        : character.InventoryService.LoadBySlotAndType(value.Slot, (NoscorePocketType)value.PocketType);

                    if ((value == null) || (item == null) || (item.ItemInstance.Amount < value.Amount) || offer.ContainsKey(item))
                    {
                        await CancelOfferAsync(clientSession, target);
                        logger.LogError(logLanguage[LogLanguageKey.INVALID_EXCHANGE_LIST]);
                        return;
                    }

                    if (!item.ItemInstance.Item.IsTradable)
                    {
                        await CancelOfferAsync(clientSession, target);
                        logger.LogError(
                            logLanguage[LogLanguageKey.CANNOT_TRADE_NOT_TRADABLE_ITEM]);
                        return;
                    }

                    offer[item] = value.Amount;

                    var subPacket = new ServerExcListSubPacket
                    {
                        ExchangeSlot = i,
                        PocketType = value.PocketType,
                        ItemVnum = item.ItemInstance.ItemVNum,
                        Upgrade = item.ItemInstance.Upgrade,
                        AmountOrRare = value.PocketType == PocketType.Equipment ? item.ItemInstance.Rare : value.Amount
                    };


                    subPacketList.Add(subPacket);
                    i++;
                }
            }
            else
            {
                subPacketList.Add(new ServerExcListSubPacket { ExchangeSlot = null });
            }

            if (!exchangeService.SetOffer(character, gold, bankGold * BankUnits.GoldPerUnit, offer))
            {
                return;
            }

            if (hasTarget)
            {
                await target.SendPacketAsync(
                    character.GenerateServerExcListPacket(gold, bankGold, subPacketList));
            }
        }

        // Finds the other player on the same map; false when either side is running a shop.
        private bool TryFindTarget(ClientSession clientSession, long? visualId, out PlayerComponentBundle target, out bool hasTarget)
        {
            hasTarget = sessionRegistry.TryGetCharacter(s =>
                (s.VisualId == visualId) &&
                (s.MapInstanceId == clientSession.Character.MapInstanceId), out target);

            if (clientSession.Character.InShop || (hasTarget && target.InShop))
            {
                logger.LogError(logLanguage[LogLanguageKey.PLAYER_IN_SHOP]);
                return false;
            }

            return true;
        }

        private async Task<ExchangeResultType> SettleAsync(ClientSession clientSession, PlayerComponentBundle exchangeTarget,
            ClaimedExchange claim)
        {
            var validation = exchangeService.ValidateExchange(clientSession, exchangeTarget, claim.Own, claim.Partner);
            if (validation.Item1 == ExchangeResultType.Failure)
            {
                foreach (var infoPacket in validation.Item2 ?? new())
                {
                    if (infoPacket.Key == clientSession.Character.CharacterId)
                    {
                        await clientSession.SendPacketAsync(infoPacket.Value);
                    }
                    else if (infoPacket.Key == exchangeTarget.VisualId)
                    {
                        await exchangeTarget.SendPacketAsync(infoPacket.Value);
                    }
                }

                return ExchangeResultType.Failure;
            }

            var character = clientSession.Character;
            var sessionOffer = claim.Own.ToOffer();
            var targetOffer = claim.Partner.ToOffer();
            var itemList = await transferService.TransferAsync(character, sessionOffer, exchangeTarget, targetOffer);
            if (itemList == null)
            {
                return ExchangeResultType.Failure;
            }

            foreach (var item in itemList)
            {
                await (item.Key == character.CharacterId ? clientSession.SendPacketAsync(item.Value)
                    : exchangeTarget.SendPacketAsync(item.Value));
            }

            if (sessionOffer.Gold != 0 || targetOffer.Gold != 0)
            {
                await character.SendGoldAsync();
                await exchangeTarget.SendGoldAsync();
            }

            return ExchangeResultType.Success;
        }

        private async Task CancelOfferAsync(ClientSession clientSession, PlayerComponentBundle target)
        {
            var closeExchange = exchangeService.CancelExchange(clientSession.Character);
            if (closeExchange == null)
            {
                return;
            }

            await clientSession.SendPacketAsync(closeExchange);
            await target.SendPacketAsync(closeExchange);
        }

        private async Task<bool> IsBlacklistedByAsync(long characterId, long otherId)
        {
            var blacklisted = await blacklistHttpClient.GetBlacklistedAsync(characterId);
            return blacklisted.Any(s => s.CharacterId == otherId);
        }
    }
}
