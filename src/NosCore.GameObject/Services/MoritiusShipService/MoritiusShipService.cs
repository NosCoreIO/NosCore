//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//


using NodaTime;
using NosCore.Data.Enumerations.Map;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.GameObject.Services.MapInstanceAccessService;
using NosCore.GameObject.Services.MapSpotService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.GameObject.Services.ShipService;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.MoritiusShipService
{
    // The free ships to Moritius leave as soon as they are boarded, so every passenger has a crossing
    // of their own. Only the Saint Maria's landing cell is known; the Mukrash uses it too.
    public class MoritiusShipService(
        IScriptedInstanceService scriptedInstanceService,
        IMapChangeService mapChangeService,
        IMapInstanceAccessorService mapInstanceAccessorService,
        IRandomProvider random,
        IMapSpotCatalog mapSpots,
        IClock clock)
        : ScriptedShipService<(MoritiusShip Ship, long PassengerId)>(scriptedInstanceService, mapChangeService, mapInstanceAccessorService, random, clock),
            IMoritiusShipService, ISingletonService
    {
        public const string MukrashScript = "moritius-ship-mukrash";
        public const string SaintMariaScript = "moritius-ship-saint-maria";

        private static readonly (short X, short Y, short Width, short Height) DeckArea = (6, 22, 1, 1);

        protected override TimeSpan LandingDelay => TimeSpan.Zero;

        protected override string ScriptOf((MoritiusShip Ship, long PassengerId) sailing) =>
            sailing.Ship == MoritiusShip.Mukrash ? MukrashScript : SaintMariaScript;

        // Also the length of each ship's script.
        public static Duration CrossingTime(MoritiusShip ship) =>
            Duration.FromSeconds(ship == MoritiusShip.Mukrash ? 60 : 90);

        public async Task BoardAsync(ClientSession session, MoritiusShip ship)
        {
            var character = session.Character;
            if (character.MapInstance?.Kind.IsOpenWorld != true || !character.IsAlive)
            {
                return;
            }

            foreach (var sailed in Sailings.Where(s => !IsOpen(s.Value) || s.Key.PassengerId == character.VisualId)
                         .Select(s => s.Key).ToList())
            {
                Sailings.TryRemove(sailed, out _);
            }

            if (await BoardAsync(session, (ship, character.VisualId), null, DeckArea))
            {
                await character.SendPacketAsync(character.GenerateSayi(SayColorType.Yellow,
                    Game18NConstString.TransportToMoritiusShortly, 4, (long)CrossingTime(ship).TotalSeconds));
            }
        }

        protected override Task SailAsync(ClientSession session, EndStateType? end)
        {
            var character = session.Character;
            return end == EndStateType.Success && mapSpots.Find(MapSpotType.MoritiusShipLanding) is { } landing
                ? MapChange.ChangeMapAsync(session, landing.MapId, landing.MapX, landing.MapY)
                : MapChange.ChangeMapAsync(session, character.MapId, character.MapX, character.MapY);
        }
    }
}
