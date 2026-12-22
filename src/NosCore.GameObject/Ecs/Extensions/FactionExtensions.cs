//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.Networking;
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

        character.Act4Points = 0;
        character.Act4Kill = 0;
        character.Act4Dead = 0;
    }

    public static async Task ChangeFactionAsync(this PlayerComponentBundle character, FactionType faction)
    {
        character.SetFaction(faction);
        await character.SendPacketAsync(character.GenerateFaction());
        if (character.MapInstance != null)
        {
            await character.MapInstance.SendPacketAsync(character.GenerateIn());
        }
    }

    // A family member holds the family's Power of Protection. A family without one only takes it
    // away from those who just joined, so an older family does not strip its members on login.
    public static FactionType? FamilyFactionToFollow(this PlayerComponentBundle character, bool joined) =>
        character.Family is { } family && family.FamilyFaction != character.Faction
            && (family.FamilyFaction != FactionType.Neutral || joined)
            ? family.FamilyFaction
            : null;

    public static async Task FollowFamilyFactionAsync(this PlayerComponentBundle character, bool joined)
    {
        if (character.FamilyFactionToFollow(joined) is not { } faction)
        {
            return;
        }

        await character.ChangeFactionAsync(faction);
        await character.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, faction == FactionType.Neutral ? Game18NConstString.LostProtectionAsNeutralFamilly : Game18NConstString.ChangeIntoFamillyPower));
    }
}
