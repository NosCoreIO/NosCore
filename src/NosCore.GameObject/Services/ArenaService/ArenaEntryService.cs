//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using NodaTime;
using NosCore.Data.Enumerations.Map;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.NpcDialogService;
using NosCore.Packets.ClientPackets.Event;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Services.ArenaService
{
    public sealed class ArenaEntryService(IMapChangeService mapChangeService, IMapInstanceRegistry mapInstanceRegistry,
        INpcTalkButtonCatalog npcTalkButtons, INpcDialogService npcDialogService, IClock clock, IRandomProvider random)
        : IArenaEntryService, ISingletonService
    {
        public async Task AskAsync(ClientSession session, NpcComponentBundle npc, short type)
        {
            if (!await CanEnterAsync(session, npc, type))
            {
                return;
            }

            npcDialogService.Open(session.Character, npc, NpcDialogWindow.ArenaEntryQuestion);
            await session.SendPacketAsync(new QnaiPacket
            {
                YesPacket = new ArenaPacket { Type = type, Confirmed = true },
                Question = Game18NConstString.GoldRequiredToEnterQuestion,
                ArgumentType = 4,
                Game18NArguments = { Arena.EntryCost(type) }
            });
        }

        public async Task EnterAsync(ClientSession session, short type)
        {
            var character = session.Character;
            var npc = npcDialogService.FindOpenNpc(character, NpcDialogWindow.ArenaEntryQuestion);
            if (npc is not { } asker || !await CanEnterAsync(session, asker, type))
            {
                return;
            }

            npcDialogService.Open(character, asker, NpcDialogWindow.Conversation);
            var cost = Arena.EntryCost(type);
            if (!await character.CanPayAsync(cost, character.GenerateSayi(SayColorType.Yellow, Game18NConstString.NotEnoughGoldForReward)))
            {
                return;
            }

            var arena = FindArena(type);
            var cell = arena == null ? null : Arena.RandomFightingCell(arena.Map, random);
            if (arena == null || cell == null)
            {
                return;
            }

            character.LastPortal = clock.GetCurrentInstant();
            await character.SpendGoldAsync(cost);
            await mapChangeService.ChangeMapInstanceAsync(session, arena.MapInstanceId, cell.Value.X, cell.Value.Y);
        }

        private async Task<bool> CanEnterAsync(ClientSession session, NpcComponentBundle npc, short type)
        {
            var character = session.Character;
            if (!npcTalkButtons.Offers(npc, NrunRunnerType.GoToArena, type)
                || !character.MapInstance.Kind.IsOpenWorld
                || FindArena(type) == null)
            {
                return false;
            }

            if ((clock.GetCurrentInstant() - character.LastPortal).TotalSeconds < 4)
            {
                await session.SendPacketAsync(character.GenerateSayi(SayColorType.Yellow, Game18NConstString.WillMoveShortly));
                return false;
            }

            return true;
        }

        private MapInstance? FindArena(short type)
        {
            var arenaType = Arena.ArenaForType(type);
            return arenaType == null ? null : mapInstanceRegistry.GetAll()
                .FirstOrDefault(s => s.MapInstanceType == MapInstanceType.ArenaInstance && s.Map.Arena == arenaType);
        }
    }
}
