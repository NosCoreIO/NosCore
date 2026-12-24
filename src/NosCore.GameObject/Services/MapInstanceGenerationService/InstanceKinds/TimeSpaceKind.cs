//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.Data.Enumerations.Map;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Services.MapInstanceGenerationService.InstanceKinds
{
    public sealed class TimeSpaceKind : InstanceKind
    {
        public override MapInstanceType Type => MapInstanceType.TimeSpaceInstance;

        public override Duration PortalWait => Duration.FromSeconds(3);

        // Monsters are placed by the script and stay dead; what they drop stays until the run ends.
        public override bool RespawnsMonsters => false;

        public override bool DespawnsDroppedItems => false;

        public override bool WalkersStayNearHome => false;

        public override bool AllowsCapture => true;

        // Any map run as a time-space room is one, including ordinary maps a time-space borrows.
        public override MapType? ShownMapType => MapType.TimeSpace;
    }
}
