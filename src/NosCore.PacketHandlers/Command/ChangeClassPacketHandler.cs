//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Options;
using NosCore.Algorithm.ExperienceService;
using NosCore.Algorithm.HeroExperienceService;
using NosCore.Algorithm.JobExperienceService;
using NosCore.Algorithm.SkillPointService;
using NosCore.Algorithm.SpExperienceService;
using NosCore.Core.Configuration;
using NosCore.Data.CommandPackets;
using NosCore.Data.Enumerations;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.RemoteCharacterService;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Command
{
    public class ChangeClassPacketHandler(IRemoteCharacterService remoteCharacterService,
        IOptions<WorldConfiguration> worldConfiguration, IExperienceService experienceService, IJobExperienceService jobExperienceService, IHeroExperienceService heroExperienceService, ISpExperienceService spExperienceService, ISkillPointService skillPointService,
        IItemGenerationService itemProvider, NosCore.GameObject.Services.SkillService.ISkillService skillService)
        : SelfOrRemoteStatHandler<ChangeClassPacket>(remoteCharacterService, UpdateStatActionType.UpdateClass)
    {
        protected override long Value(ChangeClassPacket packet) => (byte)packet.ClassType;

        protected override Task ApplyToSelfAsync(ChangeClassPacket packet, ClientSession session) =>
            session.ChangeClassAsync(packet.ClassType, worldConfiguration, experienceService, jobExperienceService, heroExperienceService,
                spExperienceService, skillPointService, itemProvider, skillService);
    }
}
