//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using System.Threading.Tasks;
using NosCore.Algorithm.ExperienceService;
using NosCore.Algorithm.FairyExperienceService;
using NosCore.Algorithm.HeroExperienceService;
using NosCore.Algorithm.JobExperienceService;
using NosCore.Algorithm.LevelRequirementService;
using NosCore.Algorithm.SpExperienceService;
using NosCore.Data.Enumerations;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.PlayerRefreshService;
using NosCore.GameObject.Services.SkillService;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Services.ExperienceService
{
    // Cascades level / job / hero / SP / fairy XP when a player gains experience, emits the
    // level-up packet sequence:
    //   levelup <cid> / msgi 510 / eff 6 / eff 198 / (msgi 514 / eff 8) / what PlayerRefreshService shows
    // msgi is the i18n variant the current client expects; `msg` predates the i18n redesign.
    // Overflow XP carries across level boundaries so big grants (quest rewards, GM edicts)
    // telescope cleanly through multiple levels in one call.
    public sealed class ExperienceProgressionService(
        IExperienceService experienceService,
        IJobExperienceService jobExperienceService,
        IHeroExperienceService heroExperienceService,
        ILevelRequirementService levelRequirementService,
        ISpExperienceService spExperienceService,
        IFairyExperienceService fairyExperienceService,
        ISkillService skillService,
        BattleService.IVitalityService vitalityService,
        FamilyService.IFamilyContributionService familyContributionService,
        IPlayerRefreshService playerRefresh) : IExperienceProgressionService
    {
        private const byte ItemNameArgument = 2;

        public async Task AddExperienceAsync(PlayerComponentBundle player,
            long levelXpDelta, long jobXpDelta, long heroXpDelta,
            long spXpDelta, int fairyXpDelta)
        {
            var previousLevel = player.Level;
            var previousHeroLevel = player.HeroLevel;
            var leveledUp = false;
            var jobLeveledUp = false;
            var heroLeveledUp = false;
            var spLeveledUp = false;

            if (levelXpDelta > 0)
            {
                player.LevelXp += levelXpDelta;
                while (player.Level < experienceService.MaxLevel)
                {
                    var threshold = experienceService.GetExperience(player.Level);
                    if (threshold <= 0 || player.LevelXp < threshold)
                    {
                        break;
                    }
                    player.LevelXp -= threshold;
                    player.Level = (byte)(player.Level + 1);
                    leveledUp = true;
                }
                if (player.Level >= experienceService.MaxLevel)
                {
                    player.LevelXp = 0;
                }
            }

            if (jobXpDelta > 0)
            {
                var jobCap = jobExperienceService.GetMaxLevel(player.Class);
                player.JobLevelXp += jobXpDelta;
                while (player.JobLevel < jobCap)
                {
                    var threshold = jobExperienceService.GetJobExperience(player.Class, player.JobLevel);
                    if (threshold <= 0 || player.JobLevelXp < threshold)
                    {
                        break;
                    }
                    player.JobLevelXp -= threshold;
                    player.JobLevel = (byte)(player.JobLevel + 1);
                    jobLeveledUp = true;
                }
                if (player.JobLevel >= jobCap)
                {
                    player.JobLevelXp = 0;
                }
            }

            if (heroXpDelta > 0 && player.HeroLevel > 0)
            {
                player.HeroLevelXp += heroXpDelta;
                while (player.HeroLevel < heroExperienceService.MaxLevel)
                {
                    var threshold = heroExperienceService.GetHeroExperience(player.HeroLevel);
                    if (threshold <= 0 || player.HeroLevelXp < threshold)
                    {
                        break;
                    }
                    player.HeroLevelXp -= threshold;
                    player.HeroLevel = (byte)(player.HeroLevel + 1);
                    heroLeveledUp = true;
                }
                if (player.HeroLevel >= heroExperienceService.MaxLevel)
                {
                    player.HeroLevelXp = 0;
                }
            }

            SpecialistInstance? spInstance = null;
            if (spXpDelta > 0 && player.UseSp)
            {
                spInstance = player.Inventory
                    .LoadBySlotAndType(EquipmentType.Sp, NoscorePocketType.Wear)
                    ?.ItemInstance as SpecialistInstance;
                if (spInstance != null && spInstance.SpLevel < spExperienceService.MaxLevel)
                {
                    spInstance.Xp = (spInstance.Xp ?? 0) + spXpDelta;
                    while (spInstance.SpLevel < spExperienceService.MaxLevel)
                    {
                        var threshold = spExperienceService.GetSpExperience(spInstance.SpLevel, isSecondarySp: false);
                        if (threshold <= 0 || (spInstance.Xp ?? 0) < threshold)
                        {
                            break;
                        }
                        spInstance.Xp -= threshold;
                        spInstance.SpLevel = (byte)(spInstance.SpLevel + 1);
                        spLeveledUp = true;
                    }
                    if (spInstance.SpLevel >= spExperienceService.MaxLevel)
                    {
                        spInstance.Xp = 0;
                    }
                }
            }

            WearableInstance? fairy = null;
            var fairyLeveledUp = false;
            var fairyMaxed = false;
            if (fairyXpDelta > 0)
            {
                fairy = player.Inventory
                    .LoadBySlotAndType(EquipmentType.Fairy, NoscorePocketType.Wear)
                    ?.ItemInstance as WearableInstance;
                var baseRate = fairy?.Item?.ElementRate ?? 0;
                var maxRate = fairy?.Item?.MaxElementRate ?? 0;
                if (fairy != null && (fairy.ElementRate ?? 0) + baseRate < maxRate)
                {
                    fairy.Xp = (fairy.Xp ?? 0) + fairyXpDelta;
                    while ((fairy.ElementRate ?? 0) + baseRate < maxRate)
                    {
                        var threshold = fairyExperienceService.GetFairyExperience(
                            (byte)((fairy.ElementRate ?? 0) + baseRate));
                        if (threshold <= 0 || (fairy.Xp ?? 0) < threshold)
                        {
                            break;
                        }
                        fairy.Xp -= threshold;
                        fairy.ElementRate = (short)((fairy.ElementRate ?? 0) + 1);
                        fairyLeveledUp = true;
                    }
                    if ((fairy.ElementRate ?? 0) + baseRate >= maxRate)
                    {
                        fairy.Xp = 0;
                        fairyMaxed = true;
                    }
                }
            }

            var shownToEveryone = leveledUp || heroLeveledUp;
            var characterLeveledUp = shownToEveryone || jobLeveledUp || spLeveledUp;

            if (!characterLeveledUp && !fairyLeveledUp)
            {
                await playerRefresh.ShowAsync(player, PlayerChange.Experience);
                return;
            }

            var mapInstance = player.MapInstance;

            if (characterLeveledUp)
            {
                vitalityService.Refresh(player);

                // Any level-up, of the character, its specialist, job or hero level, heals fully.
                player.Hp = player.MaxHp;
                player.Mp = player.MaxMp;

                // The job and specialist kinds are not known to be shown to others.
                var levelUp = new LevelUpPacket { CharacterId = player.CharacterId };
                if (shownToEveryone)
                {
                    await mapInstance.SendPacketAsync(levelUp);
                }
                else
                {
                    await player.SendPacketAsync(levelUp);
                }

                if (leveledUp)
                {
                    await player.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.LevelIncreased));
                }

                if (heroLeveledUp)
                {
                    await player.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.HeroLevelIncreased));
                }

                if (shownToEveryone)
                {
                    await mapInstance.SendPacketAsync(player.GenerateEff(6));
                    await mapInstance.SendPacketAsync(player.GenerateEff(198));
                }

                if (leveledUp && player.Family is { } family)
                {
                    await familyContributionService.CharacterLevelledUpAsync(family.FamilyId, player.CharacterId, player.Name, previousLevel, player.Level,
                        player.HasFamilyExperienceBooster);
                }

                if (heroLeveledUp && player.Family is { } championFamily)
                {
                    await familyContributionService.ChampionLevelledUpAsync(championFamily.FamilyId, player.Name, previousHeroLevel, player.HeroLevel);
                }

                if (jobLeveledUp)
                {
                    if (player.Class == CharacterClassType.Adventurer && levelRequirementService.CanChangeClass(player.Level, player.JobLevel))
                    {
                        await player.SendPacketAsync(player.GenerateSayi(SayColorType.Yellow, Game18NConstString.LevelForClassChangeReached));
                        await player.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.LevelForClassChangeReached));
                        await player.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.MaxJobLevelReached));
                    }
                    else
                    {
                        await player.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.JobLevelIncreased));
                    }
                    await mapInstance.SendPacketAsync(player.GenerateEff(8));
                    await skillService.LearnAdventurerSkillsAsync(player, announce: true);
                }

                if (spLeveledUp)
                {
                    await player.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.SpecialistLevelIncreased));
                    await mapInstance.SendPacketAsync(player.GenerateEff(8));
                    await mapInstance.SendPacketAsync(player.GenerateEff(198));
                    if (spInstance != null)
                    {
                        await skillService.LearnSpecialistSkillsAsync(player, spInstance.Item.Morph, spInstance.SpLevel);
                    }
                }
            }

            if (fairyLeveledUp && fairy != null)
            {
                // Fairy level-up is cosmetic: no stat refresh, level-up or full heal.
                await player.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, fairyMaxed ? Game18NConstString.ReachedMaxLeve : Game18NConstString.HasLevelledUp,
                    ItemNameArgument, (int)fairy.ItemVNum));
                await player.SendPacketAsync(player.GeneratePairy());
            }

            // Last, so that nothing the party or the family does can keep the level-up's own steps from running.
            await playerRefresh.ShowAsync(player, PlayerChange.Experience
                | (leveledUp ? PlayerChange.Level : PlayerChange.None)
                | (jobLeveledUp ? PlayerChange.JobLevel : PlayerChange.None)
                | (heroLeveledUp ? PlayerChange.ChampionLevel : PlayerChange.None)
                | (spLeveledUp ? PlayerChange.SpecialistLevel : PlayerChange.None));
        }

        public async Task SetLevelAsync(PlayerComponentBundle player, byte level)
        {
            player.Level = Math.Min(level, experienceService.MaxLevel);
            player.LevelXp = 0;
            vitalityService.Refresh(player);
            player.Hp = player.MaxHp;
            player.Mp = player.MaxMp;

            await player.MapInstance.SendPacketAsync(player.GenerateEff(6));
            await player.MapInstance.SendPacketAsync(player.GenerateEff(198));
            await player.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.LevelIncreased));
            await playerRefresh.ShowAsync(player, PlayerChange.Level);
        }

        public async Task SetJobLevelAsync(PlayerComponentBundle player, byte jobLevel)
        {
            player.JobLevel = Math.Min(jobLevel, jobExperienceService.GetMaxLevel(player.Class));
            player.JobLevelXp = 0;
            await player.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.JobLevelIncreased));
            await skillService.LearnAdventurerSkillsAsync(player, announce: true);
            await playerRefresh.ShowAsync(player, PlayerChange.JobLevel);
        }

        public async Task SetHeroLevelAsync(PlayerComponentBundle player, byte level)
        {
            player.HeroLevel = Math.Min(level, heroExperienceService.MaxLevel);
            player.HeroLevelXp = 0;
            await player.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.HeroLevelIncreased));
            await playerRefresh.ShowAsync(player, PlayerChange.ChampionLevel);
        }
    }
}
