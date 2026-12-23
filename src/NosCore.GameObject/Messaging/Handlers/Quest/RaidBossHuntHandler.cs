//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.QuestService;

namespace NosCore.GameObject.Messaging.Handlers.Quest
{
    // Winning a raid counts its boss for the hunt quests of every member still inside, whether they hit it or not.
    [UsedImplicitly]
    public sealed class RaidBossHuntHandler(IQuestService questService, INpcMonsterCatalog npcMonsters)
    {
        [UsedImplicitly]
        public async Task Handle(RaidMemberWonEvent evt)
        {
            if (evt.Raid.Definition?.BossVNum is { } bossVNum && npcMonsters.GetNpcMonster(bossVNum) is { } boss)
            {
                await questService.OnMonsterKilledAsync(evt.Character, boss);
            }
        }
    }
}
