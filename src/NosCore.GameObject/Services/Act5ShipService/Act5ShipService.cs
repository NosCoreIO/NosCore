//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.Data.Enumerations.Map;
using NosCore.GameObject.Infastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.GameObject.Services.MapInstanceAccessService;
using NosCore.GameObject.Services.MapSpotService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.GameObject.Services.ShipService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.Act5ShipService
{
    // The free ship to the Mortaz Desert takes passengers for the two minutes before it sails and
    // refuses them otherwise. Passengers wait on board until it sails; what happens aboard is the
    // act5-ship script.
    // The two-minute window and the five-minute period are the simplest values that fit; neither is
    // pinned yet.
    public class Act5ShipService(
        IScriptedInstanceService scriptedInstanceService,
        IMapChangeService mapChangeService,
        IMapInstanceAccessorService mapInstanceAccessorService,
        IRandomProvider random,
        IMapSpotCatalog mapSpots,
        IClock clock)
        : ScriptedShipService<Instant>(Script, scriptedInstanceService, mapChangeService, mapInstanceAccessorService, random, clock),
            IAct5ShipService, ISingletonService
    {
        public const string Script = "act5-ship";

        public static readonly Duration SailsEvery = Duration.FromMinutes(5);

        // Also the length of the act5-ship script.
        public static readonly Duration BoardingOpensFor = Duration.FromMinutes(2);

        private static readonly (short X, short Y, short Width, short Height) DeckArea = (22, 34, 3, 1);

        private const short LandingSize = 3;

        public async Task BoardAsync(ClientSession session)
        {
            var character = session.Character;
            if (character.MapInstance?.MapInstanceType != MapInstanceType.BaseMapInstance || !character.IsAlive)
            {
                return;
            }

            var departure = NextDeparture();
            var left = departure - Clock.GetCurrentInstant();
            if (left > BoardingOpensFor)
            {
                await character.SendPacketAsync(new MsgiPacket
                {
                    Type = MessageType.Default,
                    Message = Game18NConstString.ShipHasNotReturnedYet
                });
                return;
            }

            foreach (var sailed in Sailings.Where(s => s.Value.EndState != null).Select(s => s.Key).ToList())
            {
                Sailings.TryRemove(sailed, out _);
            }

            if (!await BoardAsync(session, departure, departure - BoardingOpensFor, DeckArea))
            {
                return;
            }

            // Only the boarder is told the whole minutes left.
            var minutes = (long)left.TotalMinutes;
            if (minutes > 0)
            {
                await character.SendPacketAsync(new MsgiPacket
                {
                    Type = MessageType.Default,
                    Message = Game18NConstString.ShipLeaveInMinutes,
                    ArgumentType = 4,
                    Game18NArguments = { minutes }
                });
            }
        }

        private Instant NextDeparture()
        {
            var now = Clock.GetCurrentInstant();
            var period = SailsEvery.BclCompatibleTicks;
            var ticks = now.ToUnixTimeTicks();
            return Instant.FromUnixTimeTicks((ticks / period + 1) * period);
        }

        protected override async Task SailAsync(ClientSession session, EndStateType? end)
        {
            var character = session.Character;
            if (end != EndStateType.Success || mapSpots.Find(MapSpotType.Act5ShipLanding) is not { } landing)
            {
                await MapChange.ChangeMapAsync(session, character.MapId, character.MapX, character.MapY);
                return;
            }

            var (x, y) = MapInstances.GetBaseMapById(landing.MapId) is { } harbour
                ? FreeSpot(harbour, (landing.MapX, landing.MapY, LandingSize, LandingSize))
                : (landing.MapX, landing.MapY);
            await MapChange.ChangeMapAsync(session, landing.MapId, x, y);
        }

    }
}
