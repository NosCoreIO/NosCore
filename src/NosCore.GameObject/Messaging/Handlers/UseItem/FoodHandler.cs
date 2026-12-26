//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NodaTime;
using NosCore.GameObject.Services.InventoryService;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.DigestionService;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Messaging.Handlers.UseItem
{
    [UsedImplicitly]
    [OnItemType(ItemType.Food)]
    public sealed class FoodHandler(IInventoryService inventoryService, IClock clock, ICardCatalog cardCatalog, IRecoveryBonusService recoveryBonus)
    {
        [UsedImplicitly]
        public async Task Handle(ItemUsedEvent evt)
        {
            var item = evt.InventoryItem.ItemInstance.Item;
            var session = evt.ClientSession;
            var character = session.Character;
            var sp = item is { Hp: 0, Mp: 0, Effect: ItemEffectType.NoEffect } ? item.EffectValue : 0;
            if ((item.Hp <= 0 && item.Mp <= 0 && sp <= 0)
                || cardCatalog.GetItemBCards(item.VNum).Count > 0)
            {
                return;
            }

            // Set rather than toggled: two meals handled at once must not stand the character back up.
            if (!character.IsSitting)
            {
                if (!character.CanSitDown(clock.GetCurrentInstant()))
                {
                    return;
                }

                character.IsSitting = true;
                await character.MapInstance.SendPacketAsync(character.GenerateRest());
            }

            var hpPerTick = recoveryBonus.Boost(character, item.Hp, item.ItemType) / DigestionSchedule.TickCount;
            var mpPerTick = recoveryBonus.Boost(character, item.Mp, item.ItemType) / DigestionSchedule.TickCount;
            var state = character.Digestion;
            bool full;

            await state.Lock.WaitAsync();
            try
            {
                if (sp > 0)
                {
                    full = !state.Food.TryAddSp(sp);
                }
                else
                {
                    full = state.Food.HasHpOrMp && state.Food.WouldExceed(hpPerTick, mpPerTick, DigestionService.FoodCap);
                    state.Food.Add(hpPerTick, mpPerTick);
                }
            }
            finally
            {
                state.Lock.Release();
            }

            // A full character keeps the fruit meal. An HP or MP meal is still eaten.
            if (!full || sp <= 0)
            {
                await character.MapInstance.SendPacketAsync(character.GenerateEff(DigestionService.EatEffect));
                await character.UseUpOneAsync(inventoryService, evt.InventoryItem);
            }

            if (full)
            {
                await session.SendPacketAsync(character.GenerateSayi(SayColorType.BubbleOnly, Game18NConstString.IAmFull));
            }
        }
    }
}
