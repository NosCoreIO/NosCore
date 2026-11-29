using System;
using System.Threading.Tasks;
using NosCore.Data.CommandPackets;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.Networking;

namespace NosCore.PacketHandlers.Command
{
    public class SpawnMonsterPacketHandler(INpcMonsterCatalog npcMonsters)
        : PacketHandler<SpawnMonsterPacket>, IWorldPacketHandler
    {
        private const int MaxCount = 20;

        public override async Task ExecuteAsync(SpawnMonsterPacket spawnPacket, ClientSession session)
        {
            if (npcMonsters.GetNpcMonster(spawnPacket.VNum) is not { } npcMonster)
            {
                return;
            }

            var character = session.Character;
            var map = character.MapInstance;
            var count = Math.Clamp((int)spawnPacket.Count, 1, MaxCount);

            for (var i = 0; i < count; i++)
            {
                // Los reparte en una cuadricula de 5 de ancho alrededor del jugador;
                // si una celda no es transitable, usa la del jugador.
                var x = (short)(character.PositionX + (i % 5) - 2);
                var y = (short)(character.PositionY + (i / 5) - 1);
                if (!map.Map.IsWalkable(x, y))
                {
                    x = character.PositionX;
                    y = character.PositionY;
                }

                var monster = map.SpawnMonster(npcMonster, x, y, true);
                await map.SendPacketAsync(monster.GenerateIn());
            }
        }
    }
}