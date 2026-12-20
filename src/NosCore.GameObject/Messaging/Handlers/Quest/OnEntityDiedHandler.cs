//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Diagnostics.CodeAnalysis;
using System;
using System.Threading.Tasks;
using Arch.Core;
using JetBrains.Annotations;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.QuestService;
using NosCore.Shared.Enumerations;
using Microsoft.Extensions.Logging;
using NosCore.Data.Enumerations.I18N;
using NosCore.Shared.I18N;
using NosCore.Core.Observability;
using System.Collections.Generic;
using System.Linq;

namespace NosCore.GameObject.Messaging.Handlers.Quest
{
    // Bumps kill-count quests (Hunt / NumberOfKill) for each character that contributed damage to the
    // dead NPC and for their party members on its map, whether they hit it or not. It runs after the
    // rewards and the quest drops for the kill.
    [UsedImplicitly]
    [GameEventOrder(2)]
    public sealed class OnEntityDiedHandler(IQuestService questService, ILogger<OnEntityDiedHandler> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage)
    {
        [UsedImplicitly]
        public async Task Handle(EntityDiedEvent evt)
        {
            if (evt.Victim is not INonPlayableEntity npc || npc.NpcMonster is null)
            {
                return;
            }

            var mob = npc.NpcMonster;
            var counted = new HashSet<long>();
            // Process contributors independently so one failure doesn't abort the rest.
            foreach (var character in Credited(evt))
            {
                if (!counted.Add(character.CharacterId))
                {
                    continue;
                }

                try
                {
                    await questService.OnMonsterKilledAsync(character, mob);
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, logLanguage[LogLanguageKey.KILL_QUEST_PROGRESS_FAILED], character.VisualId);
                    NosCoreMetrics.RecordFailure(FailureBoundary.GameEvent);
                }
            }
        }

        private static IEnumerable<PlayerComponentBundle> Credited(EntityDiedEvent evt) =>
            evt.Attackers().SelectMany(character => character.PartyOn(character.World));
    }
}
