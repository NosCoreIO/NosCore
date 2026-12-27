//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//
using System.Threading.Tasks;
using NosCore.GameObject.Ecs;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Services.MateService
{
    /// <summary>The pet and partner of a player who rides or hides wait off the map, and come back beside them.</summary>
    public interface ITeamPresenceService
    {
        Task SendAwayAsync(PlayerComponentBundle owner);

        /// <summary>Does nothing while the owner still rides or hides.</summary>
        Task BringBackAsync(PlayerComponentBundle owner);

        /// <summary>Shows the owner who is in the team, after a mate joined or left it.</summary>
        Task ShowTeamAsync(PlayerComponentBundle owner);

        Task SetHidingAsync(PlayerComponentBundle player, CamouflageType hiding);
    }
}
