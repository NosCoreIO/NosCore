//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using NosCore.Algorithm.ExperienceService;
using NosCore.Algorithm.FairyExperienceService;
using NosCore.Algorithm.HeroExperienceService;
using NosCore.Algorithm.JobExperienceService;
using NosCore.Algorithm.SpExperienceService;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.GroupService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.SkillService;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Services.ExperienceService
{
    // Cascades level / job / hero / SP / fairy XP when a player gains experience, emits the
    // level-up packet sequence:
    //   levelup <cid> / stat / msgi 510 / eff 6 / eff 198 / (msgi 514 / eff 8) / lev
    // msgi is the i18n variant the current client expects; `msg` predates the i18n redesign.
    // Overflow XP carries across level boundaries so big grants (quest rewards, GM edicts)
    // telescope cleanly through multiple levels in one call.
    public sealed class ExperienceProgressionService(
        IExperienceService experienceService,
        IJobExperienceService jobExperienceService,
        IHeroExperienceService heroExperienceService, ILevelService levelService,
        ISpExperienceService spExperienceService,
        IFairyExperienceService fairyExperienceService,
        ISkillService skillService,
        BattleService.IVitalityService vitalityService,
        BattleService.IBattleStatsProvider battleStatsProvider,
        FamilyService.IFamilyContributionService familyContributionService,
        BattleService.ILowLevelBuffService lowLevelBuffService,
        IPubSubHub pubSubHub,
        ISessionRegistry sessionRegistry) : IExperienceProgressionService
    {
        private const byte MaxLevel = 99;
        private const byte MaxJobLevel = 80;
        private const byte MaxHeroLevel = 60;
        private const byte MaxSpLevel = 99;
        private const byte ItemNameArgument = 2;
        private const byte HeroicStartLevel = 88;

        public async Task AddExperienceAsync(PlayerComponentBundle player,
            long levelXpDelta, long jobXpDelta, long heroXpDelta,
            long spXpDelta, int fairyXpDelta)
        {
            var previousLevel = player.Level;
            var leveledUp = false;
            var jobLeveledUp = false;
            var heroLeveledUp = false;
            var spLeveledUp = false;

            if (levelXpDelta > 0)
            {
                player.LevelXp += levelXpDelta;
                while (player.Level < MaxLevel)
                {
                    var threshold = experienceService.GetExperience(player.Level);
                    if (threshold <= 0 || player.LevelXp < threshold)
                    {
                        break;
                    }
                    player.LevelXp -= threshold;
                    player.Level = (byte)(player.Level + 1);
                    leveledUp = true;
                    // Crossing level 88 unlocks hero XP.
                    if (player.Level == HeroicStartLevel && player.HeroLevel == 0)
                    {
                        player.HeroLevel = 1;
                        player.HeroLevelXp = 0;
                    }
                }
                if (player.Level >= MaxLevel)
                {
                    player.LevelXp = 0;
                }
            }

            if (jobXpDelta > 0)
            {
                // Adventurer caps at job level 20 until class-change.
                var jobCap = player.Class == CharacterClassType.Adventurer ? PlayerComponentBundle.AdventurerMaxJobLevel : MaxJobLevel;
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
                while (player.HeroLevel < MaxHeroLevel)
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
                if (player.HeroLevel >= MaxHeroLevel)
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
                if (spInstance != null && spInstance.SpLevel < MaxSpLevel)
                {
                    spInstance.Xp = (spInstance.Xp ?? 0) + spXpDelta;
                    while (spInstance.SpLevel < MaxSpLevel)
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
                    if (spInstance.SpLevel >= MaxSpLevel)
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

            var characterLeveledUp = leveledUp || jobLeveledUp || heroLeveledUp || spLeveledUp;

            if (!characterLeveledUp && !fairyLeveledUp)
            {
                await player.SendPacketAsync(levelService.GenerateLev(player));
                return;
            }

            var mapInstance = player.MapInstance;

            if (characterLeveledUp)
            {
                vitalityService.Refresh(player);

                // Any level-up, of the character, its specialist, job or hero level, heals fully.
                player.Hp = player.MaxHp;
                player.Mp = player.MaxMp;

                // Everyone on the map sees a character level up; the other level kinds are not known to be shown.
                var levelUp = new LevelUpPacket { CharacterId = player.CharacterId };
                if (leveledUp)
                {
                    await mapInstance.SendPacketAsync(levelUp);
                }
                else
                {
                    await player.SendPacketAsync(levelUp);
                }

                await player.SendPacketAsync(player.GenerateStat());
                await player.SendPacketAsync(player.GenerateStatInfo());
                await player.SendPacketAsync(player.GenerateSc(battleStatsProvider));

                if (leveledUp)
                {
                    await player.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.LevelIncreased));
                    await mapInstance.SendPacketAsync(player.GenerateEff(6));
                    await mapInstance.SendPacketAsync(player.GenerateEff(198));
                    await lowLevelBuffService.RefreshAsync(player);
                    await RefreshGroupPanelsAsync(player);
                    if (player.Family is { } family)
                    {
                        await familyContributionService.CharacterLevelledUpAsync(family.FamilyId, player.CharacterId, player.Name, previousLevel, player.Level,
                            player.HasFamilyExperienceBooster);
                    }
                }

                if (jobLeveledUp)
                {
                    if (player.Class == CharacterClassType.Adventurer && player.HasClassChangeLevels)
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
                    await skillService.LearnClassSkillsAsync(player, announce: true);
                }

                if (heroLeveledUp)
                {
                    await player.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.HeroLevelIncreased));
                }

                if ((leveledUp || heroLeveledUp) && player.Family is { } memberFamily)
                {
                    await pubSubHub.SendMessageAsync(new FamilyMemberLevelData
                    {
                        FamilyId = memberFamily.FamilyId,
                        CharacterId = player.CharacterId,
                        Level = player.Level,
                        HeroLevel = player.HeroLevel
                    });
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
                await player.SendPacketAsync(player.GeneratePairy(fairy));
            }

            await player.SendPacketAsync(levelService.GenerateLev(player));
        }

        // The group panel lists each member's level, so every member is sent the panel again.
        private async Task RefreshGroupPanelsAsync(PlayerComponentBundle player)
        {
            if (player.Group is not { Count: > 1 } group)
            {
                return;
            }

            foreach (var memberId in group.Keys.Where(k => k.Item1 == VisualType.Player).Select(k => k.Item2).ToList())
            {
                if (sessionRegistry.TryGetCharacter(s => s.VisualId == memberId, out var member))
                {
                    await member.SendPacketAsync(member.GeneratePinit());
                }
            }
        }
    }
}
