//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Interfaces;

namespace NosCore.GameObject.Messaging.Events
{
    // Raised once a monster's own skill has gone off, so a scripted instance can answer a boss's moves.
    public sealed record MonsterCastEvent(MonsterComponentBundle Caster, short SkillVnum) : IGameEvent
    {
        public IAliveEntity? Subject => Caster;
    }
}
