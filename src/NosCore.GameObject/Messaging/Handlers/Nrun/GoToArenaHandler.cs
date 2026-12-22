//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using JetBrains.Annotations;
using NodaTime;
using NosCore.Data.Enumerations.Map;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.ArenaService;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.NpcDialogService;
using NosCore.Packets.ClientPackets.Npcs;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.GameObject.Services.BattleService;

namespace NosCore.GameObject.Messaging.Handlers.Nrun
{
    [UsedImplicitly]
    public sealed class GoToArenaHandler(IMapChangeService mapChangeService, IMapInstanceRegistry mapInstanceRegistry,
        INpcTalkButtonCatalog npcTalkButtons, IClock clock, IRandomProvider random) : INrunEventHandler
    {
        private const short Confirmed = 1;

        public bool Handles(NrunRunnerType runner) => runner == NrunRunnerType.GoToArena;

        public NrunOrigin Origin => NrunOrigin.DialogLine;

        public async Task HandleAsync(ClientSession session, IAliveEntity? target, NrunPacket packet)
        {
            var type = packet.Type ?? 0;
            if (target is not NpcComponentBundle npc
                || !npcTalkButtons.Offers(npc, packet.Runner, type)
                || !session.Character.MapInstance.Kind.IsOpenWorld)
            {
                return;
            }

            var arenaType = Arena.ArenaForType(type);
            var arena = arenaType == null ? null : mapInstanceRegistry.GetAll()
                .FirstOrDefault(s => s.MapInstanceType == MapInstanceType.ArenaInstance && s.Map.Arena == arenaType);
            if (arena == null)
            {
                return;
            }

            var character = session.Character;
            var now = clock.GetCurrentInstant();
            if ((now - character.LastPortal).TotalSeconds < 4)
            {
                await SayAsync(session, Game18NConstString.WillMoveShortly);
                return;
            }

            var cost = Arena.EntryCost(type);
            if (packet.Unknown4 != Confirmed)
            {
                await session.SendPacketAsync(new QnaiPacket
                {
                    YesPacket = new NrunPacket
                    {
                        Runner = NrunRunnerType.GoToArena,
                        Type = type,
                        VisualType = packet.VisualType,
                        VisualId = packet.VisualId,
                        Unknown4 = Confirmed,
                    },
                    Question = Game18NConstString.GoldRequiredToEnterQuestion,
                    ArgumentType = 4,
                    Game18NArguments = { cost }
                });
                return;
            }

            if (!await character.CanPayAsync(cost, character.GenerateSayi(SayColorType.Yellow, Game18NConstString.NotEnoughGoldForReward)))
            {
                return;
            }

            var cell = Arena.RandomFightingCell(arena.Map, random);
            if (cell == null)
            {
                return;
            }

            character.LastPortal = now;
            await character.SpendGoldAsync(cost);
            await mapChangeService.ChangeMapInstanceAsync(session, arena.MapInstanceId, cell.Value.X, cell.Value.Y);
        }

        private static Task SayAsync(ClientSession session, Game18NConstString message) =>
            session.SendPacketAsync(session.Character.GenerateSayi(SayColorType.Yellow, message));
    }
}
