//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Algorithm.ExperienceService;
using NosCore.Algorithm.HeroExperienceService;
using NosCore.Algorithm.JobExperienceService;
using NosCore.Algorithm.SkillPointService;
using NosCore.Algorithm.SpExperienceService;
using NosCore.Core.I18N;
using NosCore.Data.CommandPackets;
using NosCore.Data.Enumerations;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.RemoteCharacterService;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Command
{
    public class SetLevelCommandPacketHandler(IRemoteCharacterService remoteCharacterService,
        IExperienceService experienceService, IJobExperienceService jobExperienceService, IHeroExperienceService heroExperienceService, ISpExperienceService spExperienceService, ISkillPointService skillPointService,
        ISessionRegistry sessionRegistry, IGameLanguageLocalizer gameLanguageLocalizer)
        : SelfOrRemoteStatHandler<SetLevelCommandPacket>(remoteCharacterService, UpdateStatActionType.UpdateLevel)
    {
        protected override long Value(SetLevelCommandPacket packet) => packet.Level;

        protected override Task ApplyToSelfAsync(SetLevelCommandPacket packet, ClientSession session) =>
            session.Character.SetLevelAsync(packet.Level, experienceService, jobExperienceService, heroExperienceService,
                spExperienceService, skillPointService, sessionRegistry, gameLanguageLocalizer);
    }
}
