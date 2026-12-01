//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Family;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Services.BattleService;
using System.Collections.Generic;
using System.Linq;

namespace NosCore.GameObject.Services.FamilyService
{
    public static class FamilyBonuses
    {
        /// <summary>Works out the family's bonuses from its quests: each line once, at the highest level its
        /// completed quests gave, doing what the prize item's BCards say. Called when the family is loaded,
        /// which happens again whenever a quest is completed or its period starts over.</summary>
        public static void LoadBonuses(this Family family, ICardCatalog cardCatalog)
        {
            var won = family.Quests
                .Where(s => s.Progress.CompletedAt != null && s.Quest.Bonus != null)
                .GroupBy(s => s.Quest.Bonus.GetValueOrDefault())
                .Select(s => s.MaxBy(won => won.Quest.BonusLevel)?.Quest)
                .OfType<FamilyQuestDto>()
                .ToList();
            family.Bonuses = won.ToDictionary(s => s.Bonus.GetValueOrDefault(), s => s.BonusLevel);
            family.BonusBCards = won
                .SelectMany(s => s.BonusItemVNum is { } item ? cardCatalog.GetItemBCards(item) : [])
                .ToList();
        }

        public static IReadOnlyList<BCardDto> FamilyBonusBCards(this PlayerComponentBundle player) =>
            player.Family?.BonusBCards ?? [];
    }
}
