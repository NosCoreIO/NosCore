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
    // A family that has beaten the boss of a side's open raid and waits for the next opening.
    [Index(nameof(RaidOpeningId), nameof(FamilyId), IsUnique = true)]
    public class Act4RaidWin : SynchronizableBaseEntity
    {
        public byte ServerId { get; set; }

        public FactionType Faction { get; set; }

        public Guid RaidOpeningId { get; set; }

        public long FamilyId { get; set; }
    }
}
