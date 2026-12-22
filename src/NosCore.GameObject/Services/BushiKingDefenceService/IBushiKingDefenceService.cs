//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Networking.ClientSession;
using NosCore.Shared.Enumerations;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.BushiKingDefenceService
{
    public interface IBushiKingDefenceService
    {
        bool IsRunning { get; }

        // False when a raid is already running on this channel.
        bool TryStart(bool withCountdown);

        Task SignUpAsync(ClientSession session);

        Task CancelAsync(ClientSession session);

        // The raid's attack button: a player strikes a soldier of the other side.
        Task StrikeAsync(ClientSession session, VisualType targetType, long targetId);

        // The raid's skill button: a player strikes a player of the other side.
        Task UseSkillAsync(ClientSession session, VisualType targetType, long targetId);

        // A player in the raid has picked up what a soldier dropped, which calls in a soldier for their side.
        Task CollectAsync(ClientSession session, short itemVNum);
    }
}
