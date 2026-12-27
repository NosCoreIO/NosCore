//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Threading.Tasks;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Instances.Abstractions;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Services.RaidService
{
    public interface IRaidWinService
    {
        // The wins the character may still have in the raid today.
        byte WinsLeft(PlayerComponentBundle player, short raidId, byte perDay);

        // Counts a win of the raid and returns the wins the character has left today.
        byte CountWin(PlayerComponentBundle player, short raidId, byte perDay);

        // Tells each member out of wins for the day, and returns whether any was.
        Task<bool> RefuseSpentMembersAsync(IReadOnlyCollection<ClientSession> members, ScriptedInstanceDefinition definition);

        Task TellWinsLeftAsync(PlayerComponentBundle member, ScriptedInstanceDefinition definition, SayColorType color);

        // Gives the character today's wins of the raids back, and returns whether any had been used.
        Task<bool> ResetWinsAsync(PlayerComponentBundle player, IEnumerable<ScriptedInstanceDefinition> raids);

        Task CountWinAsync(ClientSession winner, ScriptedInstanceDefinition definition);
    }
}
