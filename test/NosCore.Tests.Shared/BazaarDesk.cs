//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.InterChannelCommunication.Hubs.BazaarHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BazaarService;
using NosCore.Packets.ClientPackets.Bazaar;
using System.Threading.Tasks;

namespace NosCore.Tests.Shared
{
    // The four bazaar trades a player makes from one place, so a test can list, buy, claim and reprice.
    public sealed class BazaarDesk(IBazaarRegisterService register, IBazaarPurchaseService purchase, IBazaarClaimService claim)
    {
        public Task ListAsync(ClientSession session, CRegPacket listing) => register.ListAsync(session, listing);

        public Task ChangePriceAsync(ClientSession session, CModPacket change) => register.ChangePriceAsync(session, change);

        public Task BuyAsync(ClientSession session, CBuyPacket purchasePacket) => purchase.BuyAsync(session, purchasePacket);

        public Task ClaimAsync(ClientSession session, CScalcPacket claimPacket) => claim.ClaimAsync(session, claimPacket);

    }
}
