//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

namespace NosCore.Database.Entities
{
    public class BoxInstance : SpecialistInstance
    {
        public short? HoldingVNum { get; set; }

        public byte HoldingStarRating { get; set; }
    }
}
