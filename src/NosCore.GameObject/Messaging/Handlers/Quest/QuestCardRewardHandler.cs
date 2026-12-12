//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.BattleService;

namespace NosCore.GameObject.Messaging.Handlers.Quest
{
    [UsedImplicitly]
    public sealed class QuestCardRewardHandler(List<QuestCardRewardDto> questCardRewards, ICardCatalog cardCatalog,
        IBuffService buffService, IRandomProvider random)
    {
        [UsedImplicitly]
        public async Task Handle(QuestCompletedEvent evt)
        {
            var cards = questCardRewards.Where(r => r.QuestId == evt.Quest.QuestId).ToList();
            if (cards.Count == 0 || cardCatalog.GetCard(cards[random.Next(0, cards.Count)].CardId) is not { } card)
            {
                return;
            }

            await buffService.ApplyAsync(evt.Character, card, cardCatalog.GetCardBCards(card.CardId), evt.Character);
        }
    }
}
