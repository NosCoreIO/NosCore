//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using System.Threading;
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
using NosCore.GameObject.Services.ServicePriceService;
using NosCore.Data.Enumerations.Interaction;
using NosCore.Packets.ClientPackets.Event;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Services.ArenaService
{
    public sealed class ArenaEntryService(IMapChangeService mapChangeService, IMapInstanceRegistry mapInstanceRegistry,
        INpcTalkButtonCatalog npcTalkButtons, INpcDialogService npcDialogService, IClock clock, IRandomProvider random,
        IServicePriceCatalog prices)
        : IArenaEntryService, ISingletonService
    {
        public async Task AskAsync(ClientSession session, NpcComponentBundle npc, short type)
        {
            if (!await CanEnterAsync(session, npc, type) || EntryCost(type) is not { } cost)
            {
                return;
            }

            npcDialogService.Open(session.Character, npc, NpcDialogWindow.ArenaEntryQuestion);
            await session.SendPacketAsync(new QnaiPacket
            {
                YesPacket = new ArenaPacket { Type = type, Confirmed = true },
                Question = Game18NConstString.GoldRequiredToEnterQuestion,
                ArgumentType = 4,
                Game18NArguments = { cost }
            });
        }

        public async Task EnterAsync(ClientSession session, short type)
        {
            var character = session.Character;
            var npc = npcDialogService.FindOpenNpc(character, NpcDialogWindow.ArenaEntryQuestion);
            if (npc is not { } asker || !await CanEnterAsync(session, asker, type) || EntryCost(type) is not { } cost)
            {
                return;
            }

            npcDialogService.Open(character, asker, NpcDialogWindow.Conversation);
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
            if (arena.Map.Arena == ArenaType.Individual && session.TryGetCharacter(out var player) && player.MapInstance == arena)
            {
                using (ExecutionContext.SuppressFlow())
                {
                    _ = AnnouncePvpAsync(session, arena, player.Location.Current);
                }
            }
        }

        private static async Task AnnouncePvpAsync(ClientSession session, MapInstance arena, EntityPlace arrival)
        {
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(3.5), arena.Time);
                await arena.Executor.RunAsync(async () =>
                {
                    // A player can leave and return to the same arena before the notice is due.
                    if (!session.IsClosing && session.TryGetCharacter(out var player)
                        && ReferenceEquals(player.Location.Current, arrival) && !player.IsChangingMapInstance)
                    {
                        await session.SendPacketAsync(player.GenerateSayi(SayColorType.Yellow, Game18NConstString.PvpAvailable));
                    }
                });
            }
            catch (Exception e)
            {
                arena.LogEntityFailure(e, "arena entry notice", session.Player.SelectedCharacterId);
            }
        }

        private async Task<bool> CanEnterAsync(ClientSession session, NpcComponentBundle npc, short type)
        {
            var character = session.Character;
            if (!npcTalkButtons.Offers(character, npc, NrunRunnerType.GoToArena, type)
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

        private long? EntryCost(short type) => Arena.ArenaForType(type) switch
        {
            ArenaType.Individual => prices.Find(ServicePriceType.IndividualArenaEntry)?.Gold,
            ArenaType.Family => prices.Find(ServicePriceType.FamilyArenaEntry)?.Gold,
            _ => null,
        };

        private MapInstance? FindArena(short type)
        {
            var arenaType = Arena.ArenaForType(type);
            return arenaType == null ? null : mapInstanceRegistry.GetAll()
                .FirstOrDefault(s => s.MapInstanceType == MapInstanceType.ArenaInstance && s.Map.Arena == arenaType);
        }
    }
}
