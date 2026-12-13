//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Networking.ClientSession;
using NosCore.Packets.Enumerations;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.FamilyService
{
    // What a member asks of their family: inviting, answering, dismissing, leaving, rights and shouts.
    public interface IFamilyMembershipService
    {
        Task InviteAsync(ClientSession session, string? characterName);

        Task AnswerInviteAsync(ClientSession session, FamilyInviteAnswerType answer, long inviterId);

        Task DismissAsync(ClientSession session, string? characterName);

        Task LeaveAsync(ClientSession session);

        Task ChangeRightAsync(ClientSession session, FamilyAuthority memberType, byte authorityId, byte value);

        Task ShoutAsync(ClientSession session, string? message);
    }
}
