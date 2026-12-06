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
using NosCore.GameObject.Services.FamilyService;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.Packets.ClientPackets.Npcs;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.UI;
using NosCore.GameObject.Services.InventoryService;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Messaging.Handlers.Nrun
{
    // An NPC's teleport menu: the option index picks one of the destinations recorded for that NPC
    // under this menu's runner, and that destination carries its fare.
    public abstract class NpcTeleportHandler(IMapChangeService mapChangeService, List<TeleporterDto> teleporters)
        : INrunEventHandler
    {
        public abstract NrunRunnerType Runner { get; }

        public bool RequiresNpc => true;

        protected virtual Task TravelAsync(ClientSession session, TeleporterDto destination) =>
            mapChangeService.ChangeMapAsync(session, destination.MapId, destination.MapX, destination.MapY);

        public async Task HandleAsync(ClientSession session, IAliveEntity? target, NrunPacket packet)
        {
            if (target is not NpcComponentBundle npc)
            {
                return;
            }

            var index = packet.Type ?? 0;
            var destination = teleporters.FirstOrDefault(s =>
                s.MapNpcId == npc.VisualId && s.Runner == Runner && s.Index == index);
            if (destination == null)
            {
                return;
            }

            var character = session.Character;
            if (character.HeroLevel < destination.MinimumHeroLevel)
            {
                // Without any champion level the menu does not answer at all.
                if (character.HeroLevel > 0)
                {
                    await session.SendPacketAsync(new MsgiPacket
                    {
                        Type = MessageType.Default,
                        Message = Game18NConstString.YouMustBeChampionLevelOr,
                        ArgumentType = 4,
                        Game18NArguments = { destination.MinimumHeroLevel },
                    });
                }

                return;
            }

            if (destination.FareItemVNum is { } fareItem && character.InventoryService.CountItem(fareItem) == 0)
            {
                return;
            }

            var fare = character.FamilyFare(destination.Fare);
            if (character.Gold < fare)
            {
                await session.SendPacketAsync(character.GenerateSayi(SayColorType.Yellow, Game18NConstString.NotEnoughGold));
                return;
            }

            if (fare > 0)
            {
                character.RemoveGold(fare);
                await session.SendPacketAsync(character.GenerateGold());
            }

            if (destination.FareItemVNum is { } usedItem)
            {
                await session.SendPacketsAsync(character.InventoryService.RemoveItemAmountByVNum(usedItem, 1));
            }

            await TravelAsync(session, destination);
        }
    }
}
