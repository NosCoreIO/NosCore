//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.MailService;
using NosCore.GameObject.Services.SaveService;
using NosCore.Packets.ClientPackets.Parcel;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Parcel;
using NosCore.Shared.Enumerations;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Parcel
{
    public class PclPacketHandler(IParcelClaimService parcelClaimService, ISaveService saveService) : PacketHandler<PclPacket>, IWorldPacketHandler
    {
        public override async Task ExecuteAsync(PclPacket getGiftPacket, ClientSession clientSession)
        {
            // One click sends 4 then 2 for the same parcel, and the client expects one answer.
            if (getGiftPacket.GiftId < 0)
            {
                return;
            }

            var id = (short)getGiftPacket.GiftId;
            if (getGiftPacket.Type == 5)
            {
                if (await parcelClaimService.DeleteAsync(clientSession.Character, getGiftPacket.GiftId))
                {
                    await clientSession.SendPacketAsync(new ParcelPacket { Type = ParcelPacketType.Deleted, Box = MailBoxType.Received, Id = id });
                }

                return;
            }

            if (getGiftPacket.Type != 4)
            {
                return;
            }

            var claim = await parcelClaimService.ClaimAsync(clientSession.Character, getGiftPacket.GiftId);
            switch (claim.Outcome)
            {
                case ParcelClaimOutcome.NotEnoughSpace:
                    await clientSession.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.FullInventory));
                    await clientSession.SendPacketAsync(new ParcelPacket { Type = ParcelPacketType.NotEnoughSpace, Box = MailBoxType.Received, Id = id });
                    break;
                case ParcelClaimOutcome.Claimed:
                    // The parcel is already gone from the master, so the bag must not wait for the next save.
                    await saveService.SaveAsync(clientSession);
                    await clientSession.SendPacketsAsync(claim.Placed.Select(p => p.Stack.GeneratePocketChange(p.Stack.Type.ToPocketType(), p.Stack.Slot)));
                    await clientSession.SendPacketAsync(clientSession.Character.GenerateSayi(SayColorType.Red, Game18NConstString.ParcelReceived,
                        2, claim.ItemVNum.ToString(), claim.Amount));
                    await clientSession.SendPacketAsync(new ParcelPacket { Type = ParcelPacketType.Received, Box = MailBoxType.Received, Id = id });
                    break;
            }
        }
    }
}
