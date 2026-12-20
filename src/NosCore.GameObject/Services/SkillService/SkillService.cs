using NosCore.GameObject.Services.ExperienceService;
using NosCore.Dao;
using NosCore.GameObject.Mapping;
using NosCore.GameObject.Ecs;
using NosCore.Algorithm.ExperienceService;
using NosCore.Algorithm.HeroExperienceService;
using NosCore.Algorithm.SpExperienceService;
using NosCore.Algorithm.JobExperienceService;
using NosCore.Algorithm.SkillPointService;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.Packets.Enumerations;
using NosCore.Networking;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Shared.Enumerations;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.SkillService
{
    public class SkillService(IDao<CharacterSkillDto, Guid> characterSkillDao, List<SkillDto> skills, ISkillCatalog skillCatalog,
        IVitalityService vitalityService, IBattleStatsProvider battleStatsProvider,
        ILevelService levelService, ISkillPointService skillPointService, ISkillCastService skillCastService) : ISkillService
    {
        public async Task LoadSkill(PlayerComponentBundle character)
        {
            // Characters who changed class before the deletion below existed are still carrying
            // the old rows. Clearing them at login, and not only at the next class change, means
            // those characters heal themselves instead of staying broken for ever.
            await ForgetUnlearnableSkillsAsync(character);

            var rows = characterSkillDao.Where(x => x.CharacterId == character.VisualId) ?? Enumerable.Empty<CharacterSkillDto>();
            character.Skills.Clear();
            foreach (var row in rows)
            {
                var characterSkill = new CharacterSkill
                {
                    Skill = skillCatalog.GetSkill(row.SkillVNum) ?? throw new InvalidOperationException()
                };
                GameObjectMapper.CopyTo(row, characterSkill);
                character.Skills.AddOrUpdate(characterSkill.SkillVNum, characterSkill,
                    (key, oldValue) => characterSkill);
            }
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
            await SendSkillListAsync(character, useSpecialist: true);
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
            }
        }

        private static Task SendSkillListAsync(PlayerComponentBundle character, bool useSpecialist)
            => character.SendPacketAsync(character.GenerateSki(useSpecialist));

        /// <summary>The skills this class can hold.</summary>
        private IEnumerable<SkillDto> Learnable(PlayerComponentBundle character) =>
            character.Class == CharacterClassType.Adventurer
                ? skills.Where(s => s.IsAdventurerSkill)
                : skills.Where(s => s.Class == (byte)character.Class);

        /// <summary>
        /// A class change was only half done. The change empties the in-memory list and learns the
        /// new class's skills, but nothing ever deleted the rows behind the old ones - so the next
        /// login loaded both sets back.
        ///
        /// That is not a cosmetic leftover. Cast ids are numbered per class and start at zero, so
        /// an Archer who used to be an Adventurer ended up knowing two skills answering to cast 0:
        /// Swing (melee) and Archery (ranged). Which one the resolver returned came down to
        /// dictionary order.
        ///
        /// The visible symptom was a basic attack computed off the <b>wrong weapon</b>: Swing is a
        /// melee skill, a melee skill selects the secondary-weapon profile on an Archer, and the
        /// bow in the main hand counted for nothing.
        ///
        /// The job level is part of the question and not only the class: a class change puts the
        /// job level back to 1, so a row for a skill of the <i>destination</i> class that needs
        /// job 20 is just as unusable as one belonging to the class left behind.
        /// </summary>
        public async Task ForgetUnlearnableSkillsAsync(PlayerComponentBundle character)
        {
            var keep = Learnable(character)
                .Where(skill => skill.LevelMinimum <= character.JobLevel)
                .Select(skill => skill.SkillVNum)
                .ToHashSet();
            var characterId = character.VisualId;

            var classless = skills.Where(s => s.IsPassive() || s.IsTattoo()).Select(s => s.SkillVNum).ToHashSet();
            foreach (var stale in characterSkillDao.Where(x => x.CharacterId == characterId)?
                         .Where(x => !keep.Contains(x.SkillVNum) && !classless.Contains(x.SkillVNum)).ToList() ?? [])
            {
                await characterSkillDao.TryDeleteAsync(stale.Id).OrThrowAsync();
                character.Skills.TryRemove(stale.SkillVNum, out _);
            }
        }

        public async Task<bool> LearnClassSkillsAsync(PlayerComponentBundle character, bool announce = false)
        {
            var classByte = (byte)character.Class;
            var learned = false;
            foreach (var skill in Learnable(character).Where(s => s.LevelMinimum <= character.JobLevel))
            {
                if (character.Skills.ContainsKey(skill.SkillVNum))
                {
                    continue;
                }

                // The row's existing database id is reused when there is one. With a fresh Guid
                // every time, each call inserted one more row for the same skill: in memory it did
                // not show, because the dictionary is keyed by skill number and collapses them,
                // but the rows piled up behind it.
                var characterId = character.VisualId;
                var skillVNum = skill.SkillVNum;
                var existing = await characterSkillDao
                    .FirstOrDefaultAsync(x => x.CharacterId == characterId && x.SkillVNum == skillVNum)
                    ;

                var entry = new CharacterSkill
                {
                    Id = existing?.Id ?? Guid.NewGuid(),
                    CharacterId = characterId,
                    SkillVNum = skillVNum,
                    Skill = skill,
                };
                if (character.Skills.TryAdd(skill.SkillVNum, entry))
                {
                    if (await characterSkillDao.TryInsertOrUpdateAsync(GameObjectMapper.ToCharacterSkillDto(entry)) == null)
                    {
                        character.Skills.TryRemove(skill.SkillVNum, out _);
                        throw new DaoWriteFailedException();
                    }

                    learned = true;
                }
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

        public async Task LearnTattooAsync(PlayerComponentBundle character, SkillDto tattoo)
        {
            var entry = new CharacterSkill
            {
                Id = Guid.NewGuid(),
                CharacterId = character.VisualId,
                SkillVNum = tattoo.SkillVNum,
                Skill = tattoo,
            };
            await characterSkillDao.TryInsertOrUpdateAsync(GameObjectMapper.ToCharacterSkillDto(entry)).OrThrowAsync();
            character.Skills[tattoo.SkillVNum] = entry;
        }

        public async Task SetTattooLevelAsync(CharacterSkill tattoo, byte level)
        {
            var row = GameObjectMapper.ToCharacterSkillDto(tattoo);
            row.Level = level;
            await characterSkillDao.TryInsertOrUpdateAsync(row).OrThrowAsync();
            tattoo.Level = level;
        }

        public async Task RemoveTattooAsync(PlayerComponentBundle character, CharacterSkill tattoo)
        {
            await characterSkillDao.TryDeleteAsync(tattoo.Id).OrThrowAsync();
            character.Skills.TryRemove(tattoo.SkillVNum, out _);
        }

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

            // A skill learnt since the last save has no row yet, which the DAO reports like a failure.
            _ = await characterSkillDao.TryDeleteAsync(known.Id);
            character.Skills.TryRemove(skillVNum, out _);

            await SendSkillListAsync(character, useSpecialist: character.UseSp);
            await character.SendPacketsAsync(character.GenerateQuicklist());
            await character.SendPacketAsync(levelService.GenerateLev(character));
        }

        private Game18NConstString? DeletionRefusal(PlayerComponentBundle character, SkillDto skill)
        {
            var (primary, secondary) = character.BasicSkills();
            if (skill.SkillVNum == primary || skill.SkillVNum == secondary)
            {
                return Game18NConstString.SkillCanNotBeDelleted;
            }

            if (character.Skills.Values.Any(s => s.Skill.IsUpgrade() && s.Skill.UpgradeSkill == skill.SkillVNum))
            {
                return Game18NConstString.CannotDeleteIfLinkedToSkill;
            }

            return skillCastService.IsAnySkillCoolingDown(character) ? Game18NConstString.SkillResetToDelete : null;
        }

        public async Task<bool> LearnFromBookAsync(PlayerComponentBundle character, short skillVNum)
        {
            var skill = skillCatalog.GetSkill(skillVNum);
            if (skill == null || !skill.IsPassive())
            {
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

            if (!await StoreAsync(character, skill))
            {
                return SkillPurchase.Refused;
            }

            if (replaced != null)
            {
                _ = await characterSkillDao.TryDeleteAsync(replaced.Id);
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
                    await vitalityService.RefreshAndNotifyAsync(player);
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
            if (character.Skills.ContainsKey(skillVNum) || skillCatalog.GetSkill(skillVNum) is not { } skill
                || !await StoreAsync(character, skill))
            {
                return false;
            }

            if (skill.IsPassive())
            {
                await vitalityService.RefreshAndNotifyAsync(character);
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
        private async Task<bool> StoreAsync(PlayerComponentBundle character, SkillDto skill)
        {
            var entry = new CharacterSkill
            {
                Id = Guid.NewGuid(),
                CharacterId = character.VisualId,
                SkillVNum = skill.SkillVNum,
                Skill = skill,
            };
            if (await characterSkillDao.TryInsertOrUpdateAsync(GameObjectMapper.ToCharacterSkillDto(entry)) == null)
            {
                return false;
            }

            if (skill.IsPassive())
            {
                foreach (var weaker in character.Skills.Values
                             .Where(s => s.Skill.IsPassive() && s.Skill.CastId == skill.CastId).ToList())
                {
                    // A skill learnt since the last save has no row yet, which the DAO reports like a failure.
                    _ = await characterSkillDao.TryDeleteAsync(weaker.Id);
                    character.Skills.TryRemove(weaker.SkillVNum, out _);
                }
            }

            character.Skills[skill.SkillVNum] = entry;
            return true;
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

                if (skill.MinimumLevelIsChampionLevel ? character.HeroLevel < level : character.Level < level)
                {
                    return skill.MinimumLevelIsChampionLevel
                        ? Game18NConstString.HerolevelTooLowToLearnSkill
                        : Game18NConstString.YouCanNotLearnThat;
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
