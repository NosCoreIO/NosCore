//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//


using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.NpcExchangeService;
using NosCore.Packets.ClientPackets.Npcs;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Messaging.Handlers.Nrun
{
    // An NPC dialog choice that hands over an item for materials, as recorded for its runner.
    public sealed class NpcExchangeHandler(INpcExchangeService npcExchangeService, List<NpcExchangeDto> exchanges) : INrunEventHandler
    {
        public bool Handles(NrunRunnerType runner) => exchanges.Any(e => e.Runner == runner);

        public bool ServesFromData => true;

        public NrunOrigin Origin => NrunOrigin.DialogLine;

        public Task HandleAsync(ClientSession session, IAliveEntity? target, NrunPacket packet) =>
            target is NpcComponentBundle npc ? npcExchangeService.ExchangeAsync(session, npc, packet.Runner) : Task.CompletedTask;
    }
}
