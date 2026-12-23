//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Services.NpcDialogService;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Services.QuestService.Handlers;

// The quest ends on the n_run 200 button naming it. One that no dialog names has nothing left to do
// and ends as soon as it is taken, unless its FirstData names an NPC to talk to.
[UsedImplicitly]
public sealed class NpcButtonQuestHandler(INpcTalkButtonCatalog buttons) : IQuestTypeHandler
{
    public QuestType QuestType => QuestType.UnKnow;

    public bool CompletesWhenTaken(Quest quest) =>
        quest.QuestObjectives.Count == 0
        && !buttons.AnyDialogOffers(NrunRunnerType.GetXQuestFromDialog2Quest, quest.QuestId);

    public Task<bool> OnNpcTalkedAsync(PlayerComponentBundle character, NpcMonsterDto npc, CharacterQuest quest) =>
        Task.FromResult(NpcObjectiveProgress.Advance(quest, npc.NpcMonsterVNum, _ => 1)
            && NpcObjectiveProgress.AllReached(quest, _ => 1));

    public Task<bool> OnQuestDialogAnsweredAsync(PlayerComponentBundle character, NpcMonsterDto npc, CharacterQuest quest) =>
        Task.FromResult(true);
}
