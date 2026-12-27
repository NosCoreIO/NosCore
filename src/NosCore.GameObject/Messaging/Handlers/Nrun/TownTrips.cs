//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.StaticEntities;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Messaging.Handlers.Nrun
{
    public static class TownTrips
    {
        // The free trips between towns end somewhere around the heart of the town, not on one cell.
        public static bool LeadsToTown(this TeleporterDto teleporter) =>
            teleporter.Runner is NrunRunnerType.Teleport or NrunRunnerType.TeleportActV;
    }
}
