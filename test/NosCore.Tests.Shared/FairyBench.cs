//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Moq;
using NosCore.Algorithm.FairyUpgradeService;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations;
using NosCore.Data.StaticEntities;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.FairyOptionService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.ShellOptionService;
using NosCore.Packets.Enumerations;

namespace NosCore.Tests.Shared
{
    // A character with a fairy in the first equipment slot, and the upgrade materials and tools as items.
    public sealed class FairyBench
    {
        public const short FairySlot = 0;
        public const short ToolSlot = 5;
        public const short ScrollVNum = 13200;
        public const short GoldenToolVNum = 13202;
        private const short FairyVNum = 274;

        private static readonly (short VNum, MaterialType Material, ItemEffectType Effect)[] Items =
        [
            (2689, MaterialType.MysticPowerCrystal, ItemEffectType.NoEffect),
            (2701, MaterialType.TimeSpaceShard, ItemEffectType.NoEffect),
            (2707, MaterialType.PowerfulTimeSpaceShard, ItemEffectType.NoEffect),
            (ScrollVNum, MaterialType.FairyProtectionScroll, ItemEffectType.FairyProtectionScroll),
            (13201, MaterialType.FairyConverter, ItemEffectType.FairyConverter),
            (13253, MaterialType.FairyEffectSelectionScroll, ItemEffectType.FairyEffectSelectionScroll),
            (GoldenToolVNum, MaterialType.None, ItemEffectType.FairyOverchargeRemoval),
        ];

        private WearableInstance? _fairy;

        private FairyBench(TestWorld world, ClientSession session)
        {
            World = world;
            Session = session;
            Random = world.Freeze<Mock<IRandomProvider>>();
            world.Inject<IItemCatalog>(new ItemCatalog(Items.Select(i => (ItemDto)ToItem(i.VNum, i.Material, i.Effect)).ToList()));
            world.UseReal<IShellOptionService, GameObject.Services.ShellOptionService.ShellOptionService>();
            world.UseReal<IFairyOptionService, GameObject.Services.FairyOptionService.FairyOptionService>();
        }

        public TestWorld World { get; }
        public ClientSession Session { get; }
        public Mock<IRandomProvider> Random { get; }
        public WearableInstance Fairy => _fairy.NotNull();
        public long CharacterId => Session.Character.CharacterId;

        public static async Task<FairyBench> CreateAsync()
        {
            var world = await TestWorld.CreateAsync();
            return new FairyBench(world, await world.CreateSessionAsync());
        }

        // One option per level, S for the first and C for the others.
        public FairyBench WithFairy(byte level, NoscorePocketType pocket = NoscorePocketType.Equipment)
        {
            _fairy = new WearableInstance(new Item
            {
                VNum = FairyVNum, Type = NoscorePocketType.Equipment, ItemType = ItemType.Jewelery, EquipmentSlot = EquipmentType.Fairy
            }, new Mock<ILogger<WearableInstance>>().Object, World.LogLanguageLocalizer)
            {
                Amount = 1,
                Upgrade = level,
                BoundCharacterId = level > 0 ? CharacterId : null,
            };
            Fairy.EquipmentOptions = Enumerable.Range(1, level).Select(position => new EquipmentOptionDto
            {
                Id = Guid.NewGuid(),
                WearableInstanceId = Fairy.Id,
                Position = (byte)position,
                Level = (byte)(position == 1 ? FairyOptionRank.S : FairyOptionRank.C),
                Type = (byte)((position - 1) / 3 * 7 + (position - 1) % 3 + 1),
                Value = position * 10,
            }).ToList();
            Session.Character.Hold(Fairy, pocket, pocket == NoscorePocketType.Wear ? (short)EquipmentType.Fairy : FairySlot);
            return this;
        }

        public FairyBench WithMaterials(short amount = 100, long gold = 1_000_000)
        {
            short slot = 0;
            foreach (var (vnum, material, effect) in Items)
            {
                Session.Character.Hold(new ItemInstance(ToItem(vnum, material, effect)) { Amount = amount }, NoscorePocketType.Main, slot++);
            }

            Session.Character.Gold = gold;
            return this;
        }

        public InventoryItemInstance HoldTool(ItemEffectType effect) =>
            Session.Character.Hold(new ItemInstance(ToItem(9994, MaterialType.None, effect)) { Amount = 1 }, NoscorePocketType.Main, ToolSlot);

        public FairyBench Rolling(params double[] rolls)
        {
            var queue = new Queue<double>(rolls);
            Random.Setup(r => r.NextDouble()).Returns(() => queue.Count > 1 ? queue.Dequeue() : queue.Peek());
            return this;
        }

        public int Count(short vnum) => Session.Character.Inventory.CountItem(vnum);

        private static Item ToItem(short vnum, MaterialType material, ItemEffectType effect) =>
            new() { VNum = vnum, Type = NoscorePocketType.Main, Material = material, Effect = effect };
    }
}
