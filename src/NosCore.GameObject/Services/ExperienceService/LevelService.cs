//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using NosCore.Algorithm.ExperienceService;
using NosCore.Algorithm.HeroExperienceService;
using NosCore.Algorithm.JobExperienceService;
using NosCore.Algorithm.SkillPointService;
using NosCore.Algorithm.SpExperienceService;
using NosCore.Data.Enumerations;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Player;

namespace NosCore.GameObject.Services.ExperienceService
{
    public sealed class LevelService(IExperienceService experienceService, IJobExperienceService jobExperienceService,
        IHeroExperienceService heroExperienceService, ISpExperienceService spExperienceService,
        ISkillPointService skillPointService)
        : ILevelService
    {
        // Packet traces show 1 in the hero experience bar's size until the first hero level.
        private const long NoHeroXpLoad = 1;

        public LevPacket GenerateLev(PlayerComponentBundle player)
        {
            // While transformed the job slots carry the worn specialist card's level instead.
            var sp = player.UseSp
                ? player.Inventory.LoadBySlotAndType(EquipmentType.Sp, NoscorePocketType.Wear)?.ItemInstance as SpecialistInstance
                : null;
            return new LevPacket
            {
                Level = player.Level,
                LevelXp = player.LevelXp,
                JobLevel = sp?.SpLevel ?? player.JobLevel,
                JobLevelXp = sp == null ? player.JobLevelXp : sp.Xp ?? 0,
                XpLoad = experienceService.GetExperience(player.Level),
                JobXpLoad = sp == null
                    ? jobExperienceService.GetJobExperience(player.Class, player.JobLevel)
                    : spExperienceService.GetSpExperience(sp.SpLevel, isSecondarySp: false),
                Reputation = player.Reputation,
                SkillCp = player.RemainingSkillPoints(skillPointService),
                HeroXp = player.HeroLevelXp,
                HeroLevel = player.HeroLevel,
                HeroXpLoad = player.HeroLevel == 0 ? NoHeroXpLoad : heroExperienceService.GetHeroExperience(player.HeroLevel)
            };
        }
    }
}
