//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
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
    public sealed class SnackHandler(IInventoryService inventoryService, ICardCatalog cardCatalog, IRecoveryBonusService recoveryBonus,
        IBuffService buffService)
    {
        // Turns away another snack while this much MP is still owed by earlier ones, whatever the new one is worth.
        public const int SickLimit = 1000;
        private const int RestoreEffect = 203;

        [UsedImplicitly]
        public async Task Handle(ItemUsedEvent evt)
        {
            var item = evt.InventoryItem.ItemInstance.Item;
            var session = evt.ClientSession;
            var character = session.Character;
            if (item.Hp <= 0 && item.Mp <= 0)
            {
                return;
            }

            var hp = recoveryBonus.Boost(character, item.Hp, item.ItemType);
            var mp = recoveryBonus.Boost(character, item.Mp, item.ItemType);
            var state = character.Digestion;
            bool refused;

            await state.Lock.WaitAsync();
            try
            {
                refused = state.Snack.MpLeft >= SickLimit;
                if (!refused)
                {
                    state.Snack.Add(hp, mp);
                }
            }
            finally
            {
                state.Lock.Release();
            }

            if (refused)
            {
                await session.SendPacketAsync(character.GenerateSayi(SayColorType.BubbleOnly, Game18NConstString.FeelingSick));
                return;
            }

            await character.MapInstance.SendPacketAsync(character.GenerateEff(DigestionService.EatEffect));
            var restores = cardCatalog.GetItemBCards(item.VNum);
            foreach (var _ in restores)
            {
                await character.MapInstance.SendPacketAsync(character.GenerateEff(RestoreEffect));
            }

            await character.UseUpOneAsync(inventoryService, evt.InventoryItem);
            await buffService.ChangeBarsBySkillAsync(character, character, restores, onCaster: false);
        }
    }
}
