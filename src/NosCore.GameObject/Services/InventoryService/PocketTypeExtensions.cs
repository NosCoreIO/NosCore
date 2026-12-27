//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Services.InventoryService
{
    public static class PocketTypeExtensions
    {
        public static NoscorePocketType ToNoscorePocketType(this PocketType type) =>
            type == PocketType.Wear ? NoscorePocketType.Wear : (NoscorePocketType)type;

        public static PocketType ToPocketType(this NoscorePocketType type) =>
            type == NoscorePocketType.Wear ? PocketType.Wear : (PocketType)type;

        // Worn by the character or by one of its partners rather than carried in a bag.
        public static bool IsWorn(this NoscorePocketType type) => type == NoscorePocketType.Wear || type.IsWornByPartner();

        public static bool IsWornByPartner(this NoscorePocketType type) =>
            type is >= NoscorePocketType.FirstPartnerInventory and <= NoscorePocketType.TwelfthPartnerInventory;
    }
}
