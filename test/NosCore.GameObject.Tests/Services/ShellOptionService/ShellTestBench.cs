//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Moq;
using NosCore.Algorithm.ShellService;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.UpgradeService;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using NosCore.GameObject.Services.BattleService;

namespace NosCore.GameObject.Tests.Services.ShellOptionService
{
    // The real shell option service, plus helpers to put shells,
    // equipment and consumables in a test character's inventory.
    public sealed class ShellTestBench
    {
        public const short PearlVNum = 1429;
        public const short EraserVNum = 1430;

        public Mock<IRandomProvider> Random { get; } = new();

        public GameObject.Services.ShellOptionService.ShellOptionService Service { get; }

        public ShellTestBench()
        {
            Service = new GameObject.Services.ShellOptionService.ShellOptionService(new ShellService(), Random.Object,
                DaoMock.Create<EquipmentOptionDto, Guid>().Object);
        }

        public static InventoryItemInstance Shell(ClientSession session, short slot, byte subType, ShellType type, short rare, byte level) =>
            Wearable(session, slot, new Item
            {
                VNum = (short)(565 + subType * 12),
                Type = NoscorePocketType.Equipment,
                ItemType = ItemType.Shell,
                ItemSubType = subType,
                ShellType = type,
            }, rare, level);

        public static InventoryItemInstance Equipment(ClientSession session, short slot, ItemType itemType, short rare, byte levelMinimum) =>
            Wearable(session, slot, new Item
            {
                VNum = (short)(itemType == ItemType.Weapon ? 299 : 298),
                Type = NoscorePocketType.Equipment,
                ItemType = itemType,
                LevelMinimum = levelMinimum,
            }, rare, 0);

        public static InventoryItemInstance Consumable(ClientSession session, short slot, short vnum, ItemEffectType effect, short amount)
        {
            var item = new Item { VNum = vnum, Type = NoscorePocketType.Main, ItemType = ItemType.Special, Effect = effect };
            var inventoryItem = session.Character.Hold(new ItemInstance(item) { Amount = amount },
                NoscorePocketType.Main, slot);
            return inventoryItem;
        }

        public static void GiveOptions(InventoryItemInstance piece, params (byte Level, byte Type, int Value)[] options) =>
            ((IItemWithOptions)piece.ItemInstance).EquipmentOptions = options.Select(o => new EquipmentOptionDto
            {
                Id = Guid.NewGuid(),
                WearableInstanceId = piece.ItemInstanceId,
                Level = o.Level,
                Type = o.Type,
                Value = o.Value,
            }).ToList();

        public static List<EquipmentOptionDto> OptionsOf(InventoryItemInstance piece) =>
            ((IItemWithOptions)piece.ItemInstance).EquipmentOptions ?? [];

        private static InventoryItemInstance Wearable(ClientSession session, short slot, Item item, short rare, byte upgrade)
        {
            var wearable = new WearableInstance(item, new Mock<ILogger<WearableInstance>>().Object,
                TestLocalizers.Log)
            {
                Amount = 1,
                Rare = rare,
                Upgrade = upgrade,
            };
            var inventoryItem = session.Character.Hold(wearable, NoscorePocketType.Equipment, slot);
            return inventoryItem;
        }
    }
}
