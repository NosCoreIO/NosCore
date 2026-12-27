//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

namespace NosCore.Data.Enumerations.Interaction
{
    // The service numbers of shoptype.dat, which lists up to six per shop type.
    public enum NpcService : byte
    {
        EquipmentUpgrade = 4,
        PartnerEquipment = 5,
        EquipmentRarify = 6,
        AccessoryOption = 10,
        ResistanceSum = 12,
        SpecialistCardUpgrade = 20,
        ProtectedEquipmentUpgrade = 24,
        ProtectedEquipmentRarify = 25,
        LowerProtectedSpecialistCardUpgrade = 26,
        HigherProtectedSpecialistCardUpgrade = 27,
        RelictExamination = 35,
        FamilyManager = 41,
        RuneCarving = 82,
        TattooApplication = 83,
        TattooUpgrade = 84,
        SpecialistCardPerfection = 45,
        GoldScrollEquipmentUpgrade = 55,
        DragonProtectedSpecialistCardUpgrade = 91,
        FairyUpgrade = 96,
        FairyEnchantment = 97,
        ShellUpgrade = 105,
        DivineSpecialistCardPerfection = 107,
        BlessedResistanceSum = 108
    }
}
