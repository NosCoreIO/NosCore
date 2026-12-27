//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.FamilyService;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.GameObject.Services.MapEntryService;
using NosCore.Packets.ClientPackets.Npcs;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.GameObject.Services.InventoryService;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Messaging.Handlers.Nrun
{
    // An NPC's teleport menu: the option index picks one of the destinations recorded for that NPC
    // under the menu's runner, and that destination carries its fare.
    public sealed class NpcTeleportHandler(IInventoryService inventoryService, IMapChangeService mapChangeService, List<TeleporterDto> teleporters,
            IMapEntryService mapEntryService, IRespawnService respawnService)
        : INrunEventHandler
    {
        public bool Handles(NrunRunnerType runner) => teleporters.Any(s => s.Runner == runner);

        public bool ServesFromData => true;

        public NrunOrigin Origin => NrunOrigin.DialogLine;

        public async Task HandleAsync(ClientSession session, IAliveEntity? target, NrunPacket packet)
        {
            if (target is not NpcComponentBundle npc)
            {
                return;
            }

            var index = packet.Type ?? 0;
            var destination = teleporters.FirstOrDefault(s =>
                s.MapNpcId == npc.VisualId && s.Runner == packet.Runner && s.Index == index);
            if (destination == null)
            {
                return;
            }

            var character = session.Character;
            if (character.HeroLevel < destination.MinimumHeroLevel)
            {
                await session.SendPacketAsync(character.HeroLevel == 0
                    ? character.GenerateSayi(SayColorType.Yellow, Game18NConstString.CantBeUsed)
                    : I18NPackets.Msgi(MessageType.Default, Game18NConstString.YouMustBeChampionLevelOr,
                        4, destination.MinimumHeroLevel));

                return;
            }

            if (!await mapEntryService.CanEnterAsync(session, destination.MapId))
            {
                return;
            }

            if (destination.FareItemVNum is { } fareItem && character.Inventory.CountItem(fareItem) == 0)
            {
                await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.FollowingItemRequired, 2, (int)fareItem));
                return;
            }

            var fare = character.FamilyFare(destination.Fare);
            if (!await character.TrySpendGoldAsync(fare))
            {
                return;
            }

            if (destination.FareItemVNum is { } usedItem)
            {
                await session.SendPacketsAsync(inventoryService.RemoveItemAmountByVNum(character, usedItem, 1));
            }

            var (mapId, x, y) = destination.LeadsToTown()
                ? respawnService.GetCellAround(destination.MapId, destination.MapX, destination.MapY)
                : (destination.MapId, destination.MapX, destination.MapY);
            await mapChangeService.ChangeMapAsync(session, mapId, x, y);
            if (destination.ArrivalMessage is { } arrival)
            {
                await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, arrival));
            }
        }
    }
}
