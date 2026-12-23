//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Threading.Tasks;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;

namespace NosCore.GameObject.Services.MailService;

public enum ParcelClaimOutcome
{
    Nothing,
    NotEnoughSpace,
    Claimed
}

public sealed record ParcelClaim(ParcelClaimOutcome Outcome, IReadOnlyList<PlacedStack> Placed, short ItemVNum = 0, short Amount = 0)
{
    public static readonly ParcelClaim Nothing = new(ParcelClaimOutcome.Nothing, []);

    public static readonly ParcelClaim NotEnoughSpace = new(ParcelClaimOutcome.NotEnoughSpace, []);
}

public interface IParcelClaimService
{
    // Moves a received parcel's item into the bag and removes the parcel, or leaves both as they were.
    Task<ParcelClaim> ClaimAsync(ClientSession session, long giftId);

    Task<bool> DeleteAsync(PlayerComponentBundle character, long giftId);
}
