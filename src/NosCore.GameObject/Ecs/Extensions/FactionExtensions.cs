//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Ecs.Components;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Ecs.Extensions;

public static class FactionExtensions
{
    public static InFactionType ShownFaction(this IVisualEntity entity, FactionType faction) =>
        entity.MapInstance is { IsAct4: true } ? faction switch
        {
            FactionType.Angel => InFactionType.Angel,
            FactionType.Demon => InFactionType.Demon,
            _ => InFactionType.None,
        } : InFactionType.None;

    // A new Power of Protection starts its contribution points and battle history again.
    public static void SetFaction(this PlayerComponentBundle character, FactionType faction)
    {
        character.Faction = faction;
        foreach (var mate in character.Mates.Values)
        {
            if (mate.Entity is { } entity)
            {
                entity.Faction = faction;
            }
        }

        character.Update(static (ref Act4RecordComponent record) => record = new Act4RecordComponent { Act4ResetAt = record.Act4ResetAt });
    }

    public static void EarnContribution(this PlayerComponentBundle character, int points, Instant now)
    {
        if (points <= 0)
        {
            return;
        }

        character.Update((ref Act4RecordComponent record) => record = record with
        {
            Act4Points = record.Act4Points + points,
            MonthlyAct4Points = record.MonthlyAct4Points + points,
        });
        character.Update((ref GlacernonStayComponent stay) => stay = new GlacernonStayComponent(now, null));
    }

    public static bool TrySpendContribution(this PlayerComponentBundle character, int points)
    {
        var spent = false;
        character.Update((ref Act4RecordComponent record) =>
        {
            spent = record.Act4Points >= points;
            if (spent)
            {
                record = record with { Act4Points = record.Act4Points - points };
            }
        });
        return spent;
    }

    // A family member holds the family's Power of Protection. A family without one only takes it
    // away from those who just joined, so an older family does not strip its members on login.
    public static FactionType? FamilyFactionToFollow(this PlayerComponentBundle character, bool joined) =>
        character.Family is { } family && family.FamilyFaction != character.Faction
            && (family.FamilyFaction != FactionType.Neutral || joined)
            ? family.FamilyFaction
            : null;
}
