//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.CommandPackets;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.Networking;
using NosCore.Packets.ServerPackets.Battle;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NosCore.GameObject.Ecs.Components;

namespace NosCore.PacketHandlers.Command
{
    public class KillMonstersPacketHandler(IGameEventDispatcher gameEvents, IBuffService buffService)
        : PacketHandler<KillMonstersPacket>, IWorldPacketHandler
    {
        private const int DefaultRadius = 5;
        private const int MaxRadius = 15;

        public override async Task ExecuteAsync(KillMonstersPacket killPacket, ClientSession session)
        {
            var character = session.Character;
            var map = character.MapInstance;
            var radius = Math.Clamp((int)(killPacket.Radius ?? DefaultRadius), 1, MaxRadius);

            // A copy: the deaths below change the map's monsters while they are gone through.
            var targets = map.EnumerateMonsters()
                .Where(m => m.IsAlive
                    && Math.Abs(m.PositionX - character.PositionX) <= radius
                    && Math.Abs(m.PositionY - character.PositionY) <= radius)
                .ToList();

            foreach (var target in targets)
            {
                var monster = target;

                // As DisappearAfterHittingAsync does: no hits recorded, so nobody is credited with the kill.
                await monster.OnMapAsync(async () =>
                {
                    monster.Update(static (ref HealthComponent health) =>
                    {
                        health.Hp = 0;
                        health.IsAlive = false;
                    });
                    await buffService.ClearAsync(monster);
                    await map.SendPacketAsync(new DiePacket
                    {
                        VisualType = monster.VisualType,
                        VisualId = monster.VisualId,
                        TargetVisualType = monster.VisualType,
                        TargetId = monster.VisualId,
                    });
                });
                await gameEvents.RaiseAsync(new EntityDiedEvent(monster, monster, new Dictionary<Arch.Core.Entity, int>()));
            }
        }
    }
}
