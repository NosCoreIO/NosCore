//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Packets.Enumerations;

namespace NosCore.Data.Enumerations
{
    public enum NoscorePocketType : byte
    {
        Equipment = PocketType.Equipment,
        Main = PocketType.Main,
        Etc = PocketType.Etc,
        Miniland = PocketType.Miniland,
        Specialist = PocketType.Specialist,
        Costume = PocketType.Costume,
        Wear = 8,
        Mount = 9,
        Raid = 10,
        FirstPartnerInventory = 13,
        SecondPartnerInventory = 14,
        ThirdPartnerInventory = 15,
        FourthPartnerInventory = 16,
        FifthPartnerInventory = 17,
        SixthPartnerInventory = 18,
        SeventhPartnerInventory = 19,
        EighthPartnerInventory = 20,
        NinthPartnerInventory = 21,
        TenthPartnerInventory = 22,
        EleventhPartnerInventory = 23,
        TwelfthPartnerInventory = 24,
    }
}
