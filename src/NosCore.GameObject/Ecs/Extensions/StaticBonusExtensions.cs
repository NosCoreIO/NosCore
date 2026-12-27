//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using NodaTime;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Services.ItemGenerationService.Item;

namespace NosCore.GameObject.Ecs.Extensions;

public static class StaticBonusExtensions
{
    public static bool HasStaticBonus(this PlayerComponentBundle player, StaticBonusType type) =>
        player.StaticBonusList.Any(s => s.StaticBonusType == type);

    // A null end is a bonus for good.
    public static void AddStaticBonus(this PlayerComponentBundle player, StaticBonusType type, Item item, Instant? end) =>
        player.StaticBonusList.Add(new StaticBonusDto
        {
            CharacterId = player.CharacterId,
            ItemVNum = item.VNum,
            DateEnd = end,
            StaticBonusType = type
        });
}
