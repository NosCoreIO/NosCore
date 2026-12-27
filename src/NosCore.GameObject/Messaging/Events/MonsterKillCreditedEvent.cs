//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Algorithm.MateExperienceService;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;

namespace NosCore.GameObject.Messaging.Events
{
    // Raised on the monster's map for each player credited with a kill, once their experience is in.
    // Experience is what the kill gave them and their mates before the player's own bonuses, empty when it gave none.
    public sealed record MonsterKillCreditedEvent(PlayerComponentBundle Character, NpcMonsterDto Monster, KillExperienceSplit Experience) : IGameEvent, IPlayerEvent
    {
        public IAliveEntity? Subject => Character;

        public PlayerComponentBundle Character { get; init; } = Character;

        public bool PlayerHasLeft => Character.HasLeft;
    }
}
