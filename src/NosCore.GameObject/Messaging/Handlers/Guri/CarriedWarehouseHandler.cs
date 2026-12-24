//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Packets.ServerPackets.Warehouse;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.Data.Enumerations.Character;
using NosCore.GameObject.Services.MateService;
using NosCore.GameObject.Networking;
using System.Linq;
using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Miniland;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.WarehouseService;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Messaging.Handlers.Guri
{
    // The pet basket opens the miniland warehouse from anywhere; the partner backpack opens its own storage.
    [UsedImplicitly]
    [OnGuri(GuriPacketType.PetBasket)]
    [OnGuri(GuriPacketType.PartnerBackpack)]
    public sealed class CarriedWarehouseHandler(IPersonalWarehouseService warehouseService)
    {
        [UsedImplicitly]
        public Task Handle(GuriPacketReceivedEvent evt)
        {
            var session = evt.ClientSession;
            return evt.Packet.Type switch
            {
                GuriPacketType.PetBasket when session.Character.Mates.Values.Any(s => s is { MateType: MateType.Pet, State: MateState.Recovering })
                    => session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.PetIsDead)),
                GuriPacketType.PetBasket when session.Character.StaticBonusList.Any(s => s.StaticBonusType == StaticBonusType.PetBasket)
                    => warehouseService.OpenAsync(session, WarehouseType.Warehouse),
                GuriPacketType.PartnerBackpack when session.Character.StaticBonusList.Any(s => s.StaticBonusType == StaticBonusType.PetBackPack)
                    => warehouseService.OpenAsync(session, WarehouseType.PetWarehouse),
                GuriPacketType.PartnerBackpack => session.SendPacketsAsync(
                [
                    session.Character.GenerateSayi(SayColorType.Yellow, Game18NConstString.KeepItemsInPartnerInvetoryUsingPartnerBackpack),
                    new PStashAllPacket()
                ]),
                _ => Task.CompletedTask
            };
        }
    }
}
