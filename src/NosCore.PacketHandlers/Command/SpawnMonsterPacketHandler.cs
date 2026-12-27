//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Threading.Tasks;
using NosCore.Data.CommandPackets;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infrastructure;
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
                await session.CannotFindAsync(spawnPacket.VNum);
                return;
            }

            var character = session.Character;
            var map = character.MapInstance;
            var count = Math.Clamp((int)spawnPacket.Count, 1, MaxCount);

            for (var i = 0; i < count; i++)
            {
                // Rows of five around the character; a cell that cannot be walked on takes the character's own.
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