//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Threading.Tasks;
using JetBrains.Annotations;
using NodaTime;
using NosCore.Data.Enumerations.Map;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.BattleService;

namespace NosCore.GameObject.Messaging.Handlers.Battle
{
    // Monster kills are driven by the closing SuPacket (alive=0, hp%=0) — the client
    // plays the death animation from that alone and auto-despawns the sprite. Sending
    // an OutPacket here would cut the animation short, so we only clear aggro and
    // stamp the respawn time; the map's life loop revives the monster or NPC once that passes.
    [UsedImplicitly]
    public sealed class MonsterRespawnHandler(IAggroService aggroService, IClock clock)
    {
        [UsedImplicitly]
        public Task Handle(EntityDiedEvent evt)
        {
            switch (evt.Victim)
            {
                case MonsterComponentBundle monster:
                    Schedule(monster, monster.Respawns, at => monster.RespawnAt = at);
                    break;
                case NpcComponentBundle npc:
                    Schedule(npc, npc.Respawns, at => npc.RespawnAt = at);
                    break;
            }

            return Task.CompletedTask;
        }

        private void Schedule(INonPlayableEntity entity, bool respawns, Action<Instant> setRespawnAt)
        {
            if (entity.NpcMonster == null || entity.MapInstance == null) return;

            aggroService.Clear(entity);
            if (!respawns) return;

            // Instance monsters and NPCs are placed by the instance's script and stay dead.
            if (entity.MapInstance.MapInstanceType is MapInstanceType.TimeSpaceInstance or MapInstanceType.RaidInstance
                or MapInstanceType.Act4Instance)
            {
                return;
            }

            setRespawnAt(clock.GetCurrentInstant().Plus(RespawnTiming.For(entity.NpcMonster)));
        }
    }
}
