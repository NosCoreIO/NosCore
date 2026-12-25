//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Algorithm.SpUpgradeService;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.FamilyService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.NpcDialogService;
using NosCore.GameObject.Services.UpgradeService;
using NosCore.Packets.ClientPackets.Player;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using NosCore.Tests.Shared.BDD;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.UpgradeService
{
    [TestClass]
    public class DivineSpUpgradeOperationTests : SpecBase
    {
        private const short DivineScroll = 13873;
        private const byte ScrollLevel = 14;

        private static readonly MaterialType[] Materials =
            [MaterialType.AngelsFeather, MaterialType.FullMoonCrystal, MaterialType.GreenSoul, MaterialType.RedSoul, MaterialType.BlueSoul,
                MaterialType.DragonSkin, MaterialType.DragonBlood, MaterialType.DragonHeart];

        private DivineSpUpgradeOperation _operation;
        private SpecialistInstance _card;
        private IReadOnlyList<IPacket> _result = Array.Empty<IPacket>();

        [TestInitialize]
        public override async Task SetupAsync()
        {
            await base.SetupAsync();
            var random = new Mock<IRandomProvider>();
            random.Setup(r => r.NextDouble()).Returns(0.0);
            var catalog = new ItemCatalog([Scroll(), .. Materials.Select(MaterialItem)]);
            _operation = new DivineSpUpgradeOperation(World.InventoryService, random.Object, World.ActionLog.Object,
                new SpUpgradeService(), catalog, Mock.Of<IUpgradeAnnouncementService>(), Mock.Of<IFamilyLogService>());
            CharacterHasGold(100_000_000);
        }

        [TestMethod]
        public async Task TheWorstRollStillRaisesTheCard()
        {
            await new Spec("The divine scroll makes the upgrade from its own level certain")
                .Given(ACardAt_, ScrollLevel)
                .And(TheScrollIsUsed)
                .WhenAsync(Upgrading)
                .Then(TheCardShouldBeAt_, (byte)(ScrollLevel + 1))
                .And(ScrollsLeftShouldBe_, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACardOfAnotherLevelIsRefused()
        {
            await new Spec("A card of another level is refused with the level the scroll is for, and the scroll is kept")
                .Given(ACardAt_, (byte)(ScrollLevel - 1))
                .And(TheScrollIsUsed)
                .WhenAsync(Upgrading)
                .Then(TheRefusalShouldNameTheScrollsLevel)
                .And(TheCardShouldBeAt_, (byte)(ScrollLevel - 1))
                .And(ScrollsLeftShouldBe_, 1)
                .ExecuteAsync();
        }

        private void ACardAt_(byte upgrade)
        {
            _card = new SpecialistInstance(new Item
            {
                VNum = 901, Type = NoscorePocketType.Equipment, ItemType = ItemType.Specialist,
                EquipmentSlot = EquipmentType.Sp, Morph = 1, ItemSubType = 1,
            })
            {
                Amount = 1,
                Upgrade = upgrade,
                SpLevel = 99,
            };
            Session.Character.Hold(_card, NoscorePocketType.Equipment, 0);
            foreach (var (item, slot) in Materials.Select((m, i) => (MaterialItem(m), (short)(i + 1))))
            {
                Session.Character.Hold(new ItemInstance(item) { Amount = 999 }, NoscorePocketType.Main, slot);
            }
        }

        private void TheScrollIsUsed()
        {
            var scroll = Scroll();
            Session.Character.Hold(new ItemInstance(scroll) { Amount = 1 }, NoscorePocketType.Main, 0);
            World.NpcDialogService.OpenRemotely(Session.Character, NpcDialogWindow.UpgradeScroll, (byte)_operation.Kind, scroll);
        }

        private async Task Upgrading() => _result = await _operation.ExecuteAsync(Session, new UpgradePacket
        {
            UpgradeType = _operation.Kind,
            InventoryType = PocketType.Equipment,
            Slot = 0,
        });

        private void TheCardShouldBeAt_(byte upgrade) => Assert.AreEqual(upgrade, _card.Upgrade);

        private void ScrollsLeftShouldBe_(int amount) =>
            Assert.AreEqual(amount, Session.Character.Inventory.CountItem(DivineScroll));

        private void TheRefusalShouldNameTheScrollsLevel()
        {
            var refusal = _result.OfType<SayiPacket>().Single();
            Assert.AreEqual(Game18NConstString.CanUpgradeSpecialistCardsOfLevel, refusal.Message);
            Assert.AreEqual((int)ScrollLevel, refusal.Game18NArguments[0]);
        }

        private static Item Scroll() => new()
        {
            VNum = DivineScroll, Type = NoscorePocketType.Main,
            Effect = ItemEffectType.DivineSpUpgradeScroll, EffectValue = ScrollLevel,
        };

        private static Item MaterialItem(MaterialType material) =>
            new() { VNum = UpgradeMaterials.VNum(material), Type = NoscorePocketType.Main, Material = material };
    }
}
