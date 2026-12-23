//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.ExperienceService;

namespace NosCore.GameObject.Messaging.Events
{
    // Raised on the monster's map for each player credited with a kill, once their experience is in.
    // KillExperience is what the kill was worth before the player's own bonuses, 0 when it gave them none;
    // Bonus is the one their gain was computed with.
    public sealed record MonsterKillCreditedEvent(PlayerComponentBundle Character, NpcMonsterDto Monster, long KillExperience,
        ExperienceBonus Bonus) : IGameEvent, IPlayerEvent
    {
        public IAliveEntity? Subject => Character;

        public PlayerComponentBundle Character { get; init; } = Character;

        public bool PlayerHasLeft => Character.HasLeft;
    }
}
