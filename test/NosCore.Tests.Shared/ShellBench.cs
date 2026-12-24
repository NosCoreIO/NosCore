//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Moq;
using NosCore.Shared.Enumerations;
using NosCore.Algorithm.RuneCarvingService;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.Enumerations;
using Microsoft.Extensions.Logging;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.Tests.Shared
{
    // A character with a shelled piece in the first equipment slot, and the shell upgrade materials and tools as items.
    public sealed class ShellBench
    {
        public const short GearSlot = 0;
        public const short GearVNum = 4950;
        public const short ToolSlot = 40;

        private static readonly MaterialType[] Materials =
        [
            MaterialType.SimpleShellPowder, MaterialType.ShellPowder, MaterialType.ImprovedShellPowder, MaterialType.LegendaryShellPowder,
            MaterialType.ShellStabiliser, MaterialType.ShellProtectionScroll, MaterialType.PowerfulShellProtectionScroll,
            MaterialType.DivineShellUpgradeScroll, MaterialType.ShellEngravingPen,
        ];

        private WearableInstance? _gear;

        private ShellBench(TestWorld world, ClientSession session)
        {
            World = world;
            Session = session;
            Random = world.Freeze<Mock<IRandomProvider>>();
            world.Inject<IItemCatalog>(new ItemCatalog(
                Materials.Select(m => (ItemDto)ToItem(m)).ToList()));
        }

        public TestWorld World { get; }
        public ClientSession Session { get; }
        public Mock<IRandomProvider> Random { get; }
        public WearableInstance Gear => _gear.NotNull();
        public long CharacterId => Session.Character.CharacterId;

        public static async Task<ShellBench> CreateAsync()
        {
            var world = await TestWorld.CreateAsync();
            return new ShellBench(world, await world.CreateSessionAsync());
        }

        public ShellBench WithGear(WeaponShellOptionType[] upgrades, bool isHeroic = true, params EquipmentOptionDto[] options)
        {
            _gear = new WearableInstance(new Item
            {
                VNum = GearVNum, Type = NoscorePocketType.Equipment, EquipmentSlot = EquipmentType.MainWeapon, IsHeroic = isHeroic,
                ItemType = ItemType.Weapon,
            }, new Mock<ILogger<WearableInstance>>().Object, World.LogLanguageLocalizer)
            {
                Amount = 1,
                EquipmentOptions = [.. options],
                ShellUpgrades = [.. upgrades.Select(u => (short)u)],
            };
            Session.Character.Hold(Gear, NoscorePocketType.Equipment, GearSlot);
            return this;
        }

        public ShellBench WithMaterials(short amount = 100, long gold = 100_000_000)
        {
            short slot = 0;
            foreach (var material in Materials)
            {
                Session.Character.Hold(new ItemInstance(ToItem(material)) { Amount = amount }, NoscorePocketType.Main, slot++);
            }

            Session.Character.Gold = gold;
            return this;
        }

        public InventoryItemInstance HoldTool(ItemEffectType effect) =>
            Session.Character.Hold(new ItemInstance(ToItem(13447, effect)) { Amount = 1 }, NoscorePocketType.Main, ToolSlot);

        public ShellBench Rolling(params double[] rolls)
        {
            var queue = new Queue<double>(rolls);
            Random.Setup(r => r.NextDouble()).Returns(() => queue.Count > 1 ? queue.Dequeue() : queue.Peek());
            return this;
        }

        public int Count(MaterialType material) => Session.Character.Inventory.CountItem(i => i.Item.Material == material);

        private static Item ToItem(MaterialType material) => new()
        {
            VNum = (short)(3000 + (int)material), Type = NoscorePocketType.Main, Material = material,
        };

        private static Item ToItem(short vnum, ItemEffectType effect) => new() { VNum = vnum, Type = NoscorePocketType.Main, Effect = effect };
    }
}
