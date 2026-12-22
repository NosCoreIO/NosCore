//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Moq;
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
    // A character with a runeable piece in the first equipment slot, and the carving materials and tools as items.
    public sealed class RuneBench
    {
        public const short GearSlot = 0;
        public const short GearVNum = 4950;
        public const short AnvilVNum = 5811;
        public const short ToolSlot = 40;

        private static readonly MaterialType[] Materials =
        [
            MaterialType.LoaRunicPowder, MaterialType.MoritiusObsidian, MaterialType.BlackTitaniumBar, MaterialType.MagicDivineCrystal,
            MaterialType.BeastKingHornFragment, MaterialType.BelialRunestone, MaterialType.PaimonShadowSliver, MaterialType.PaimonSoulSliver,
            MaterialType.DragonGem, MaterialType.RunicDragonPowder, MaterialType.Dratanium, MaterialType.IceDragonEnergy,
            MaterialType.FireDragonEnergy, MaterialType.MoonlightDragonEnergy, MaterialType.SkyDragonEnergy,
            MaterialType.AncientDragonRunestone, MaterialType.CorruptedCelestialSpireFragment, MaterialType.RuneRemovalHammer,
            MaterialType.PremiumFortuneRuneScroll, MaterialType.FortuneRuneScroll, MaterialType.PremiumRuneScroll,
        ];

        private static readonly Dictionary<MaterialType, ItemEffectType> ScrollEffects = new()
        {
            [MaterialType.PremiumFortuneRuneScroll] = ItemEffectType.PremiumFortuneRuneScroll,
            [MaterialType.FortuneRuneScroll] = ItemEffectType.FortuneRuneScroll,
            [MaterialType.PremiumRuneScroll] = ItemEffectType.PremiumRuneScroll,
        };

        private WearableInstance? _gear;

        private RuneBench(TestWorld world, ClientSession session)
        {
            World = world;
            Session = session;
            Random = world.Freeze<Mock<IRandomProvider>>();
            world.Inject<IItemCatalog>(new ItemCatalog(
                Materials.Select(m => (ItemDto)ToItem(m)).Append(ToItem(AnvilVNum, ItemEffectType.RuneRepairAnvil)).ToList()));
        }

        public TestWorld World { get; }
        public ClientSession Session { get; }
        public Mock<IRandomProvider> Random { get; }
        public WearableInstance Gear => _gear.NotNull();
        public long CharacterId => Session.Character.CharacterId;

        public static async Task<RuneBench> CreateAsync()
        {
            var world = await TestWorld.CreateAsync();
            return new RuneBench(world, await world.CreateSessionAsync());
        }

        public RuneBench WithGear(EquipmentType slot = EquipmentType.MainWeapon, byte level = 90, bool isHeroic = false,
            params CarvedRune[] runes)
        {
            _gear = new WearableInstance(new Item
            {
                VNum = GearVNum, Type = NoscorePocketType.Equipment, EquipmentSlot = slot, LevelMinimum = level, IsHeroic = isHeroic,
                ItemType = slot == EquipmentType.Armor ? ItemType.Armor : ItemType.Weapon,
            }, new Mock<ILogger<WearableInstance>>().Object, World.LogLanguageLocalizer)
            {
                Amount = 1,
                Runes = runes.Length == 0 ? null : [.. runes],
                BoundCharacterId = runes.Length == 0 ? null : CharacterId,
            };
            Session.Character.Hold(Gear, NoscorePocketType.Equipment, GearSlot);
            return this;
        }

        public RuneBench WithMaterials(short amount = 100, long gold = 100_000_000)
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
            Session.Character.Hold(new ItemInstance(ToItem(9771, effect)) { Amount = 1 }, NoscorePocketType.Main, ToolSlot);

        public RuneBench Rolling(params double[] rolls)
        {
            var queue = new Queue<double>(rolls);
            Random.Setup(r => r.NextDouble()).Returns(() => queue.Count > 1 ? queue.Dequeue() : queue.Peek());
            return this;
        }

        public int Count(MaterialType material) => Session.Character.Inventory.CountItem(i => i.Item.Material == material);

        private static Item ToItem(MaterialType material) => new()
        {
            VNum = (short)(3000 + (int)material), Type = NoscorePocketType.Main, Material = material,
            Effect = ScrollEffects.GetValueOrDefault(material, ItemEffectType.NoEffect)
        };

        private static Item ToItem(short vnum, ItemEffectType effect) => new() { VNum = vnum, Type = NoscorePocketType.Main, Effect = effect };
    }
}
