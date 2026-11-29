//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

namespace NosCore.Data.Enumerations.Family
{
    // The family bonus a family quest prize grants, from the third DATA column of the prize item in
    // Item.dat (the fourth is its level, 0 for "Level 1"). These lines are never sold: the shop lines
    // (FamilyUpgradeType) come before 17.
    public enum FamilyBonus : byte
    {
        ReducedSkillManaConsumption = 17,
        Dodge = 18,
        HitRate = 19,
        MaxMp = 20,
        Experience = 21,
        Defence = 22,
        IncomingCriticalDamage = 23,
        DebuffProtection = 24,
        MaxHp = 25,
        Gold = 26,
        GoldFromGlacerus = 27,
        DamageToDemons = 28,
        DamageToAngels = 29,
        CriticalChanceAndMagicAttack = 30,
        CriticalDamageAndMagicAttack = 31,
        FairyElement = 32,
        EnemyElementalResistance = 33,
        ChampionExperience = 34,
        DamageToHighLevelDragons = 35,
        DamageToHighLevelDragonsFromAlzanor = 36,
        Attack = 37,
        AncientFireResistance = 38,
        AncientShadowResistance = 39,
        AncientWaterResistance = 40,
        AncientLightResistance = 41,
        ExplorerDefence = 42,
        ExplorerAttack = 43,
        NosMateResistanceAndHp = 45,
        DailyMissionFamilyExperience = 46,
        CatacombsEntryCap = 47,
        CatacombsGold = 48,
        FamilyExpansionCost = 49,
        GuardianAngelPreservation = 50,
        CatacombsTokens = 51
    }
}
