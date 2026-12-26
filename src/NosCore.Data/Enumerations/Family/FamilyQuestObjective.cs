//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

namespace NosCore.Data.Enumerations.Family
{
    // What a family quest counts, read from its category and sub-type columns in quest.dat.
    public enum FamilyQuestObjective : byte
    {
        FamilyLevel = 0,
        DailyMessage = 1,
        InstantCombat = 2,
        Raid = 3,
        HeroicRaid = 4,
        GlacernonRaid = 5,
        GlacernonRaidBoss = 6,
        GlacernonRaidInTenMinutes = 7,
        GlacernonRaidWithoutLoss = 8,
        GlacernonEnemy = 9,
        RainbowBattle = 10,
        RainbowBattleWon = 11,
        HeroicRaidWithoutLoss = 12,
        HeroicRaidBossInFiveMinutes = 13,
        RaidHelper = 14,
        MonthlyExperienceRanking = 15,
        MonthlyAngelRanking = 16,
        MonthlyDemonRanking = 17
    }
}
