//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using System.Threading.Tasks;
using NosCore.Algorithm.ExperienceService;
using NosCore.Algorithm.HeroExperienceService;
using NosCore.Algorithm.JobExperienceService;
using NosCore.Algorithm.SkillPointService;
using NosCore.Algorithm.SpExperienceService;
using NosCore.Core.I18N;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.GroupService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Services.ExperienceService
{
    public sealed class LevelService(IExperienceService experienceService, IJobExperienceService jobExperienceService,
        IHeroExperienceService heroExperienceService, ISpExperienceService spExperienceService,
        ISkillPointService skillPointService, ISessionRegistry sessionRegistry, IVitalityService vitalityService)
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

        public async Task SetLevelAsync(PlayerComponentBundle player, byte level)
        {
            player.Level = Math.Min(level, experienceService.MaxLevel);
            player.LevelXp = 0;
            vitalityService.Refresh(player);
            player.Hp = player.MaxHp;
            player.Mp = player.MaxMp;

            await player.SendPacketAsync(player.GenerateStat());
            await player.SendPacketAsync(player.GenerateStatInfo());
            await player.SendPacketAsync(GenerateLev(player));

            var visualId = player.VisualId;
            var inPacket = player.GenerateIn();
            var eff6 = player.GenerateEff(6);
            var eff198 = player.GenerateEff(198);

            var mapInstance = player.MapInstance;
            var mapSessions = sessionRegistry.GetCharacters(s => s.MapInstance == mapInstance).ToList();
            await Task.WhenAll(mapSessions.Select(async s =>
            {
                if (s.VisualId != visualId)
                {
                    await s.SendPacketAsync(inPacket);
                }
                await s.SendPacketAsync(eff6);
                await s.SendPacketAsync(eff198);
            }));

            var group = player.Group;
            if (group != null)
            {
                foreach (var member in group.Keys)
                {
                    if (member.Item1 != VisualType.Player)
                    {
                        continue;
                    }

                    if (sessionRegistry.TryGetCharacter(s => s.VisualId == member.Item2, out var groupMember))
                    {
                        await groupMember.SendPacketAsync(groupMember.GeneratePinit());
                    }
                }
                await player.SendPacketAsync(player.GeneratePinit());
            }

            await player.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.LevelIncreased));
        }

        public async Task SetJobLevelAsync(PlayerComponentBundle player, byte jobLevel)
        {
            var maxJobLevel = player.Class == CharacterClassType.Adventurer
                ? PlayerComponentBundle.AdventurerMaxJobLevel
                : jobExperienceService.MaxLevel;
            player.JobLevel = Math.Min(jobLevel, maxJobLevel);
            player.JobLevelXp = 0;
            await player.SendPacketAsync(GenerateLev(player));
            await player.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.JobLevelIncreased));
        }

        public async Task SetHeroLevelAsync(PlayerComponentBundle player, byte level)
        {
            player.HeroLevel = Math.Min(level, heroExperienceService.MaxLevel);
            player.HeroLevelXp = 0;
            await player.SendPacketAsync(player.GenerateStat());
            await player.SendPacketAsync(player.GenerateStatInfo());
            await player.SendPacketAsync(GenerateLev(player));
            await player.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.HeroLevelIncreased));
        }
    }
}
