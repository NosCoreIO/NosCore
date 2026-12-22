//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Packets.ClientPackets.Npcs;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Messaging.Handlers.Nrun;

public interface INrunEventHandler
{
    bool Handles(NrunRunnerType runner);

    // The one option of the runner this handler answers; null when it answers them all.
    short? Option => null;

    // Serves every runner game data lists for it, and gives way to a handler written for the runner.
    bool ServesFromData => false;

    NrunOrigin Origin { get; }

    Task HandleAsync(ClientSession session, IAliveEntity? target, NrunPacket packet);
}
