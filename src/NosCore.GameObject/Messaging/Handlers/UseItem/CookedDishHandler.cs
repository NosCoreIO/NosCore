//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.StandingCards;
using NosCore.GameObject.Services.DigestionService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Messaging.Handlers.UseItem;

[UsedImplicitly]
[OnItemType(ItemType.Food)]
public sealed class CookedDishHandler(ICardCatalog cards, IBuffService buffs, IRandomProvider random)
{
    [UsedImplicitly]
    public async Task Handle(ItemUsedEvent evt)
    {
        var meal = evt.InventoryItem;
        var player = evt.ClientSession.Character;
        var effects = cards.GetItemBCards(meal.ItemInstance.ItemVNum);
        if (!player.IsAlive || effects.FirstOrDefault(b => b.Effect() is BCardEffect.FairyXpIncreaseFullnessIncreased
                or BCardEffect.FairyXpIncreaseFullnessChanged) is not { } dish)
        {
            return;
        }

        var dodgy = dish.Effect() == BCardEffect.FairyXpIncreaseFullnessChanged;
        var tier = dodgy ? 3 : dish.SecondData;
        var limit = FullBellyRule.Limit(tier);
        if (player.Fullness >= limit)
        {
            await player.SendPacketAsync(player.GenerateSayi(SayColorType.BubbleOnly,
                Game18NConstString.ItemCannotBeUsedCurrentSasiety, 4, tier));
            return;
        }

        // As the meal wears off the player can pass through every lower tier.
        if (cards.GetTriggeredCard(CardTrigger.FullBellyI) == null
            || cards.GetTriggeredCard(CardTrigger.FullBellyII) == null
            || cards.GetTriggeredCard(CardTrigger.FullBellyIII) == null)
        {
            await player.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.SorryThisIsCurrentlyUnavailable));
            return;
        }

        if (!player.Inventory.TryConsume(meal, 1))
        {
            return;
        }

        var loss = dodgy && random.RollsPercent(50);
        var change = loss
            ? -Math.Min(player.Fullness, dish.SecondData)
            : Math.Min(limit - player.Fullness, dish.FirstData);
        player.Fullness += change;
        await player.MapInstance.SendPacketAsync(player.GenerateEff(DigestionService.EatEffect));
        await player.ShowFullnessAsync();
        var message = loss ? Game18NConstString.NegativeFullNessPoints : Game18NConstString.PositiveFullnessPoints;
        await player.SendPacketAsync(player.GenerateSayi(SayColorType.Yellow, message, 4, Math.Abs(change)));
        await buffs.ChangeBarsBySkillAsync(player, player, effects, onCaster: false);
        await buffs.InflictCardsAsync(player, player, effects);
        await player.SendPacketAsync(player.Inventory.LoadBySlotAndType(meal.Slot, meal.Type)
            .GeneratePocketChange(meal.Type.ToPocketType(), meal.Slot));
    }
}
