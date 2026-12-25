//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.QuestService
{
    // The teleports some run steps of the story give, each taken once. A player who cannot take one yet is asked
    // as soon as they can.
    public interface IStoryTeleportService
    {
        // The run goes straight to the player's own Miniland, or asks first for anywhere else.
        Task ReportAsync(PlayerComponentBundle player, ScriptDto run);

        Task OfferDelayedAsync(PlayerComponentBundle player);

        Task AcceptAsync(PlayerComponentBundle player, int mapId, long x, long y);
    }
}
