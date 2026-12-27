//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Services.EngagementService;
using Microsoft.Extensions.Logging;
using NodaTime;
using NosCore.Core;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.Enumerations.Interaction;
using NosCore.Data.Enumerations.Map;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.InterChannelCommunication;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.ChannelService;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.GameObject.Services.MapInstanceAccessService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.MapSpotService;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.GameObject.Services.ServicePriceService;
using NosCore.GameObject.Services.ShipService;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;
using NosCore.Shared.I18N;
using System;
using System.Threading;
using System.Threading.Tasks;

using NosCore.GameObject.Services.FamilyService;

namespace NosCore.GameObject.Services.Act4ShipService
{
    // The ship takes passengers for twenty minutes, sails five minutes after boarding closes and
    // charges the fare as it leaves. Angels and demons wait on decks of their own; what happens
    // aboard is the act4-ship script.
    public class Act4ShipService(
        IScriptedInstanceService scriptedInstanceService,
        IMapChangeService mapChangeService,
        IChannelService channelService,
        IMapInstanceAccessorService mapInstanceAccessorService,
        IRandomProvider random,
        IMapSpotCatalog mapSpots,
        IServicePriceCatalog prices,
        IClock clock, TimeProvider time, IEngagementService engagements,
        IPlayerRevivalService playerRevivalService)
        : ScriptedShipService<FactionType>(scriptedInstanceService, mapChangeService, mapInstanceAccessorService, random, clock, engagements, playerRevivalService),
            IAct4ShipService, ISingletonService
    {
        public const string Script = "act4-ship";

        public static readonly TimeSpan BoardingOpenFor = TimeSpan.FromMinutes(20);

        // From the moment boarding opens to the moment the ship sails.
        public static readonly TimeSpan CountdownLength = TimeSpan.FromMinutes(25);

        private Instant _openedAt;
        private int _boarding;

        public bool IsBoarding => Volatile.Read(ref _boarding) == 1;

        public bool TryStart()
        {
            if (Interlocked.CompareExchange(ref _boarding, 1, 0) != 0)
            {
                return false;
            }

            _openedAt = Clock.GetCurrentInstant();
            Sailings.Clear();
            _ = CloseBoardingAsync();
            return true;
        }

        private async Task CloseBoardingAsync()
        {
            await Task.Delay(BoardingOpenFor, time);
            Volatile.Write(ref _boarding, 0);
        }

        protected override string ScriptOf(FactionType sailing) => Script;

        public async Task BoardAsync(ClientSession session)
        {
            var character = session.Character;
            if (!Engagements.Allows(session, Undertaking.BoardShip))
            {
                return;
            }

            if (character.Faction is not (FactionType.Angel or FactionType.Demon))
            {
                await character.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.FactionRequired));
                return;
            }

            if (!IsBoarding)
            {
                await character.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.ShipHasNotReturnedYet));
                return;
            }

            if (prices.Find(ServicePriceType.Act4Ship) is not { } fare
                || !await character.CanPayAsync(character.FamilyFare(fare.Gold)))
            {
                return;
            }

            await TakeAboardAsync(session, character.Faction, _openedAt);
        }

        // Passengers who can no longer pay, have lost their side or cannot be taken to Glacernon are put
        // ashore where they boarded.
        protected override async Task SailAsync(ClientSession session, EndStateType? end)
        {
            var character = session.Character;
            if (end != EndStateType.Success || Landing(character.Faction) is not { } landing
                || prices.Find(ServicePriceType.Act4Ship) is not { } fare)
            {
                await MapChange.ChangeMapAsync(session, character.MapId, character.MapX, character.MapY);
                return;
            }

            // Paid and landed under one hold: a disconnect saving in between would keep the fare of a player left ashore.
            var deck = character.MapInstanceId;
            using var packets = await session.PacketLock.AcquireUnlessHeldAsync();
            if (session.IsClosing || !session.PlayerIs(player => player.MapInstanceId == deck))
            {
                return;
            }

            var cost = character.FamilyFare(fare.Gold);
            var paid = false;
            try
            {
                var act4Channel = await channelService.GetChannelHostingAsync(true);
                if (!await character.TrySpendGoldAsync(cost))
                {
                    await MapChange.ChangeMapAsync(session, character.MapId, character.MapX, character.MapY);
                    return;
                }

                paid = true;
                if (await LandAsync(session, act4Channel, landing))
                {
                    return;
                }
            }
            catch (MasterUnavailableException)
            {
            }

            if (paid)
            {
                character.Gold += cost;
                await character.SendGoldAsync();
            }

            await MapChange.ChangeMapAsync(session, character.MapId, character.MapX, character.MapY,
                I18NPackets.Msgi(MessageType.Default, Game18NConstString.SorryThisIsCurrentlyUnavailable));
        }

        private async Task<bool> LandAsync(ClientSession session, ChannelInfo? act4Channel, MapSpotDto landing)
        {
            var (x, y) = LandingCell(landing);
            if (act4Channel != null)
            {
                return await channelService.MoveToMapAsync(session, act4Channel, ItModeType.ShipToAct4, landing.MapId, x, y);
            }

            await MapChange.ChangeMapAsync(session, landing.MapId, x, y);
            return true;
        }

        private MapSpotDto? Landing(FactionType faction) => faction switch
        {
            FactionType.Angel => mapSpots.Find(MapSpotType.Act4ShipLandingAngel),
            FactionType.Demon => mapSpots.Find(MapSpotType.Act4ShipLandingDemon),
            _ => null,
        };
    }
}
