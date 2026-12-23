//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//


using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.MoritiusShipService;
using NosCore.Packets.ClientPackets.Npcs;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Messaging.Handlers.Nrun
{
    [UsedImplicitly]
    public sealed class TravelToMoritiusHandler(IMoritiusShipService moritiusShipService) : INrunEventHandler
    {
        private const short SaintMariaMap = 2650;

        public short? Option => SaintMariaMap;

        public bool Handles(NrunRunnerType runner) => runner == NrunRunnerType.TravelToMap;

        public NrunOrigin Origin => NrunOrigin.DialogLine;

        public Task HandleAsync(ClientSession session, IAliveEntity? target, NrunPacket packet) =>
            moritiusShipService.BoardAsync(session, MoritiusShip.SaintMaria);
    }
}
