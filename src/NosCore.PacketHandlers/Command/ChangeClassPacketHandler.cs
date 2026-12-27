//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//
using NosCore.Core.I18N;
using NosCore.Data.CommandPackets;
using NosCore.Data.Enumerations;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.CharacterService;
using NosCore.GameObject.Services.RemoteCharacterService;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Command
{
    public class ChangeClassPacketHandler(IRemoteCharacterService remoteCharacterService, IGameLanguageLocalizer gameLanguageLocalizer, IClassChangeService classChangeService)
        : SelfOrRemoteStatHandler<ChangeClassPacket>(remoteCharacterService, gameLanguageLocalizer, UpdateStatActionType.UpdateClass)
    {
        protected override long Value(ChangeClassPacket packet) => (byte)packet.ClassType;

        protected override Task ApplyToSelfAsync(ChangeClassPacket packet, ClientSession session) =>
            classChangeService.ChangeClassAsync(session, packet.ClassType);
    }
}
