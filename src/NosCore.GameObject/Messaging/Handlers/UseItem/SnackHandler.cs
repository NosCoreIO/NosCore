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
    [OnItemType(ItemType.Snack)]
    public sealed class SnackHandler(IClock clock, ICardCatalog cardCatalog, IRecoveryBonusService recoveryBonus)
    {
        // Not a ceiling on a tick: it only turns away another snack while earlier ones still digest.
        public const int SnackLimit = 300;

        [UsedImplicitly]
        public async Task Handle(ItemUsedEvent evt)
        {
            var item = evt.InventoryItem.ItemInstance.Item;
            var session = evt.ClientSession;
            var character = session.Character;
            if ((item.Hp <= 0 && item.Mp <= 0)
                || cardCatalog.GetItemBCards(item.VNum).Count > 0)
            {
                return;
            }

            var hpPerTick = recoveryBonus.Boost(character, item.Hp, item.ItemType) / DigestionSchedule.TickCount;
            var mpPerTick = recoveryBonus.Boost(character, item.Mp, item.ItemType) / DigestionSchedule.TickCount;
            var state = character.Digestion;
            bool refused;

            await state.Lock.WaitAsync();
            try
            {
                refused = state.Snack.WouldReach(hpPerTick, mpPerTick, SnackLimit);
                if (!refused)
                {
                    if (state.Food.IsEmpty && state.Snack.IsEmpty)
                    {
                        state.LastTick = clock.GetCurrentInstant();
                    }

                    state.Snack.Add(hpPerTick, mpPerTick);
                }
            }
            finally
            {
                state.Lock.Release();
            }

            if (refused)
            {
                await session.SendPacketAsync(new SayiPacket
                {
                    VisualType = VisualType.Player,
                    VisualId = character.CharacterId,
                    Type = SayColorType.BubbleOnly,
                    Message = Game18NConstString.FeelingSick
                });
                return;
            }

            await character.MapInstance.SendPacketAsync(character.GenerateEff(DigestionService.EatEffect));
            await character.UseUpOneAsync(evt.InventoryItem);
        }
    }
}
