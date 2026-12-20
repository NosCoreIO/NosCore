//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Mapping;
using NosCore.GameObject.Services.QuestService;
using NosCore.Shared.I18N;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.CharacterService.Parts;

public class QuestPart(IDao<CharacterQuestDto, Guid> characterQuestDao,
        IDao<CharacterQuestObjectiveDto, Guid> characterQuestObjectiveDao, IQuestCatalog questCatalog,
        ILogLanguageLocalizer<LogLanguageKey> logLanguage)
    : ICharacterPart
{
    public int Order => 0;

    public Task LoadAsync(PlayerComponentBundle player)
    {
        var characterId = player.CharacterId;
        var daoQuests = (characterQuestDao
            .Where(s => s.CharacterId == characterId) ?? new List<CharacterQuestDto>()).ToList();
        var daoQuestIds = daoQuests.Select(q => q.Id).ToHashSet();
        var daoObjectives = characterQuestObjectiveDao
            .Where(o => daoQuestIds.Contains(o.CharacterQuestId))?.ToList()
            ?? new List<CharacterQuestObjectiveDto>();
        player.Quests = new ConcurrentDictionary<Guid, CharacterQuest>(daoQuests.ToDictionary(x => x.Id, x =>
            {
                var quest = new Quest { QuestObjectives = questCatalog.GetObjectives(x.QuestId).ToList() };
                GameObjectMapper.CopyTo(questCatalog.GetQuest(x.QuestId)
                    ?? throw new InvalidOperationException(logLanguage[LogLanguageKey.QUEST_NOT_FOUND]), quest);
                var charquest = new CharacterQuest { Quest = quest };
                GameObjectMapper.CopyTo(x, charquest);
                foreach (var progress in daoObjectives.Where(o => o.CharacterQuestId == charquest.Id))
                {
                    charquest.ObjectiveProgress[progress.QuestObjectiveId] = progress.Count;
                    if (progress.RolledAmount is { } rolled)
                    {
                        charquest.RolledAmounts[progress.QuestObjectiveId] = rolled;
                    }
                }
                return charquest;
            }));
        var slotted = new List<CharacterQuest>();
        foreach (var open in player.Quests.Values.Where(q => q.CompletedOn == null).OrderBy(q => q.QuestId))
        {
            open.Slot = CharacterQuest.FreeSlot(slotted, open.Quest.IsSecondary);
            slotted.Add(open);
        }

        return Task.CompletedTask;
    }

    public async Task SaveAsync(PlayerComponentBundle player)
    {
        var characterId = player.CharacterId;
        var quests = player.Quests;
        var questsToDelete = (characterQuestDao
                .Where(i => i.CharacterId == characterId) ?? [])
            .Where(i => quests.Values.All(o => o.QuestId != i.QuestId)).ToList();
        await characterQuestDao.TryDeleteAsync(questsToDelete.Select(s => s.Id)).OrFailAsync("CharacterQuest delete");
        await characterQuestDao.TryInsertOrUpdateAsync(quests.Values).OrFailAsync("CharacterQuest upsert");

        var liveObjectives = quests.Values.SelectMany(q =>
            q.ObjectiveProgress.Keys.Union(q.RolledAmounts.Keys).Select(objectiveId => new CharacterQuestObjectiveDto
            {
                Id = Guid.NewGuid(),
                CharacterQuestId = q.Id,
                QuestObjectiveId = objectiveId,
                Count = q.ObjectiveProgress.GetValueOrDefault(objectiveId),
                RolledAmount = q.RolledAmounts.TryGetValue(objectiveId, out var rolled) ? rolled : null
            })).ToList();
        var liveQuestIds = quests.Values.Select(q => q.Id).ToHashSet();
        var existingObjectives = characterQuestObjectiveDao
            .Where(o => liveQuestIds.Contains(o.CharacterQuestId))?.ToList() ?? new List<CharacterQuestObjectiveDto>();
        var liveObjectiveKeys = liveObjectives
            .Select(o => (o.CharacterQuestId, o.QuestObjectiveId)).ToHashSet();
        var objectivesToDelete = existingObjectives
            .Where(o => !liveObjectiveKeys.Contains((o.CharacterQuestId, o.QuestObjectiveId)))
            .Select(o => o.Id).ToList();
        foreach (var live in liveObjectives)
        {
            var match = existingObjectives.FirstOrDefault(o =>
                o.CharacterQuestId == live.CharacterQuestId && o.QuestObjectiveId == live.QuestObjectiveId);
            if (match != null)
            {
                live.Id = match.Id;
            }
        }
        await characterQuestObjectiveDao.TryDeleteAsync(objectivesToDelete).OrFailAsync("CharacterQuestObjective delete");
        await characterQuestObjectiveDao.TryInsertOrUpdateAsync(liveObjectives).OrFailAsync("CharacterQuestObjective upsert");
    }
}
