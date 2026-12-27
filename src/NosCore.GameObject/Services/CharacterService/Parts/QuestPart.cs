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
        // Nothing asks how far a finished quest got, and most of a year-old character's quests are finished.
        var openIds = daoQuests.Where(q => q.CompletedOn == null).Select(q => q.Id).ToList();
        var daoObjectives = (await characterQuestObjectiveDao.Where(o => openIds.Contains(o.CharacterQuestId)).ToListAsync())
            .ToLookup(o => o.CharacterQuestId);
        player.Quests = new ConcurrentDictionary<Guid, CharacterQuest>(daoQuests.ToDictionary(x => x.Id, x =>
            {
                var quest = new Quest { QuestObjectives = questCatalog.GetObjectives(x.QuestId).ToList() };
                GameObjectMapper.CopyTo(questCatalog.GetQuest(x.QuestId)
                    ?? throw new InvalidOperationException(logLanguage[LogLanguageKey.QUEST_NOT_FOUND, x.QuestId]), quest);
                var charquest = new CharacterQuest { Quest = quest };
                GameObjectMapper.CopyTo(x, charquest);
                foreach (var progress in daoObjectives[charquest.Id])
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
        var stored = await characterQuestDao.Where(i => i.CharacterId == characterId).ToDictionaryAsync(i => i.Id);
        await characterQuestDao.TryDeleteAsync(stored.Keys.Where(id => !quests.ContainsKey(id)).ToList()).OrFailAsync("CharacterQuest delete");
        var live = quests.Values.ToList();
        await characterQuestDao.TryInsertOrUpdateAsync(live.Where(q => !stored.TryGetValue(q.Id, out var row) || !IsSame(q, row)).ToList())
            .OrFailAsync("CharacterQuest upsert");

        // What is stored of a quest that was already finished stays as it is: it was not read when the character was loaded.
        var open = live.Where(q => stored.GetValueOrDefault(q.Id)?.CompletedOn == null || q.CompletedOn == null).ToList();
        var openIds = open.Select(q => q.Id).ToList();
        var storedObjectives = (await characterQuestObjectiveDao.Where(o => openIds.Contains(o.CharacterQuestId)).ToListAsync())
            .ToDictionary(o => (o.CharacterQuestId, o.QuestObjectiveId), o => o.Id);
        var liveObjectives = open.SelectMany(q =>
            q.ObjectiveProgress.Keys.Union(q.RolledAmounts.Keys).Select(objectiveId => new CharacterQuestObjectiveDto
            {
                Id = storedObjectives.TryGetValue((q.Id, objectiveId), out var id) ? id : Guid.NewGuid(),
                CharacterQuestId = q.Id,
                QuestObjectiveId = objectiveId,
                Count = q.ObjectiveProgress.GetValueOrDefault(objectiveId),
                RolledAmount = q.RolledAmounts.TryGetValue(objectiveId, out var rolled) ? rolled : null
            })).ToList();
        await characterQuestObjectiveDao.TryDeleteAsync(storedObjectives.Values.Except(liveObjectives.Select(o => o.Id)).ToList())
            .OrFailAsync("CharacterQuestObjective delete");
        await characterQuestObjectiveDao.TryInsertOrUpdateAsync(liveObjectives).OrFailAsync("CharacterQuestObjective upsert");
    }

    private static bool IsSame(CharacterQuestDto live, CharacterQuestDto stored) =>
        (live.QuestId, live.CompletedOn, live.ObjectivesCompletedOn) == (stored.QuestId, stored.CompletedOn, stored.ObjectivesCompletedOn);
}
