//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using System.Threading.Tasks;
using JetBrains.Annotations;
using Microsoft.Extensions.Logging;
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.GroupService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.MapItemGenerationService;
using NosCore.GameObject.Services.QuestService;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.Networking;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.Shared.I18N;

namespace NosCore.GameObject.Messaging.Handlers.Quest
{
    // Each attacker still collecting a quest item, and each member of their party on the map, rolls for one. It
    // belongs to the party as its other loot does, and falls after the kill's own loot.
    [UsedImplicitly]
    [GameEventOrder(1)]
    public sealed class QuestDropHandler(IQuestDropService questDropService, IScriptedInstanceService scriptedInstanceService,
        IItemGenerationService itemGenerationService, IMapItemGenerationService mapItemGenerationService,
        IGroupLootService groupLootService,
        ILogger<QuestDropHandler> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage)
    {
        [UsedImplicitly]
        public async Task Handle(EntityDiedEvent evt)
        {
            var victim = evt.Victim;
            if (victim is not INonPlayableEntity { NpcMonster: { } mob } || victim is MateComponentBundle || victim.IsSummoned()
                || victim.MapInstance is not { } mapInstance || evt.HitSnapshot.Values.Sum() <= 0)
            {
                return;
            }

            var timeSpaceId = scriptedInstanceService.GetRun(mapInstance.MapInstanceId) is { Host: TimeSpaceRunHost host }
                ? host.Entrance.Definition?.Id
                : null;
            var collectors = evt.Attackers()
                .SelectMany(attacker => attacker.PartyOn(mapInstance.EcsWorld).Prepend(attacker))
                .DistinctBy(player => player.CharacterId)
                .ToList();
            foreach (var (vNum, collector) in questDropService.RollDrops(collectors, mob, mapInstance.DropRate, timeSpaceId))
            {
                try
                {
                    var dropped = mapItemGenerationService.Create(mapInstance, itemGenerationService.Create(vNum, 1),
                        victim.PositionX, victim.PositionY, collector.CharacterId,
                        groupLootService.LootsAsParty(collector), forQuest: true);
                    await mapInstance.SendPacketAsync(dropped.GenerateDrop());
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, logLanguage[LogLanguageKey.DROP_SPAWN_FAILED], vNum, mob.NpcMonsterVNum);
                }
            }
        }
    }
}
