//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;

namespace NosCore.GameObject.Messaging.Events
{
    // Raised for a party member in another room of the time-space their party killed a monster in, so their
    // share of the experience goes in on their own map.
    public sealed record PartyKillExperienceElsewhereEvent(PlayerComponentBundle Character, NpcMonsterDto Mob, double Share, bool LandedFirst)
        : IGameEvent, IPlayerEvent
    {
        public IAliveEntity? Subject => Character;

        // Read when handled, possibly after a map change replaced a player's entity.
        public PlayerComponentBundle Character { get; init; } = Character;

        public bool PlayerHasLeft => Character.HasLeft;
    }
}
