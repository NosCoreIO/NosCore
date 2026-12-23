//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Map;
using NosCore.Database.Entities.Base;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace NosCore.Database.Entities
{
    // A cell an event sends players to or places something on.
    public class MapSpot : IStaticEntity
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.None)]
        public MapSpotType MapSpotType { get; set; }

        public short MapId { get; set; }

        public virtual Map Map { get; set; }

        public short MapX { get; set; }

        public short MapY { get; set; }

        // The side of the square, from that cell, players are spread over.
        public short Size { get; set; }
    }
}
