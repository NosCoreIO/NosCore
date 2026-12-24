//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.EntityFrameworkCore;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.StaticEntities;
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
        List<ScriptDto> scripts, ILogLanguageLocalizer<LogLanguageKey> logLanguage)
    : ICharacterPart
{
    public int Order => 0;

    public async Task LoadAsync(PlayerComponentBundle player)
    {
        var characterId = player.CharacterId;
        var daoQuests = await characterQuestDao.Where(s => s.CharacterId == characterId).ToListAsync();
        var daoQuestIds = daoQuests.Select(q => q.Id).ToHashSet();
        var daoObjectives = await characterQuestObjectiveDao.Where(o => daoQuestIds.Contains(o.CharacterQuestId)).ToListAsync();
        player.Quests = new ConcurrentDictionary<Guid, CharacterQuest>(daoQuests.ToDictionary(x => x.Id, x =>
            {
                var quest = new Quest { QuestObjectives = questCatalog.GetObjectives(x.QuestId).ToList() };
                GameObjectMapper.CopyTo(questCatalog.GetQuest(x.QuestId)
                    ?? throw new InvalidOperationException(logLanguage[LogLanguageKey.QUEST_NOT_FOUND, x.QuestId]), quest);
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
            open.Slot = scripts.HandOut(open.QuestId) && slotted.All(q => q.Slot != CharacterQuest.StorySlot)
                ? CharacterQuest.StorySlot
                : CharacterQuest.FreeSlot(slotted, open.Quest.IsSecondary);
            slotted.Add(open);
        }
    }

    public async Task SaveAsync(PlayerComponentBundle player)
    {
        var characterId = player.CharacterId;
        var quests = player.Quests;
        var questsToDelete = (await characterQuestDao.Where(i => i.CharacterId == characterId).ToListAsync())
            .Where(i => !quests.ContainsKey(i.Id)).Select(s => s.Id).ToList();
        await characterQuestDao.TryDeleteAsync(questsToDelete).OrFailAsync("CharacterQuest delete");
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
        var existingObjectives = await characterQuestObjectiveDao.Where(o => liveQuestIds.Contains(o.CharacterQuestId)).ToListAsync();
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
