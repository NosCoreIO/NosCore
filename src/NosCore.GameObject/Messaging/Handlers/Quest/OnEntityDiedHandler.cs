//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Networking.ClientSession;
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
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.GroupService;
using NosCore.GameObject.Services.QuestService;
using NosCore.Shared.Enumerations;
using Microsoft.Extensions.Logging;
using NosCore.Data.Enumerations.I18N;
using NosCore.Shared.I18N;
using NosCore.Core.Observability;
using System.Collections.Generic;
using System.Linq;
using NosCore.Data.Enumerations.Group;
using NosCore.Data.StaticEntities;

namespace NosCore.GameObject.Messaging.Handlers.Quest
{
    // Bumps kill-count quests (Hunt / NumberOfKill) for whoever landed the last blow, themselves or through
    // a pet, and for every member of their party, whether they hit it or not and wherever they stand. When no
    // player's side landed it, every player who hit the dead NPC is credited.
    // A raid team does not share its kills, except the boss's: it counts for every member when the raid is won.
    // It runs after the rewards and the quest drops for the kill. Traces show a member on another map
    // credited for about half of the party's kills there, for a reason they do not show; every such kill
    // counts here.
    [UsedImplicitly]
    [GameEventOrder(2)]
    public sealed class OnEntityDiedHandler(IQuestService questService, IGameEventDispatcher gameEvents,
        ISessionRegistry sessionRegistry, ILogger<OnEntityDiedHandler> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage)
    {
        [UsedImplicitly]
        public async Task Handle(EntityDiedEvent evt)
        {
            if (evt.Victim is not INonPlayableEntity npc || npc is MateComponentBundle || npc.NpcMonster is null || evt.Victim.MapInstance is not { } map)
            {
                return;
            }

            var mob = npc.NpcMonster;
            var counted = new HashSet<long>();
            // Process contributors independently so one failure doesn't abort the rest.
            await Credited(evt).ForEachPlayerAsync(async character =>
            {
                if (!counted.Add(character.CharacterId))
                {
                    return;
                }

                if (character.World != map.EcsWorld)
                {
                    gameEvents.RaiseElsewhere(new PartyKillElsewhereEvent(character, mob));
                    return;
                }

                await CountAsync(character, mob);
            });
        }

        [UsedImplicitly]
        public Task Handle(PartyKillElsewhereEvent evt) => CountAsync(evt.Character, evt.Mob);

        private async Task CountAsync(PlayerComponentBundle character, NpcMonsterDto mob)
        {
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

        private IEnumerable<PlayerComponentBundle> Credited(EntityDiedEvent evt) =>
            (evt.Killer.ControllingPlayer(sessionRegistry) is { } finisher ? [finisher] : evt.Attackers())
                .Where(character => !IsRaidBoss(character.Group, evt.Victim.VNum))
                .SelectMany(character => character.Group is { Type: GroupType.Group, Count: > 1 } party ? party.MembersInJoiningOrder : [character]);

        private static bool IsRaidBoss(Group group, short vNum) =>
            group is { RaidRun: not null, Raid.Definition.BossVNum: { } boss } && boss == vNum;
    }
}
