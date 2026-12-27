//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//
using NosCore.Core.I18N;
using NosCore.Data.CommandPackets;
using NosCore.Data.Enumerations;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.ExperienceService;
using NosCore.GameObject.Services.RemoteCharacterService;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Command
{
    public class SetHeroLevelCommandPacketHandler(IRemoteCharacterService remoteCharacterService, IGameLanguageLocalizer gameLanguageLocalizer, IExperienceProgressionService progression)
        : SelfOrRemoteStatHandler<SetHeroLevelCommandPacket>(remoteCharacterService, gameLanguageLocalizer, UpdateStatActionType.UpdateHeroLevel)
    {
        protected override long Value(SetHeroLevelCommandPacket packet) => packet.Level;

        protected override Task ApplyToSelfAsync(SetHeroLevelCommandPacket packet, ClientSession session) =>
            progression.SetHeroLevelAsync(session.Character, packet.Level);
    }
}
