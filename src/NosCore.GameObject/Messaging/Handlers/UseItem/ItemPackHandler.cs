//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.EntityFrameworkCore;
using System.Linq;
using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Dao.Interfaces;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.Dto;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Networking;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Messaging.Handlers.UseItem
{
    [UsedImplicitly]
    [OnItemEffect(ItemEffectType.ItemPack)]
    public sealed class ItemPackHandler(IInventoryService inventoryService, IItemGenerationService itemProvider,
        IDao<RollGeneratedItemDto, short> rollGeneratedItemDao)
    {
        [UsedImplicitly]
        public async Task Handle(ItemUsedEvent evt)
        {
            var source = evt.InventoryItem;
            var packVNum = source.ItemInstance.ItemVNum;
            var contents = (await MapExecutor.StepAwayAsync(() => rollGeneratedItemDao.Where(r => r.OriginalItemVNum == packVNum).ToListAsync()))
                .OrderBy(r => r.RollGeneratedItemId)
                .Select(r => itemProvider.Create(r.ItemGeneratedVNum, r.ItemGeneratedAmount, 0, r.ItemGeneratedUpgrade))
                .ToList();
            if (contents.Count == 0)
            {
                return;
            }

            var session = evt.ClientSession;
            var character = session.Character;
            var inventory = character.Inventory;
            if (!inventoryService.HasRoomFor(character, contents))
            {
                await session.SendPacketAsync(character.GenerateSayi(SayColorType.Yellow, Game18NConstString.NotEnoughSpace));
                return;
            }

            var received = contents.Select(item => (item.ItemVNum, item.Amount)).ToList();
            var granted = inventoryService.ConsumeAndAdd(character, source, 1, contents
                .Select(item => InventoryItemInstance.Create(item, character.CharacterId)).ToList());
            if (granted == null)
            {
                return;
            }

            if (granted.Count == 0)
            {
                await session.SendPacketAsync(character.GenerateSayi(SayColorType.Yellow, Game18NConstString.NotEnoughSpace));
                return;
            }

            foreach (var added in granted)
            {
                await session.SendPacketAsync(added.GeneratePocketChange(added.Type.ToPocketType(), added.Slot));
            }

            foreach (var (vNum, amount) in received)
            {
                await session.SendPacketAsync(character.GenerateSayi(SayColorType.Green, Game18NConstString.ReceivedThisItem,
                    2, vNum.ToString(), amount));
            }

            await session.SendPacketAsync(inventory.LoadBySlotAndType(source.Slot, source.Type)
                .GeneratePocketChange(source.Type.ToPocketType(), source.Slot));
        }
    }
}
