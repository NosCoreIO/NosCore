//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Services.NpcDialogService;

namespace NosCore.GameObject.Services.QuestService;

public sealed class QuestCatalog(List<QuestDto> quests, List<QuestObjectiveDto> objectives, INpcTalkButtonCatalog talkButtons)
    : IQuestCatalog, ISingletonService
{
    private readonly FrozenDictionary<int, QuestDto> _quests =
        quests.GroupBy(q => (int)q.QuestId).ToFrozenDictionary(g => g.Key, g => g.First());

    private readonly FrozenDictionary<int, QuestObjectiveDto[]> _objectives =
        objectives.GroupBy(o => (int)o.QuestId).ToFrozenDictionary(g => g.Key, g => g.OrderBy(o => o.Position).ToArray());

    private readonly ILookup<int, QuestDto> _offeredAfter =
        quests.Where(q => q is { OfferedBy: not null, RequiredQuestId: not null }).ToLookup(q => (int)q.RequiredQuestId.GetValueOrDefault());

    public QuestDto? GetQuest(int questId) => _quests.GetValueOrDefault(questId);

    public IReadOnlyList<QuestObjectiveDto> GetObjectives(int questId) =>
        _objectives.TryGetValue(questId, out var list) ? list : [];

    public IReadOnlyList<QuestDto> GetChoices(int questId) => GetQuest(questId) is { } quest
        ? _offeredAfter[questId].Where(q => q.OfferedBy is { } answer
            && new[] { quest.StartDialogId, quest.EndDialogId }.Any(talk => talk is { } id && talkButtons.DialogOffers(id, answer))).ToList()
        : [];
}
