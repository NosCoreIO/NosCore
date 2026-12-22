//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Options;
using NodaTime;
using NosCore.Core.Configuration;
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.Ecs.Lifecycles;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Exchanges;
using NosCore.Shared.I18N;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NosCore.GameObject.Services.ItemGenerationService.Item;

namespace NosCore.GameObject.Services.ExchangeService
{
    public class ExchangeService(IInventoryService inventoryService, IOptions<WorldConfiguration> worldConfiguration, ILogger<ExchangeService> logger,
            ILogLanguageLocalizer<LogLanguageKey> logLanguage,
            ISessionRegistry sessionRegistry, IClock clock)
        : IExchangeService, ISingletonService
    {
        public static readonly Duration RequestLifetime = Duration.FromSeconds(30);

        public static readonly Duration RequestCooldown = Duration.FromSeconds(5);

        // Every claim ends in a close: the settling side waits this long at most for the partner's
        // packet lock and closes the trade whatever happens, which is what a leaving player waits for.
        public static readonly TimeSpan PartnerLockWait = TimeSpan.FromSeconds(5);

        private readonly object _openLock = new();

        public Duration? GetRequestCooldown(PlayerComponentBundle requester)
        {
            if (requester.LastExchangeRequest is not { } last)
            {
                return null;
            }

            var remaining = last + RequestCooldown - clock.GetCurrentInstant();
            return remaining > Duration.Zero ? remaining : null;
        }

        public void RegisterRequest(PlayerComponentBundle requester, long targetId)
        {
            var now = clock.GetCurrentInstant();
            requester.ExchangeRequestCharacterIds[targetId] = now;
            requester.LastExchangeRequest = now;
        }

        public bool TakeRequest(PlayerComponentBundle requester, long targetId)
        {
            return requester.ExchangeRequestCharacterIds.TryRemove(targetId, out var requestedAt)
                && clock.GetCurrentInstant() - requestedAt <= RequestLifetime;
        }

        public bool SetOffer(PlayerComponentBundle player, long gold, long bankGold,
            IReadOnlyDictionary<InventoryItemInstance, short> items)
        {
            var data = player.Exchange;
            if (data == null)
            {
                logger.LogWarning(logLanguage[LogLanguageKey.INVALID_EXCHANGE]);
                return false;
            }

            var partner = data.Partner;

            lock (data.Settlement)
            {
                if (data.Settlement.IsClaimed)
                {
                    return false;
                }

                data.ExchangeItems = new OrderedDictionary<InventoryItemInstance, short>(items);
                data.Gold = gold;
                data.BankGold = bankGold;
                data.ExchangeConfirmed = false;
                partner.ExchangeConfirmed = false;
                return true;
            }
        }

        public Tuple<ExchangeResultType, Dictionary<long, IPacket>?> ValidateExchange(ClientSession session,
            PlayerComponentBundle targetSession, ExchangeData exchangeInfo, ExchangeData targetInfo)
        {
            var dictionary = new Dictionary<long, IPacket>();

            if (exchangeInfo.Gold > session.Character.Gold || exchangeInfo.BankGold > session.Character.BankGold)
            {
                dictionary.Add(session.Character.CharacterId, I18NPackets.Infoi(exchangeInfo.Gold > session.Character.Gold ? Game18NConstString.NotEnoughGold : Game18NConstString.NotEnoughFounds));
                return new Tuple<ExchangeResultType, Dictionary<long, IPacket>?>(ExchangeResultType.Failure,
                    dictionary);
            }

            if (targetInfo.Gold > targetSession.Gold || targetInfo.BankGold > targetSession.BankGold)
            {
                dictionary.Add(targetSession.VisualId, I18NPackets.Infoi(targetInfo.Gold > targetSession.Gold ? Game18NConstString.NotEnoughGold : Game18NConstString.NotEnoughFounds));
                return new Tuple<ExchangeResultType, Dictionary<long, IPacket>?>(ExchangeResultType.Failure,
                    dictionary);
            }

            if (exchangeInfo.Gold + targetSession.Gold > worldConfiguration.Value.MaxGoldAmount)
            {
                dictionary.Add(targetSession.VisualId, I18NPackets.Infoi(Game18NConstString.MaxGoldReached));
                return new Tuple<ExchangeResultType, Dictionary<long, IPacket>?>(ExchangeResultType.Failure,
                    dictionary);
            }

            if (targetInfo.Gold + session.Character.Gold > worldConfiguration.Value.MaxGoldAmount)
            {
                dictionary.Add(session.Character.CharacterId, I18NPackets.Infoi(Game18NConstString.MaxGoldReached));
                return new Tuple<ExchangeResultType, Dictionary<long, IPacket>?>(ExchangeResultType.Failure,
                    dictionary);
            }

            if (exchangeInfo.BankGold + targetSession.BankGold > worldConfiguration.Value.MaxBankGoldAmount)
            {
                dictionary.Add(targetSession.VisualId, I18NPackets.Infoi(Game18NConstString.CanNotDepositAnymore));
                return new Tuple<ExchangeResultType, Dictionary<long, IPacket>?>(ExchangeResultType.Failure,
                    dictionary);
            }

            if (targetInfo.BankGold + session.Character.BankGold > worldConfiguration.Value.MaxBankGoldAmount)
            {
                dictionary.Add(session.Character.CharacterId, I18NPackets.Infoi(Game18NConstString.CanNotDepositAnymore));
                return new Tuple<ExchangeResultType, Dictionary<long, IPacket>?>(ExchangeResultType.Failure,
                    dictionary);
            }

            if (exchangeInfo.ExchangeItems.Keys.Any(s => !s.ItemInstance.CanChangeHands()))
            {
                dictionary.Add(session.Character.CharacterId, I18NPackets.Infoi(Game18NConstString.ItemCanNotBeSold));
                return new Tuple<ExchangeResultType, Dictionary<long, IPacket>?>(ExchangeResultType.Failure,
                    dictionary);
            }

            var targetFirstItem = targetInfo.ExchangeItems.Keys.FirstOrDefault();
            var exchangeFirstItem = exchangeInfo.ExchangeItems.Keys.FirstOrDefault();

            var targetEnoughPlace = targetFirstItem == null || inventoryService.EnoughPlace(session.Character,
                targetInfo.ExchangeItems.Keys.Select(s => s.ItemInstance).ToList(),
                targetFirstItem.Type);

            var exchangeEnoughPlace = exchangeFirstItem == null || inventoryService.EnoughPlace(targetSession,
                exchangeInfo.ExchangeItems.Keys.Select(s => s.ItemInstance).ToList(),
                exchangeFirstItem.Type);

            if (targetEnoughPlace && exchangeEnoughPlace)
            {
                return new Tuple<ExchangeResultType, Dictionary<long, IPacket>?>(ExchangeResultType.Success, null);
            }

            // The trade closes for both sides, including the one that had room.
            dictionary.Add(session.Character.CharacterId, I18NPackets.Msgi(MessageType.Default, Game18NConstString.NotEnoughSpaceForTrade));
            dictionary.Add(targetSession.VisualId, I18NPackets.Msgi(MessageType.Default, Game18NConstString.NotEnoughSpaceForTrade));
            return new Tuple<ExchangeResultType, Dictionary<long, IPacket>?>(ExchangeResultType.Failure,
                dictionary);

        }

        public ClaimedExchange? ConfirmExchange(PlayerComponentBundle player)
        {
            var data = player.Exchange;
            if (data == null)
            {
                return null;
            }

            var partner = data.Partner;

            lock (data.Settlement)
            {
                if (data.Settlement.IsClaimed)
                {
                    return null;
                }

                data.ExchangeConfirmed = true;
                if (!partner.ExchangeConfirmed)
                {
                    return null;
                }

                data.Settlement.IsClaimed = true;
                return new ClaimedExchange(data, partner);
            }
        }

        public async Task<bool> CancelExchangeAsync(ClientSession session)
        {
            var data = session.Character.Exchange;
            if (data == null)
            {
                logger.LogWarning(logLanguage[LogLanguageKey.USER_NOT_IN_EXCHANGE]);
                return false;
            }

            if (!TryClaim(data.Settlement))
            {
                return false;
            }

            // Only the side that claimed the trade waits for the partner's packet lock, so two cancels
            // cannot wait on each other; a partner who cannot be locked in time is told anyway.
            var partnerLock = default(SessionPacketLock.Scope);
            if (sessionRegistry.GetSessionByCharacterId(data.PartnerId) is { } partnerSession)
            {
                using var timeout = new CancellationTokenSource(PartnerLockWait);
                try
                {
                    // Asked for here so this flow records the hold; the map is let go while it is waited for, as a
                    // packet of the partner's holding that lock waits for this map.
                    var acquiring = partnerSession.PacketLock.AcquireAsync(timeout.Token).AsTask();
                    partnerLock = await MapExecutor.StepAwayAsync(() => acquiring);
                }
                catch (OperationCanceledException)
                {
                    logger.LogWarning(logLanguage[LogLanguageKey.INVALID_EXCHANGE]);
                }
            }

            using (partnerLock)
            {
                var close = CloseExchange(session.Character, ExchangeResultType.Failure);
                if (close == null)
                {
                    return false;
                }

                await session.SendPacketAsync(close);
                if (sessionRegistry.TryGetCharacter(c => c.VisualId == data.PartnerId, out var partner))
                {
                    await partner.SendPacketAsync(close);
                }
            }

            return true;
        }

        // Runs on the map both sides stand on, often inside its life loop, so it never waits for a packet lock.
        public async Task BreakOffExchangeAsync(PlayerComponentBundle player)
        {
            if (player.Exchange is not { } data || !TryClaim(data.Settlement))
            {
                return;
            }

            var hasPartner = sessionRegistry.TryGetCharacter(c => c.VisualId == data.PartnerId, out var partner);
            if (CloseExchange(player, ExchangeResultType.Failure) is not { } close)
            {
                return;
            }

            await player.SendPacketAsync(close);
            if (hasPartner)
            {
                await partner.SendPacketAsync(close);
            }
        }

        private static bool TryClaim(ExchangeSettlement settlement)
        {
            lock (settlement)
            {
                if (settlement.IsClaimed)
                {
                    return false;
                }

                settlement.IsClaimed = true;
                return true;
            }
        }

        public async Task<ExcClosePacket?> LeaveExchangeAsync(PlayerComponentBundle player)
        {
            var settlement = player.Exchange?.Settlement;
            if (settlement == null)
            {
                return null;
            }

            bool settling;
            lock (settlement)
            {
                settling = settlement.IsClaimed;
                settlement.IsClaimed = true;
            }

            if (settling)
            {
                await settlement.Closed.Task;
            }

            return player.InExchange ? CloseExchange(player, ExchangeResultType.Failure) : null;
        }

        public ExcClosePacket? CloseExchange(PlayerComponentBundle player, ExchangeResultType resultType)
        {
            ExchangeSettlement settlement;
            lock (_openLock)
            {
                var data = player.Exchange;
                if (data == null)
                {
                    logger.LogWarning(logLanguage[LogLanguageKey.INVALID_EXCHANGE]);
                    return null;
                }

                settlement = data.Settlement;
                lock (settlement)
                {
                    settlement.IsClaimed = true;
                }

                player.EndTrade();
                if (sessionRegistry.TryGetCharacter(c => c.VisualId == data.PartnerId, out var partner)
                    && ReferenceEquals(partner.Exchange, data.Partner))
                {
                    partner.EndTrade();
                }
            }

            settlement.Closed.TrySetResult();
            return new ExcClosePacket
            {
                Type = resultType
            };
        }

        public bool OpenExchange(PlayerComponentBundle initiator, PlayerComponentBundle target)
        {
            lock (_openLock)
            {
                if (!PlayerOccupation.TryStartTrade(initiator, target))
                {
                    logger.LogError(logLanguage[LogLanguageKey.ALREADY_EXCHANGE]);
                    return false;
                }
            }

            return true;
        }
    }
}
