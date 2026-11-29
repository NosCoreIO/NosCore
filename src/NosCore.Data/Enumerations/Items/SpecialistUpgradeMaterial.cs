//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

namespace NosCore.Data.Enumerations.Items
{
    // Which materials a specialist card's upgrade takes. Item.dat does not say, so the parser sets it.
    public enum SpecialistUpgradeMaterial : byte
    {
        None = 0,
        Souls = 1,
        DragonParts = 2,

        // The cards of the other dimensions also take Dimensiolith shards from +15.
        DragonPartsAndShards = 3,
    }
}
