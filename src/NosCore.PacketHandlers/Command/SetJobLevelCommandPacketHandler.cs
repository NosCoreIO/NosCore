//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//
using NosCore.Data.CommandPackets;
using NosCore.Data.Enumerations;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.ExperienceService;
using NosCore.GameObject.Services.RemoteCharacterService;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Command
{
    public class SetJobLevelCommandPacketHandler(IRemoteCharacterService remoteCharacterService, IExperienceProgressionService progression)
        : SelfOrRemoteStatHandler<SetJobLevelCommandPacket>(remoteCharacterService, UpdateStatActionType.UpdateJobLevel)
    {
        protected override long Value(SetJobLevelCommandPacket packet) => packet.Level;

        protected override Task ApplyToSelfAsync(SetJobLevelCommandPacket packet, ClientSession session) =>
            progression.SetJobLevelAsync(session.Character, packet.Level);
    }
}
