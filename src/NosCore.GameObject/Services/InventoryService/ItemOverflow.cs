//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

namespace NosCore.GameObject.Services.InventoryService
{
    public enum ItemOverflow
    {
        Parcel,
        Refuse,

        // Posted, after the same line an item that fits is given with.
        AnnouncedParcel,

        // For an item given only once: posted even to a full parcel box.
        AlwaysParcel
    }
}
