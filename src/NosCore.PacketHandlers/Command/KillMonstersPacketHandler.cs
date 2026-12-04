using NosCore.Data.CommandPackets;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infastructure;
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

            // Se copia la lista antes de tocar nada, para no modificarla mientras se recorre.
            var targets = map.EnumerateMonsters()
                .Where(m => m.IsAlive
                    && Math.Abs(m.PositionX - character.PositionX) <= radius
                    && Math.Abs(m.PositionY - character.PositionY) <= radius)
                .ToList();

            foreach (var target in targets)
            {
                var monster = target;

                // Misma secuencia que DisappearAfterHittingAsync en BattleService: nadie lo mata,
                // asi que el registro de golpes va vacio y nadie recibe recompensa.
                await monster.OnMapAsync(async () =>
                {
                    monster.Hp = 0;
                    monster.IsAlive = false;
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
