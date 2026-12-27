using Microsoft.EntityFrameworkCore;
using NosCore.GameObject.Services.ExperienceService;
using NosCore.GameObject.Mapping;
using NosCore.GameObject.Ecs;
using NosCore.Algorithm.SkillPointService;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.SkillService
{
    public class SkillService(IDao<CharacterSkillDto, Guid> characterSkillDao, List<SkillDto> skills, ISkillCatalog skillCatalog,
        IBattleStatsProvider battleStatsProvider,
        ILevelService levelService, ISkillPointService skillPointService, ISkillCastService skillCastService) : ISkillService
    {
        public async Task LoadSkill(PlayerComponentBundle character)
        {
            var rows = await characterSkillDao.Where(x => x.CharacterId == character.VisualId).ToListAsync();
            character.Skills.Clear();
            foreach (var row in rows)
            {
                if (skillCatalog.GetSkill(row.SkillVNum) is not { } skill)
                {
                    continue;
                }

                var characterSkill = new CharacterSkill { Skill = skill };
                GameObjectMapper.CopyTo(row, characterSkill);
                character.Skills.AddOrUpdate(characterSkill.SkillVNum, characterSkill,
                    (key, oldValue) => characterSkill);
            }

            ForgetUnlearnableSkills(character);
        }

        public async Task<bool> SaveAsync(PlayerComponentBundle character)
        {
            var characterId = character.CharacterId;
            var held = character.Skills.Values.Where(s => !s.Skill.IsSpecialist()).Select(GameObjectMapper.ToCharacterSkillDto).ToList();
            var heldIds = held.Select(s => s.Id).ToHashSet();
            var forgotten = (await characterSkillDao.Where(s => s.CharacterId == characterId).ToListAsync())
                .Select(s => s.Id).Where(id => !heldIds.Contains(id)).ToList();
            return (forgotten.Count == 0 || await characterSkillDao.TryDeleteAsync(forgotten) != null)
                && (held.Count == 0 || await characterSkillDao.TryInsertOrUpdateAsync(held));
        }

        public async Task LoadSpecialistSkillsAsync(PlayerComponentBundle character, short morph, byte spLevel)
        {
            RemoveSpecialistSkills(character);

            foreach (var skill in skills.Where(s => s.IsSpecialist()
                                                    && s.UpgradeType == morph
                                                    && s.LevelMinimum <= spLevel))
            {
                character.Skills.AddOrUpdate(skill.SkillVNum,
                    new CharacterSkill
                    {
                        SkillVNum = skill.SkillVNum,
                        CharacterId = character.VisualId,
                        Skill = skill
                    },
                    (_, existing) => existing);
            }

            await SendSkillListAsync(character, useSpecialist: true);
            await character.SendPacketsAsync(character.GenerateQuicklist());
        }

        public async Task<bool> LearnSpecialistSkillsAsync(PlayerComponentBundle character, short morph, byte spLevel)
        {
            var learned = false;
            foreach (var skill in skills.Where(s => s.IsSpecialist()
                                                    && s.UpgradeType == morph
                                                    && s.LevelMinimum <= spLevel))
            {
                learned |= character.Skills.TryAdd(skill.SkillVNum, new CharacterSkill
                {
                    SkillVNum = skill.SkillVNum,
                    CharacterId = character.VisualId,
                    Skill = skill
                });
            }

            if (!learned)
            {
                return false;
            }

            await character.SendPacketAsync(character.GenerateSayi(SayColorType.Yellow, Game18NConstString.SkillLearned));
            await character.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.SkillLearned));
            var skillList = character.GenerateSki(useSpecialist: true);
            skillList.KeepsQuickbarPage = true;
            await character.SendPacketAsync(skillList);
            await character.SendPacketsAsync(character.GenerateQuicklist());
            return true;
        }

        public async Task UnloadSpecialistSkillsAsync(PlayerComponentBundle character)
        {
            RemoveSpecialistSkills(character);
            await SendSkillListAsync(character, useSpecialist: false);
            await character.SendPacketsAsync(character.GenerateQuicklist());
        }

        private static void RemoveSpecialistSkills(PlayerComponentBundle character)
        {
            foreach (var entry in character.Skills
                         .Where(s => s.Value.Skill?.IsSpecialist() == true)
                         .ToList())
            {
                character.Skills.TryRemove(entry.Key, out _);
                // A class skill can share the cast id, and its own timer keeps running.
                var castId = entry.Value.Skill.CastId;
                if (entry.Value.LastUse is { } used
                    && !character.Skills.Values.Any(s => s.Skill?.CastId == castId && s.LastUse > used))
                {
                    character.PendingResets.Remove(castId);
                }
            }
        }

        private static Task SendSkillListAsync(PlayerComponentBundle character, bool useSpecialist)
            => character.SendPacketAsync(character.GenerateSki(useSpecialist));

        /// <summary>The skills this class can hold.</summary>
        private IEnumerable<SkillDto> Learnable(PlayerComponentBundle character) =>
            character.Class == CharacterClassType.Adventurer
                ? skills.Where(s => s.IsAdventurerSkill || s is { Class: (byte)CharacterClassType.Adventurer, UpgradeSkill: not 0 } && s.IsUpgrade())
                : skills.Where(s => s.Class == (byte)character.Class);

        // Cast ids are numbered per class, so a skill of another class left behind would answer to the same cast.
        // The opening story gives an adventurer skills ahead of their job level.
        private void ForgetUnlearnableSkills(PlayerComponentBundle character)
        {
            var keep = Learnable(character)
                .Where(skill => skill.IsAdventurerSkill || skill.LevelMinimum <= character.JobLevel)
                .Select(skill => skill.SkillVNum)
                .ToHashSet();
            foreach (var stale in character.Skills.Values
                         .Where(s => !keep.Contains(s.SkillVNum) && !s.Skill.IsPassive() && !s.Skill.IsTattoo()).ToList())
            {
                character.Skills.TryRemove(stale.SkillVNum, out _);
            }
        }

        public async Task<bool> LearnAdventurerSkillsAsync(PlayerComponentBundle character, bool announce = false)
        {
            if (character.Class != CharacterClassType.Adventurer)
            {
                return false;
            }

            var learned = false;
            // The other upgrades are bought from a teacher.
            foreach (var skill in skills.Where(s => s.IsAdventurerSkill && s.LevelMinimum <= character.JobLevel))
            {
                learned |= character.Skills.TryAdd(skill.SkillVNum, NewSkill(character, skill));
            }

            if (!learned)
            {
                return false;
            }

            if (announce)
            {
                await character.SendPacketAsync(character.GenerateSayi(SayColorType.Yellow, Game18NConstString.SkillLearned));
                await character.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.SkillLearned));
            }

            await SendSkillListAsync(character, useSpecialist: false);
            if (announce)
            {
                await character.SendPacketsAsync(character.GenerateQuicklist());
            }

            return true;
        }

        public Task<SkillPurchase> BuyAsync(PlayerComponentBundle character, SkillDto skill, bool replace = false) =>
            TeachAsync(character, skill, skill.Price, fromShop: true, replace);

        public void LearnTattoo(PlayerComponentBundle character, SkillDto tattoo, byte level = 0) =>
            character.Skills[tattoo.SkillVNum] = NewSkill(character, tattoo, level);

        private static CharacterSkill NewSkill(PlayerComponentBundle character, SkillDto skill, byte level = 0) => new()
        {
            Id = Guid.NewGuid(),
            CharacterId = character.CharacterId,
            SkillVNum = skill.SkillVNum,
            Skill = skill,
            Level = level,
        };

        public async Task DeleteAsync(PlayerComponentBundle character, short skillVNum)
        {
            if (!character.Skills.TryGetValue(skillVNum, out var known) || known.Skill is not { } skill
                || skill.IsPassive() || skill.IsTattoo() || skill.IsSpecialist()
                || !Learnable(character).Any(s => s.SkillVNum == skillVNum))
            {
                return;
            }

            var refusal = DeletionRefusal(character, skill);
            if (refusal != null)
            {
                await character.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, refusal.Value));
                return;
            }

            character.Skills.TryRemove(skillVNum, out _);

            await SendSkillListAsync(character, useSpecialist: character.UseSp);
            await character.SendPacketsAsync(character.GenerateQuicklist());
            await character.SendPacketAsync(levelService.GenerateLev(character));
        }

        private Game18NConstString? DeletionRefusal(PlayerComponentBundle character, SkillDto skill)
        {
            if (skill.IsBasicAttackOf(character.Class))
            {
                return Game18NConstString.SkillCanNotBeDelleted;
            }

            if (character.Skills.Values.Any(s => s.Skill.IsUpgrade() && s.Skill.UpgradeSkill == skill.SkillVNum))
            {
                return Game18NConstString.CannotDeleteIfLinkedToSkill;
            }

            return skillCastService.IsAnySkillCoolingDown(character) ? Game18NConstString.SkillResetToDelete : null;
        }

        public async Task<bool> LearnFromBookAsync(PlayerComponentBundle character, short skillVNum, byte bookLevel)
        {
            var skill = skillCatalog.GetSkill(skillVNum);
            if (skill == null || !skill.IsPassive())
            {
                return false;
            }

            // A few books ask for more than the skill they teach.
            if (!character.Skills.ContainsKey(skillVNum) && !MeetsPassiveLevel(character, skill, bookLevel))
            {
                await character.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, PassiveLevelRefusal(skill)));
                return false;
            }

            return await TeachAsync(character, skill, 0, fromShop: false, replace: false) == SkillPurchase.Learned;
        }

        private async Task<SkillPurchase> TeachAsync(PlayerComponentBundle character, SkillDto skill, int price, bool fromShop,
            bool replace)
        {
            var replaced = SameKindUpgrade(character, skill);
            var refusal = LearningRefusal(character, skill, price, fromShop, replaced);
            if (refusal != null)
            {
                await character.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, refusal.Value));
                return SkillPurchase.Refused;
            }

            if (replaced != null && !replace)
            {
                return SkillPurchase.AsksToReplace;
            }

            Learn(character, skill);
            if (replaced != null)
            {
                character.Skills.TryRemove(replaced.SkillVNum, out _);
            }

            await character.SpendGoldAsync(price);

            await SendSkillListAsync(character, useSpecialist: character.UseSp);
            if (fromShop)
            {
                await character.SendPacketsAsync(character.GenerateQuicklist());
                await character.SendPacketAsync(character.GenerateIcon(0, skill.SkillVNum));
            }

            if (character is Ecs.PlayerComponentBundle player)
            {
                if (skill.IsPassive())
                {
                    await player.SendPacketAsync(player.GenerateSc(battleStatsProvider));
                }
                else
                {
                    await player.SendPacketAsync(levelService.GenerateLev(player));
                }
            }

            if (fromShop)
            {
                await character.SendPacketAsync(character.GenerateSayi(SayColorType.Yellow, Game18NConstString.SkillLearned));
            }
            else
            {
                await character.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.SkillLearned));
            }

            return SkillPurchase.Learned;
        }

        public async Task<bool> GrantAsync(PlayerComponentBundle character, short skillVNum)
        {
            if (character.Skills.ContainsKey(skillVNum) || skillCatalog.GetSkill(skillVNum) is not { } skill)
            {
                return false;
            }

            Learn(character, skill);

            if (skill.IsPassive())
            {
                await character.SendPacketAsync(character.GenerateSc(battleStatsProvider));
            }

            return true;
        }

        public async Task SendSkillBarAsync(PlayerComponentBundle character)
        {
            await SendSkillListAsync(character, useSpecialist: character.UseSp);
            await character.SendPacketsAsync(character.GenerateQuicklist());
        }

        // A learnt passive replaces the weaker ones of its kind.
        private static void Learn(PlayerComponentBundle character, SkillDto skill)
        {
            if (skill.IsPassive())
            {
                foreach (var weaker in character.Skills.Values
                             .Where(s => s.Skill.IsPassive() && s.Skill.CastId == skill.CastId).ToList())
                {
                    character.Skills.TryRemove(weaker.SkillVNum, out _);
                }
            }

            character.Skills[skill.SkillVNum] = NewSkill(character, skill);
        }

        // An upgrade's kind is its base skill and its upgrade type; a character holds one of each.
        private static CharacterSkill? SameKindUpgrade(PlayerComponentBundle character, SkillDto skill) =>
            skill.IsUpgrade() && skill.UpgradeSkill != 0
                ? character.Skills.Values.FirstOrDefault(s => s.SkillVNum != skill.SkillVNum && s.Skill.IsUpgrade()
                    && s.Skill.UpgradeSkill == skill.UpgradeSkill && s.Skill.UpgradeType == skill.UpgradeType)
                : null;

        private Game18NConstString? LearningRefusal(PlayerComponentBundle character, SkillDto skill, int price, bool fromShop,
            CharacterSkill? replaced)
        {
            if (fromShop && skillCastService.IsCasting(character))
            {
                return Game18NConstString.CanNotLearnSkillWhileCasting;
            }

            if (fromShop && skillCastService.IsAnySkillCoolingDown(character))
            {
                return Game18NConstString.CanNotLearnSkillOnCooldown;
            }

            if (character.Skills.ContainsKey(skill.SkillVNum))
            {
                return Game18NConstString.YouAlreadyKnowThisSkill;
            }

            if (skill.IsPassive())
            {
                var level = PassiveLevel(skill, character.Class);
                if (level == 0)
                {
                    return Game18NConstString.YouCanNotLearnThat;
                }

                if (!MeetsPassiveLevel(character, skill, level))
                {
                    return PassiveLevelRefusal(skill);
                }

                if (character.Skills.Values.Any(s => s.Skill.IsPassive() && s.Skill.CastId == skill.CastId
                                                     && PassiveLevel(s.Skill, character.Class) > level))
                {
                    return Game18NConstString.YouAlreadyKnowABetterSkill;
                }
            }
            else
            {
                if (!Learnable(character).Any(s => s.SkillVNum == skill.SkillVNum)
                    || character.JobLevel < skill.LevelMinimum)
                {
                    return Game18NConstString.YouCanNotLearnThat;
                }

                if (skill.IsUpgrade() && !character.Skills.ContainsKey(skill.UpgradeSkill))
                {
                    return Game18NConstString.YouNeedBaseSkill;
                }
            }

            if (character.Gold < price)
            {
                return Game18NConstString.NotEnoughGold;
            }

            return !skill.IsPassive()
                   && skill.CpCost > character.RemainingSkillPoints(skillPointService) + (replaced?.Skill.CpCost ?? 0)
                ? Game18NConstString.NotEnoughCp
                : null;
        }

        private static bool MeetsPassiveLevel(PlayerComponentBundle character, SkillDto skill, byte level) =>
            (skill.MinimumLevelIsChampionLevel ? character.HeroLevel : character.Level) >= level;

        private static Game18NConstString PassiveLevelRefusal(SkillDto skill) => skill.MinimumLevelIsChampionLevel
            ? Game18NConstString.HerolevelTooLowToLearnSkill
            : Game18NConstString.YouCanNotLearnThat;

        // A passive open to every class only fills the Adventurer column.
        private static byte PassiveLevel(SkillDto skill, CharacterClassType characterClass)
        {
            if (skill is { MinimumSwordmanLevel: 0, MinimumArcherLevel: 0, MinimumMagicianLevel: 0 })
            {
                return skill.MinimumAdventurerLevel;
            }

            return characterClass switch
            {
                CharacterClassType.Swordsman => skill.MinimumSwordmanLevel,
                CharacterClassType.Archer => skill.MinimumArcherLevel,
                CharacterClassType.Mage => skill.MinimumMagicianLevel,
                _ => skill.MinimumAdventurerLevel,
            };
        }
    }
}
