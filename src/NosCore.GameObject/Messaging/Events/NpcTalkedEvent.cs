//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.QuestService;

namespace NosCore.GameObject.Messaging.Events
{
    // Fired by NpcRequestService when a character opens an NPC or map object.
    public sealed record NpcTalkedEvent(PlayerComponentBundle Character, INonPlayableEntity Npc) : IGameEvent, IPlayerEvent
    {
        public IAliveEntity? Subject => Character;

        // Read when handled, possibly after a map change replaced a player's entity.
        public PlayerComponentBundle Character { get; init; } = Character;

        // A quest handed out while this talk is handled waits for a talk of its own.
        public IReadOnlyList<CharacterQuest> OpenQuests { get; } =
            Character.HasLeft
                ? []
                : Character.Quests.Values.Where(q => q.ObjectivesCompletedOn is null && q.CompletedOn is null).ToList();

        public bool PlayerHasLeft => Character.HasLeft;
    }
}
