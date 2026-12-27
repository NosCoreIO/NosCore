//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;

namespace NosCore.GameObject.Messaging.Events
{
    // A blow ended a card that opens skills to whoever bore it.
    public sealed record OfferingCardBrokenEvent(PlayerComponentBundle Character, short CardId) : IGameEvent, IPlayerEvent
    {
        public IAliveEntity? Subject => Character;

        public PlayerComponentBundle Character { get; init; } = Character;

        public bool PlayerHasLeft => Character.HasLeft;
    }
}
