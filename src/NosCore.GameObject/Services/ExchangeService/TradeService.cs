//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Logging;
using NodaTime;
using NosCore.Algorithm.BankService;
using NosCore.Data.Enumerations.Audit;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Group;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Services.BlackListService;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BankService;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.PlayerActionLogService;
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
using System;
using NosCore.GameObject.Services.ItemGenerationService.Item;

namespace NosCore.GameObject.Services.ExchangeService
{
    public class TradeService(IExchangeService exchangeService, ILogger<TradeService> logger,
            IBlacklistCacheService blacklistCache, ILogLanguageLocalizer<LogLanguageKey> logLanguage,
            ISessionRegistry sessionRegistry, ITransferService transferService, IClock clock, IBankService bankService,
            IPlayerActionLogService playerActionLog)
        : ITradeService
    {
        private static readonly HashSet<PocketType> TradablePockets =
        [
            PocketType.Equipment, PocketType.Main, PocketType.Etc, PocketType.Specialist, PocketType.Costume
        ];

        public async Task RequestAsync(ClientSession clientSession, long? targetId)
        {
            var hasTarget = FindTarget(clientSession, targetId, out var target);
            if (clientSession.Character.InExchange)
            {
                await clientSession.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.AlreadyTrading));
                return;
            }

            if (hasTarget && target.VisualId == clientSession.Character.VisualId)
            {
                await clientSession.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.WantTradeYourself));
                return;
            }

            if (hasTarget && target.InExchange)
            {
                await clientSession.SendPacketAsync(I18NPackets.Infoi2(Game18NConstString.TradingWithSomeoneElse, 1, target.Name));
                return;
            }

            if (!hasTarget || target.ExchangeBlocked)
            {
                await clientSession.SendPacketAsync(I18NPackets.Infoi2(Game18NConstString.BlockingTrades, 1, hasTarget ? target.Name : ""));
                return;
            }

            if (RaidRefusal(clientSession.Character, target) is { } raidRefusal)
            {
                await clientSession.SendPacketAsync(I18NPackets.Infoi(raidRefusal));
                return;
            }

            if (await blacklistCache.HasBlacklistedAsync(clientSession.Character.VisualId, target.VisualId))
            {
                await clientSession.SendPacketAsync(clientSession.Character.GenerateSayi(SayColorType.Yellow, Game18NConstString.AlreadyBlacklisted));
                return;
            }

            if (clientSession.Character.InShop || target.InShop)
            {
                await clientSession.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.CanNotTradeShopOwners));
                return;
            }

            var now = clock.GetCurrentInstant();
            if (clientSession.Character.IsInCombat(now))
            {
                await clientSession.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.CanNotTradeDuringCombat));
                return;
            }

            if (target.IsInCombat(now))
            {
                await clientSession.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.CanNotTradeSomeoneInCombat));
                return;
            }

            if (await blacklistCache.HasBlacklistedAsync(target.VisualId, clientSession.Character.VisualId))
            {
                await clientSession.SendPacketAsync(I18NPackets.Infoi2(Game18NConstString.BlockingTrades, 1, target.Name));
                return;
            }

            var cooldown = exchangeService.GetRequestCooldown(clientSession.Character);
            if (cooldown.HasValue)
            {
                await clientSession.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.CannotSendInvite,
                    4, (int)Math.Ceiling(cooldown.Value.TotalSeconds)));
                return;
            }

            exchangeService.RegisterRequest(clientSession.Character, target.VisualId);

            await clientSession.SendPacketAsync(I18NPackets.Infoi2(Game18NConstString.YouInvitedToTrade, 1, target.Name));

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
                await clientSession.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.CanNotTradeShopOwners));
                return;
            }

            if (!hasTarget || !exchangeService.TakeRequest(target, clientSession.Character.VisualId))
            {
                logger.LogWarning(logLanguage[LogLanguageKey.INVALID_EXCHANGE]);
                return;
            }

            if (clientSession.Character.ExchangeBlocked || target.ExchangeBlocked
                || RaidRefusal(clientSession.Character, target) != null
                || await blacklistCache.HasBlacklistedAsync(clientSession.Character.VisualId, target.VisualId)
                || await blacklistCache.HasBlacklistedAsync(target.VisualId, clientSession.Character.VisualId))
            {
                return;
            }

            var now = clock.GetCurrentInstant();
            if (clientSession.Character.IsInCombat(now) || target.IsInCombat(now))
            {
                await clientSession.SendPacketAsync(I18NPackets.Infoi(clientSession.Character.IsInCombat(now)
                    ? Game18NConstString.CanNotTradeDuringCombat
                    : Game18NConstString.CanNotTradeSomeoneInCombat));
                return;
            }

            if (!exchangeService.OpenExchange(clientSession.Character, target))
            {
                await clientSession.SendPacketAsync(clientSession.Character.InExchange
                    ? I18NPackets.Infoi(Game18NConstString.AlreadyTrading)
                    : I18NPackets.Infoi2(Game18NConstString.TradingWithSomeoneElse, 1, target.Name));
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
                logger.LogWarning(logLanguage[LogLanguageKey.INVALID_EXCHANGE]);
                return;
            }

            await target.SendPacketAsync(target.GenerateSayi2(SayColorType.Yellow, Game18NConstString.CancelledTrade, 1, clientSession.Character.Name ?? ""));
            await clientSession.SendPacketAsync(clientSession.Character.GenerateSayi(SayColorType.Yellow, Game18NConstString.TradeCancelled2));
        }

        public async Task ConfirmAsync(ClientSession clientSession)
        {
            if (clientSession.Character.InShop)
            {
                logger.LogError(logLanguage[LogLanguageKey.PLAYER_IN_SHOP], clientSession.Character.Name ?? "");
                return;
            }

            var targetId = clientSession.Character.Exchange?.PartnerId;

            if (!targetId.HasValue)
            {
                logger.LogWarning(logLanguage[LogLanguageKey.INVALID_EXCHANGE]);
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
                await clientSession.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.TradeWaitingConfirm));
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
                if (partnerSession != null && !await partnerSession.TryWithPartnerAsync(async () =>
                        result = await SettleAsync(clientSession, exchangeTarget, claim)))
                {
                    logger.LogWarning(logLanguage[LogLanguageKey.INVALID_EXCHANGE]);
                }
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
                logger.LogError(logLanguage[LogLanguageKey.PLAYER_IN_SHOP], clientSession.Character.Name ?? "");
                return;
            }

            if (!clientSession.Character.InExchange)
            {
                logger.LogWarning(logLanguage[LogLanguageKey.USER_NOT_IN_EXCHANGE]);
                return;
            }

            await exchangeService.CancelExchangeAsync(clientSession);
        }

        public async Task OfferAsync(ClientSession clientSession, long gold, long bankGold, IReadOnlyList<ExcListSubPacket?>? items)
        {
            var character = clientSession.Character;
            var targetId = character.Exchange?.PartnerId;
            if (!targetId.HasValue)
            {
                logger.LogWarning(logLanguage[LogLanguageKey.USER_NOT_IN_EXCHANGE]);
                return;
            }

            if ((gold < 0) || (bankGold < 0)
                || (gold > character.Gold) || (bankGold > character.BankGold / BankUnits.GoldPerUnit))
            {
                logger.LogWarning(logLanguage[LogLanguageKey.NOT_ENOUGH_GOLD]);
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
                        : character.Inventory.LoadBySlotAndType(value.Slot, (NoscorePocketType)value.PocketType);

                    if ((value == null) || (item == null) || (item.ItemInstance.Amount < value.Amount) || offer.ContainsKey(item))
                    {
                        await exchangeService.CancelExchangeAsync(clientSession);
                        logger.LogWarning(logLanguage[LogLanguageKey.INVALID_EXCHANGE_LIST]);
                        return;
                    }

                    if (!item.ItemInstance.CanChangeHands())
                    {
                        await exchangeService.CancelExchangeAsync(clientSession);
                        await clientSession.SendPacketAsync(character.GenerateSayi(SayColorType.Red, Game18NConstString.SomeItemsCannotBeTraded));
                        logger.LogWarning(logLanguage[LogLanguageKey.CANNOT_TRADE_NOT_TRADABLE_ITEM]);
                        return;
                    }

                    offer[item] = value.Amount;

                    var subPacket = new ServerExcListSubPacket
                    {
                        ExchangeSlot = i,
                        PocketType = value.PocketType,
                        ItemVnum = item.ItemInstance.ItemVNum,
                        Upgrade = item.ItemInstance.Upgrade,
                        AmountOrRare = value.PocketType == PocketType.Equipment ? item.ItemInstance.Rare : value.Amount,
                        Unknown = value.PocketType == PocketType.Equipment ? (byte)0 : null,
                        Unknown2 = value.PocketType == PocketType.Equipment ? (byte)0 : null
                    };


                    subPacketList.Add(subPacket);
                    i++;
                }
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
            hasTarget = FindTarget(clientSession, visualId, out target);

            if (clientSession.Character.InShop || (hasTarget && target.InShop))
            {
                logger.LogError(logLanguage[LogLanguageKey.PLAYER_IN_SHOP], clientSession.Character.Name ?? "");
                return false;
            }

            return true;
        }

        // A raid team is a group of another type; its members trade with no one, inside the team or out.
        private static Game18NConstString? RaidRefusal(PlayerComponentBundle requester, PlayerComponentBundle target) =>
            requester.Group.Type != GroupType.Group ? Game18NConstString.RaidMembersCannotTrade
            : target.Group.Type != GroupType.Group ? Game18NConstString.CantTradeRaidMember
            : null;

        private bool FindTarget(ClientSession clientSession, long? visualId, out PlayerComponentBundle target) =>
            sessionRegistry.TryGetCharacter(s =>
                (s.VisualId == visualId) &&
                (s.MapInstanceId == clientSession.Character.MapInstanceId), out target);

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

            RecordGiven(character, sessionOffer, exchangeTarget);
            RecordGiven(exchangeTarget, targetOffer, character);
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

        private void RecordGiven(PlayerComponentBundle giver, TransferOffer offer, PlayerComponentBundle receiver)
        {
            foreach (var (item, amount) in offer.Items)
            {
                playerActionLog.Record(giver, PlayerAction.OfItem(PlayerActionType.TradeItemGiven, item.ItemInstance, amount)
                    with { OtherCharacterId = receiver.CharacterId });
            }

            if (offer.Gold > 0)
            {
                playerActionLog.Record(giver, new PlayerAction(PlayerActionType.TradeGoldGiven)
                    { OtherCharacterId = receiver.CharacterId, Gold = offer.Gold });
            }

            if (offer.BankGold > 0)
            {
                playerActionLog.Record(giver, new PlayerAction(PlayerActionType.TradeBankGoldGiven)
                    { OtherCharacterId = receiver.CharacterId, Gold = offer.BankGold });
            }
        }
    }
}
