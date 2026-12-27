//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.Core.Time;
using NosCore.Data.Dto;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Components;
using System;

namespace NosCore.GameObject.Services.CharacterRankingService;

// The popularity, reputation and family rankings count what was earned since 5 AM on the first of the month.
public static class RankingMonth
{
    private static readonly LocalTime Reset = new(5, 0);

    // The client's ranking window says 10% to 50%, more the longer the first place is held.
    private const int ReductionPerLeadMonth = 10;
    private const int MaxReduction = 50;

    public static Instant StartOf(Instant now) => ServerCalendar.Local.StartOfMonth(now, Reset);

    private static Instant StartOfLastMonth(Instant now) => StartOf(StartOf(now) - Duration.Epsilon);

    public static bool CountsThisMonth(this CharacterDto character, Instant now) => character.RankingMonthAt >= StartOf(now);

    // Whoever has not logged in since the month turned still holds last month's result as this month's.
    public static short ComplimentsLastMonth(this CharacterDto character, Instant now) =>
        character.CountsThisMonth(now) ? character.LastMonthCompliment
        : character.RankingMonthAt >= StartOfLastMonth(now) ? character.Compliment : (short)0;

    public static long ReputationLastMonth(this CharacterDto character, Instant now) =>
        character.CountsThisMonth(now) ? character.LastMonthReputation
        : character.RankingMonthAt >= StartOfLastMonth(now) ? character.MonthlyReputation : 0;

    // True when a compliment count was taken back to zero.
    public static bool StartRankingMonthIfDue(this PlayerComponentBundle character, Instant now)
    {
        var cleared = false;
        character.Update((ref ReputationComponent record) =>
        {
            if (record.RankingMonthAt >= StartOf(now))
            {
                return;
            }

            cleared = record.Compliment != 0;
            var earnedLastMonth = record.RankingMonthAt >= StartOfLastMonth(now);
            record = record with
            {
                Compliment = 0,
                MonthlyReputation = 0,
                RankingMonthAt = now,
                LastMonthCompliment = earnedLastMonth ? record.Compliment : (short)0,
                LastMonthReputation = earnedLastMonth ? record.MonthlyReputation : 0,
            };
        });
        return cleared;
    }

    // A family nobody earned anything for over a whole month has no result for the month before.
    public static void StartRankingMonthIfDue(this FamilyDto family, Instant now)
    {
        var month = StartOf(now);
        if (family.RankingMonthAt >= month)
        {
            return;
        }

        var earnedLastMonth = family.RankingMonthAt >= StartOfLastMonth(now);
        family.LastMonthExperience = earnedLastMonth ? family.MonthlyExperience : 0;
        family.LastMonthPvpPoints = earnedLastMonth ? family.MonthlyPvpPoints : 0;
        family.MonthlyExperience = 0;
        family.MonthlyPvpPoints = 0;
        family.RankingMonthAt = now;
    }

    public static int RankedExperience(this FamilyDto family) => Reduced(family.MonthlyExperience, family.ExperienceLeadMonths);

    public static int RankedPvpPoints(this FamilyDto family) => Reduced(family.MonthlyPvpPoints, family.PvpLeadMonths);

    public static int RankedLastMonthExperience(this FamilyDto family, Instant now) =>
        family.LastMonthIsClosed(now) ? family.LastMonthExperience : Reduced(family.LastMonthExperience, family.ExperienceLeadMonths);

    public static int RankedLastMonthPvpPoints(this FamilyDto family, Instant now) =>
        family.LastMonthIsClosed(now) ? family.LastMonthPvpPoints : Reduced(family.LastMonthPvpPoints, family.PvpLeadMonths);

    // Closing the month changes the lead months, so the reduction is taken off for good just before.
    public static void CloseLastMonth(this FamilyDto family, Instant now)
    {
        family.StartRankingMonthIfDue(now);
        family.LastMonthExperience = family.RankedLastMonthExperience(now);
        family.LastMonthPvpPoints = family.RankedLastMonthPvpPoints(now);
        family.RankingClosedAt = now;
    }

    private static bool LastMonthIsClosed(this FamilyDto family, Instant now) => family.RankingClosedAt >= StartOf(now);

    private static int Reduced(int points, int leadMonths) =>
        (int)((long)points * (100 - Math.Min(leadMonths * ReductionPerLeadMonth, MaxReduction)) / 100);

    // Channels report on their own, so what was earned before the turn of the month can arrive after it.
    // Once the first families are named, their month stands.
    public static void CountForMonth(this FamilyDto family, Instant earnedAt, int experience, int pvpPoints)
    {
        family.StartRankingMonthIfDue(earnedAt);
        var month = StartOf(family.RankingMonthAt);
        if (earnedAt >= month)
        {
            family.MonthlyExperience += experience;
            family.MonthlyPvpPoints += pvpPoints;
        }
        else if (!family.LastMonthIsClosed(family.RankingMonthAt) && earnedAt >= StartOf(month - Duration.Epsilon))
        {
            family.LastMonthExperience += experience;
            family.LastMonthPvpPoints += pvpPoints;
        }
    }
}
