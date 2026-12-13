//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Infrastructure;
using NosCore.Data.Enumerations.Map;

namespace NosCore.GameObject.Services.ScriptedInstanceService
{
    // A scripted run counts each player's own hits, the killing blow included; a partner's or a pet's do not count.
    public sealed class RaidDamageService(Lazy<IScriptedInstanceService> scriptedInstances)
        : IRaidDamageService, ISingletonService
    {
        public void Landed(IAliveEntity origin, IAliveEntity target, int damage)
        {
            if (origin is PlayerComponentBundle player
                && target is MonsterComponentBundle { MapInstance: { MapInstanceType: MapInstanceType.RaidInstance or MapInstanceType.InstantCombatInstance } map } monster
                && scriptedInstances.Value.GetRun(map.MapInstanceId) is { } raid)
            {
                raid.MonsterDamaged(map.MapInstanceId, monster.VisualId, monster.MaxHp, player.CharacterId, damage);
            }
        }
    }
}
