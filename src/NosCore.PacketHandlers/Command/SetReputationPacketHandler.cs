//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Core.I18N;
using NosCore.Data.CommandPackets;
using NosCore.Data.Enumerations;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.RemoteCharacterService;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Command
{
    public class SetReputationPacketHandler(IRemoteCharacterService remoteCharacterService, IGameLanguageLocalizer gameLanguageLocalizer)
        : SelfOrRemoteStatHandler<SetReputationPacket>(remoteCharacterService, gameLanguageLocalizer, UpdateStatActionType.UpdateReputation)
    {
        protected override long Value(SetReputationPacket packet) => packet.Reputation;

        protected override Task ApplyToSelfAsync(SetReputationPacket packet, ClientSession session) =>
            session.Character.SetReputationAsync(packet.Reputation);
    }
}
