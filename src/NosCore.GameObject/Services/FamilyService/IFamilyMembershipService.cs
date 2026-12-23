//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Dto;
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

        // False when the character has to stay: a head hands the family over or disbands it first.
        Task<bool> LeaveForDeletionAsync(ClientSession session, CharacterDto character);

        Task ChangeRightAsync(ClientSession session, FamilyAuthority memberType, byte authorityId, byte value);

        Task ShoutAsync(ClientSession session, string? message);
    }
}
