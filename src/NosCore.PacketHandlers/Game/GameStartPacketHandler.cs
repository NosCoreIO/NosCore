//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.ChannelService;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.GameObject.Services.WorldEntryService;
using NosCore.Packets.ClientPackets.CharacterSelectionScreen;

namespace NosCore.PacketHandlers.Game
{
    public class GameStartPacketHandler(IEnumerable<IWorldEntryStep> steps, IChannelService channelService,
            IMapChangeService mapChangeService, IRespawnService respawnService)
        : PacketHandler<GameStartPacket>, IWorldPacketHandler
    {
        private readonly IWorldEntryStep[] _steps = steps.OrderBy(s => s.Order).ToArray();

        /// <summary>
        /// Initializes world entry and sends the character's current state, including the persisted faction.
        /// </summary>
        public override async Task ExecuteAsync(GameStartPacket packet, ClientSession session)
        {
            if (!session.Life.TryFire(SessionTrigger.StartGame))
            {
                return;
            }

            var character = session.Character;
            if (character.Hp > 0 && character.MapInstance is { } map
                && await channelService.TryMoveToHostAsync(session, map, character.MapX, character.MapY))
            {
                return;
            }

            foreach (var step in _steps.Where(s => s.Order < 0))
            {
                await step.SendAsync(session);
            }

            if (session.Character.Hp <= 0)
            {
                await ComeBackToLifeAtTheSavePointAsync(session);
            }
            else
            {
                await mapChangeService.ChangeMapAsync(session);
            }

            try
            {
                foreach (var step in _steps.Where(s => s.Order >= 0))
                {
                    await step.SendAsync(session);
                }
            }
            finally
            {
                // What has changed since the lists sent on entering were read, such as who is online, comes after them.
                await session.ArriveAsync();
            }
        }

        // A character that left the world dead is back on its feet where it would have revived, barely
        // alive: its save point, or its side's citadel in Glacernon.
        private async Task ComeBackToLifeAtTheSavePointAsync(ClientSession session)
        {
            var character = session.Character;
            var (mapId, x, y) = respawnService.GetRespawnLocation(character, respawnService.ResolveRevivalMapTypeId(character));
            character.Mp = 1;
            character.Update(static (ref HealthComponent health) =>
            {
                health.Hp = 1;
                health.IsAlive = true;
            });
            await mapChangeService.ChangeMapAsync(session, mapId, x, y);
        }
    }
}
