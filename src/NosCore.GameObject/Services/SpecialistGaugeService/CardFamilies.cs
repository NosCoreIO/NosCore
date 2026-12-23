//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Services.BattleService;

namespace NosCore.GameObject.Services.SpecialistGaugeService;

internal static class CardFamilies
{
    // A card the bar pays for is a better one of the family the skill gives anyway.
    public static bool IsInFamilyOf(this ICardCatalog cards, BCardDto given, BCardDto paid) =>
        given.Effect() == BCardEffect.BuffChanceCausing
        && given.AppliesToCaster == paid.AppliesToCaster
        && cards.GetCard((short)paid.SecondData) is { GroupId: not 0 } card
        && cards.GetCard((short)given.SecondData)?.GroupId == card.GroupId;
}
