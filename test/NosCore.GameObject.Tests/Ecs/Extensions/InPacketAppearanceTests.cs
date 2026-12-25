//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs.Lifecycles;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.GameObject.Services.FamilyService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Ecs.Extensions
{
    [TestClass]
    public class InPacketAppearanceTests
    {
        private TestWorld World;
        private ClientSession _session;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
        }

        [TestMethod]
        public void ATransformedPlayerShowsTheSpecialistAndItsWings()
        {
            _session.Character.Transform();
            _session.Character.Morph = 3;
            _session.Character.MorphUpgrade = 7;
            _session.Character.MorphDesign = 2;

            var sub = _session.Character.GenerateIn().InCharacterSubPacket.NotNull();

            Assert.AreEqual((short)3, sub.Morph);
            Assert.AreEqual((byte)7, sub.MorphUpgrade);
            Assert.AreEqual((byte)2, sub.MorphUpgrade2);
        }

        [TestMethod]
        public void ThePlayersShownTitleIsInTheMapEntry()
        {
            _session.Character.Titles = new List<TitleDto>
            {
                new() { TitleType = 9301, Visible = false, Active = true },
                new() { TitleType = 9300, Visible = true, Active = false },
            };

            var sub = _session.Character.GenerateIn().InCharacterSubPacket.NotNull();

            Assert.AreEqual((short)9300, sub.Title);
        }

        [TestMethod]
        public void AnUntransformedPlayerShowsNoMorph()
        {
            _session.Character.Morph = 3;
            _session.Character.MorphUpgrade = 7;
            _session.Character.MorphDesign = 2;

            var sub = _session.Character.GenerateIn().InCharacterSubPacket.NotNull();

            Assert.AreEqual((short)0, sub.Morph);
            Assert.AreEqual((byte)0, sub.MorphUpgrade);
            Assert.AreEqual((byte)0, sub.MorphUpgrade2);
        }

        [TestMethod]
        public void ARiderShowsTheMountToNewcomersAndInTheirOwnMapEntry()
        {
            _session.Character.Mount();
            _session.Character.Morph = 2369;

            var sub = _session.Character.GenerateIn().InCharacterSubPacket.NotNull();
            var cInfo = _session.Character.GenerateCInfo();

            Assert.AreEqual((short)2369, sub.Morph);
            Assert.AreEqual((short)2369, cInfo.Morph);
        }

        [TestMethod]
        public void AMonsterFormIsShownToNewcomersAndInTheCModeAfterTheOwnMapEntry()
        {
            _session.Character.TakeMonsterForm(1000446);

            var sub = _session.Character.GenerateIn().InCharacterSubPacket.NotNull();
            var cInfo = _session.Character.GenerateCInfo();
            var cMode = _session.Character.GenerateCMode();

            Assert.AreEqual(1000446, sub.Morph);
            Assert.AreEqual(1000446, cMode.Morph);
            Assert.AreEqual((short)0, cInfo.Morph);
        }

        [TestMethod]
        public void AWornWingSkinStaysOnWhenTheLookChanges()
        {
            var wings = new Item { Type = NoscorePocketType.Equipment, EquipmentSlot = EquipmentType.WingSkin, Morph = 7551 };
            _session.Character.Hold(
                new WearableInstance(wings, new Mock<ILogger<WearableInstance>>().Object, World.LogLanguageLocalizer),
                NoscorePocketType.Wear, (short)EquipmentType.WingSkin);

            Assert.AreEqual((short)7551, _session.Character.GenerateCMode().MorphSkin);
        }

        [TestMethod]
        public void AWornMiniPetIsListedInTheCharacterWindow()
        {
            var pet = new Item { VNum = 8589, Type = NoscorePocketType.Equipment, EquipmentSlot = EquipmentType.MiniPet };
            _session.Character.Hold(
                new WearableInstance(pet, new Mock<ILogger<WearableInstance>>().Object, World.LogLanguageLocalizer) { ItemVNum = 8589 },
                NoscorePocketType.Wear, (short)EquipmentType.MiniPet);

            Assert.AreEqual((short)8589, _session.Character.GenerateEquipment().MiniPet?.VNum);
        }

        [TestMethod]
        public void TheFamilysLevelIsShownInTheMapEntryAndToNewcomers()
        {
            _session.Character.Family = new Family { FamilyId = 1, Name = "Testers", FamilyLevel = 7 };

            var sub = _session.Character.GenerateIn().InCharacterSubPacket.NotNull();
            var cInfo = _session.Character.GenerateCInfo();

            Assert.AreEqual((byte)7, sub.FamilyLevel);
            Assert.AreEqual((byte)7, cInfo.FamilyLevel);
        }

        [TestMethod]
        public void AHiddenPlayerStillSeesThemselfHiddenOnTheNextMap()
        {
            _session.Character.Invisible = true;

            Assert.IsTrue(_session.Character.GenerateCInfo().Invisible);
        }

        [TestMethod]
        public void TheInfoCardShowsTheSpecialistOnlyWhileTransformed()
        {
            _session.Character.Morph = 3;
            var untransformed = _session.Character.GenerateReqInfo(World.GameLanguageLocalizer, RegionType.EN);
            _session.Character.Transform();
            var transformed = _session.Character.GenerateReqInfo(World.GameLanguageLocalizer, RegionType.EN);

            Assert.AreEqual(0L, untransformed.Morph);
            Assert.AreEqual(3L, transformed.Morph);
        }

        [TestMethod]
        public void AWornFairyIsShown()
        {
            var fairy = World.InventoryService
                .AddItemToPocket(_session.Character, InventoryItemInstance.Create(World.GenerateItemProvider().Create(2, 1), _session.Character.CharacterId)).NotNull()
                .First();
            fairy.Type = NoscorePocketType.Wear;
            fairy.Slot = (byte)EquipmentType.Fairy;

            var sub = _session.Character.GenerateIn().InCharacterSubPacket.NotNull();

            Assert.AreEqual((byte)4, sub.Fairy);
            Assert.AreEqual((byte)fairy.ItemInstance.Item.Element, sub.FairyElement);
            Assert.AreEqual((byte)fairy.ItemInstance.Item.Morph, sub.FairyMorph);
        }
    }
}
