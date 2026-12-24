//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.EntityFrameworkCore;
using NosCore.Database.Entities.Base;
using NosCore.Packets.Enumerations;
using System;

namespace NosCore.Database.Entities
{
    // How far a side has come in the Glacernon war, so a restarted server takes it up again.
    [Index(nameof(ServerId), nameof(Faction), IsUnique = true)]
    public class FactionWarSide : SynchronizableBaseEntity
    {
        public byte ServerId { get; set; }

        public FactionType Faction { get; set; }

        // Hundredths of a percent, 0 to 10000.
        public int Progress { get; set; }

        public Act4WarMode Mode { get; set; }

        public Act4RaidType? Raid { get; set; }

        public Guid? RaidOpeningId { get; set; }
    }
}
