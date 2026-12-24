//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Interaction;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;

namespace NosCore.GameObject.Messaging.Events
{
    // Raised for each player still inside when a time-space or raid run is won. InstanceId is the
    // client's id for it, as the rbr window and the quest data use it. Points is the time-space score
    // the player was given, 0 for a raid.
    public sealed record ScriptedInstanceSucceededEvent(PlayerComponentBundle Character, ScriptedInstanceType Type, short InstanceId,
        int Points = 0, bool IsLoserMode = false)
        : IGameEvent, IPlayerEvent
    {
        public IAliveEntity? Subject => Character;

        public PlayerComponentBundle Character { get; init; } = Character;

        public bool PlayerHasLeft => Character.HasLeft;
    }
}
