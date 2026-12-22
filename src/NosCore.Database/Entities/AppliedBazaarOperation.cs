//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//


using NosCore.Database.Entities.Base;
using System;
using System.ComponentModel.DataAnnotations;

namespace NosCore.Database.Entities
{
    // Written in the same transaction as the character save that stored a bazaar operation's channel side,
    // so the master can tell an operation a stopped channel had already applied from one it had not.
    public class AppliedBazaarOperation : IEntity
    {
        [Key]
        public Guid BazaarOperationId { get; set; }

        public long CharacterId { get; set; }
    }
}
