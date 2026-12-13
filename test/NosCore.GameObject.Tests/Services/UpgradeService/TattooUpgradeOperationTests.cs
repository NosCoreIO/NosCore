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
using NodaTime;
using NosCore.Algorithm.TattooUpgradeService;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.SkillService;
using NosCore.GameObject.Services.UpgradeService;
using NosCore.Packets.ClientPackets.Player;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;
using NosCore.Tests.Shared.BDD;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.UpgradeService
{
    [TestClass]
    public class TattooUpgradeOperationTests : SpecBase
    {
        private const byte Upgrade = 1;
        private const byte Removal = 2;
        private const short Plenty = 999;

        private static readonly SkillDto BearStamina =
            new() { SkillVNum = 688, SkillType = 1, Class = 27, CastId = 40 };

        private static readonly Item LoaRunicPowder = Material(2411, MaterialType.LoaRunicPowder);
        private static readonly Item MoritiusObsidian = Material(2416, MaterialType.MoritiusObsidian);
        private static readonly Item OccultBonePowder = Material(2408, MaterialType.OccultBonePowder);
        private static readonly Item Jade = Material(2410, MaterialType.Jade);
        private static readonly Item FernonMagicCrystal = Material(2474, MaterialType.FernonMagicCrystal);
        private static readonly Item SpiritKingFragment = Material(2412, MaterialType.SpiritKingFragment);
        private static readonly Item TattooRemover = Material(5799, MaterialType.TattooRemover);
        private static readonly Item SafeguardScroll =
            new() { VNum = 5815, Type = NoscorePocketType.Main, Effect = ItemEffectType.TattooSafeguardScroll };

        private static readonly Item[] Materials =
            [LoaRunicPowder, MoritiusObsidian, OccultBonePowder, Jade, FernonMagicCrystal, SpiritKingFragment];

        private TattooUpgradeOperation _operation;
        private TattooSafeguardOperation _safeguard;
        private Mock<IRandomProvider> _random;
        private IReadOnlyList<IPacket> _result = Array.Empty<IPacket>();
        private int _nextSlot;

        [TestInitialize]
        public override async Task SetupAsync()
        {
            await base.SetupAsync();
            World.Inject(new List<SkillDto> { BearStamina });
            World.Inject<IItemCatalog>(new ItemCatalog(new List<ItemDto>([.. Materials, TattooRemover, SafeguardScroll])));
            World.Inject<ITattooUpgradeService>(new TattooUpgradeService());
            World.UseReal<ISkillService, NosCore.GameObject.Services.SkillService.SkillService>();
            _random = World.Freeze<Mock<IRandomProvider>>();
            _operation = World.Create<TattooUpgradeOperation>();
            _safeguard = World.Create<TattooSafeguardOperation>();
        }

        [TestMethod]
        public async Task ASuccessRaisesTheTattooALevel()
        {
            await new Spec("A successful roll raises the tattoo to +1, stores and lists it, and spends the +0 gold and materials")
                .GivenAsync(TheCharacterWears_AtLevel_, BearStamina, (byte)0)
                .And(TheCharacterHas_Gold, 30_005L)
                .And(TheCharacterHasPlentyOfMaterials)
                .And(TheRollIs_, 79)
                .WhenAsync(Upgrading)
                .Then(TheTattooLevelShouldBe_, (byte)1)
                .AndAsync(TheStoredLevelShouldBe_, (byte)1)
                .And(TheSkillListShouldShowLevel_, (byte)1)
                .And(TheUpgradedMessageShouldName_AndLevel_, BearStamina.SkillVNum, 1)
                .And(GoldLeftShouldBe_, 5L)
                .And(MaterialsLeftShouldBe_, new int[] { Plenty - 17, Plenty - 7, Plenty - 6, Plenty, Plenty, Plenty })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMajorFailureLowersTheTattooALevel()
        {
            await new Spec("At +3 a roll past the 35% success but inside the 25% major failure drops the tattoo to +2")
                .GivenAsync(TheCharacterWears_AtLevel_, BearStamina, (byte)3)
                .And(TheCharacterHas_Gold, 230_000L)
                .And(TheCharacterHasPlentyOfMaterials)
                .And(TheRollIs_, 59)
                .WhenAsync(Upgrading)
                .Then(TheTattooLevelShouldBe_, (byte)2)
                .AndAsync(TheStoredLevelShouldBe_, (byte)2)
                .And(TheMessageShouldBe_, Game18NConstString.LevelHasBeenReducedByOne)
                .And(GoldLeftShouldBe_, 0L)
                .And(MaterialsLeftShouldBe_, new int[] { Plenty - 25, Plenty - 16, Plenty - 9, Plenty - 15, Plenty, Plenty })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFailureKeepsTheLevelButSpendsTheCost()
        {
            await new Spec("A roll past success and major failure leaves the tattoo at its level and still spends the cost")
                .GivenAsync(TheCharacterWears_AtLevel_, BearStamina, (byte)0)
                .And(TheCharacterHas_Gold, 30_000L)
                .And(TheCharacterHasPlentyOfMaterials)
                .And(TheRollIs_, 80)
                .WhenAsync(Upgrading)
                .Then(TheTattooLevelShouldBe_, (byte)0)
                .And(TheMessageShouldBe_, Game18NConstString.TattooingFailed)
                .And(GoldLeftShouldBe_, 0L)
                .And(MaterialsLeftShouldBe_, new int[] { Plenty - 17, Plenty - 7, Plenty - 6, Plenty, Plenty, Plenty })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheSixthMaterialChangesWithTheLevel()
        {
            await new Spec("From +7 the attempt takes Spirit King Fragments instead of Fernon's Magic Crystals")
                .GivenAsync(TheCharacterWears_AtLevel_, BearStamina, (byte)7)
                .And(TheCharacterHas_Gold, 960_000L)
                .And(TheCharacterHasPlentyOfMaterials)
                .And(TheRollIs_, 99)
                .WhenAsync(Upgrading)
                .Then(MaterialsLeftShouldBe_, new int[] { Plenty - 80, Plenty - 40, Plenty - 30, Plenty - 25, Plenty, Plenty - 3 })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnUpgradeNeedsTheGold()
        {
            await new Spec("Without the gold nothing is rolled or spent")
                .GivenAsync(TheCharacterWears_AtLevel_, BearStamina, (byte)0)
                .And(TheCharacterHas_Gold, 29_999L)
                .And(TheCharacterHasPlentyOfMaterials)
                .And(TheRollIs_, 0)
                .WhenAsync(Upgrading)
                .Then(TheInfoShouldBe_, Game18NConstString.NotEnoughGold)
                .And(TheTattooLevelShouldBe_, (byte)0)
                .And(GoldLeftShouldBe_, 29_999L)
                .And(MaterialsLeftShouldBe_, new int[] { Plenty, Plenty, Plenty, Plenty, Plenty, Plenty })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnUpgradeNeedsEveryMaterial()
        {
            await new Spec("Without the materials nothing is rolled or spent")
                .GivenAsync(TheCharacterWears_AtLevel_, BearStamina, (byte)0)
                .And(TheCharacterHas_Gold, 30_000L)
                .And(TheRollIs_, 0)
                .WhenAsync(Upgrading)
                .Then(TheInfoShouldBe_, Game18NConstString.NotEnoughIngredients)
                .And(TheTattooLevelShouldBe_, (byte)0)
                .And(GoldLeftShouldBe_, 30_000L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnUpgradeWaitsForEverySkillToBeReady()
        {
            await new Spec("A character whose skill is cooling down cannot upgrade a tattoo")
                .GivenAsync(TheCharacterWears_AtLevel_, BearStamina, (byte)0)
                .And(TheCharacterHas_Gold, 30_000L)
                .And(TheCharacterHasPlentyOfMaterials)
                .And(ASkillIsReadyIn_Seconds, 5)
                .WhenAsync(Upgrading)
                .Then(TheMessageShouldBe_, Game18NConstString.CantUpTattooWhileUseSkill)
                .And(TheTattooLevelShouldBe_, (byte)0)
                .And(GoldLeftShouldBe_, 30_000L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ATattooAtTheTopLevelIsNotUpgraded()
        {
            await new Spec("A +9 tattoo goes no higher and nothing is spent")
                .GivenAsync(TheCharacterWears_AtLevel_, BearStamina, (byte)9)
                .And(TheCharacterHas_Gold, 5_000_000L)
                .And(TheCharacterHasPlentyOfMaterials)
                .WhenAsync(Upgrading)
                .Then(TheTattooLevelShouldBe_, (byte)9)
                .And(GoldLeftShouldBe_, 5_000_000L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARemoverTakesTheTattooOff()
        {
            await new Spec("A Tattoo Remover takes the tattoo off, from memory and the database, and is used up")
                .GivenAsync(TheCharacterWears_AtLevel_, BearStamina, (byte)4)
                .And(TheCharacterHas_Removers, (short)2)
                .WhenAsync(Removing)
                .Then(TheCharacterShouldNotKnow_, BearStamina.SkillVNum)
                .AndAsync(TheTattooShouldNotBeStored_, BearStamina.SkillVNum)
                .And(TheRemovedMessageShouldName_, BearStamina.SkillVNum)
                .And(RemoversLeftShouldBe_, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RemovalNeedsARemover()
        {
            await new Spec("Without a Tattoo Remover the tattoo stays")
                .GivenAsync(TheCharacterWears_AtLevel_, BearStamina, (byte)4)
                .WhenAsync(Removing)
                .Then(TheInfoShouldBe_, Game18NConstString.NotEnoughIngredients)
                .And(TheTattooLevelShouldBe_, (byte)4)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RemovalWaitsForEverySkillToBeReady()
        {
            await new Spec("A character whose skill is cooling down keeps the tattoo and the remover")
                .GivenAsync(TheCharacterWears_AtLevel_, BearStamina, (byte)4)
                .And(TheCharacterHas_Removers, (short)1)
                .And(ASkillIsReadyIn_Seconds, 5)
                .WhenAsync(Removing)
                .Then(TheMessageShouldBe_, Game18NConstString.AbleToRemoveTattooWhenCooldownOff)
                .And(TheTattooLevelShouldBe_, (byte)4)
                .And(RemoversLeftShouldBe_, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASkillThatIsNotATattooIsIgnored()
        {
            await new Spec("Asking to upgrade a skill that is not a worn tattoo does nothing")
                .Given(TheCharacterHas_Gold, 30_000L)
                .And(TheCharacterHasPlentyOfMaterials)
                .WhenAsync(Upgrading)
                .Then(NothingShouldBeSent)
                .And(GoldLeftShouldBe_, 30_000L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASafeguardScrollKeepsTheLevelOnAMajorFailure()
        {
            await new Spec("At +3 a major failure in the protected window keeps the tattoo at +3 and spends one scroll with the cost")
                .GivenAsync(TheCharacterWears_AtLevel_, BearStamina, (byte)3)
                .And(TheCharacterHas_Gold, 230_000L)
                .And(TheCharacterHasPlentyOfMaterials)
                .And(TheCharacterHas_SafeguardScrolls, (short)2)
                .And(TheRollIs_, 59)
                .WhenAsync(UpgradingWithASafeguard)
                .Then(TheTattooLevelShouldBe_, (byte)3)
                .AndAsync(TheStoredLevelShouldBe_, (byte)3)
                .And(TheMessageShouldBe_, Game18NConstString.TheTattooProtectionScrollProtectedLevel)
                .And(SafeguardScrollsLeftShouldBe_, 1)
                .And(GoldLeftShouldBe_, 0L)
                .And(MaterialsLeftShouldBe_, new int[] { Plenty - 25, Plenty - 16, Plenty - 9, Plenty - 15, Plenty, Plenty })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASafeguardScrollIsSpentOnASuccessToo()
        {
            await new Spec("A successful roll in the protected window raises the tattoo and still spends the scroll")
                .GivenAsync(TheCharacterWears_AtLevel_, BearStamina, (byte)0)
                .And(TheCharacterHas_Gold, 30_000L)
                .And(TheCharacterHasPlentyOfMaterials)
                .And(TheCharacterHas_SafeguardScrolls, (short)1)
                .And(TheRollIs_, 0)
                .WhenAsync(UpgradingWithASafeguard)
                .Then(TheTattooLevelShouldBe_, (byte)1)
                .And(TheUpgradedMessageShouldName_AndLevel_, BearStamina.SkillVNum, 1)
                .And(SafeguardScrollsLeftShouldBe_, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheProtectedWindowNeedsAScroll()
        {
            await new Spec("Without a Tattoo Safeguard Scroll the protected window rolls and spends nothing")
                .GivenAsync(TheCharacterWears_AtLevel_, BearStamina, (byte)3)
                .And(TheCharacterHas_Gold, 230_000L)
                .And(TheCharacterHasPlentyOfMaterials)
                .And(TheRollIs_, 0)
                .WhenAsync(UpgradingWithASafeguard)
                .Then(TheMessageShouldBe_, Game18NConstString.NoTattooSafeScroll)
                .And(TheTattooLevelShouldBe_, (byte)3)
                .And(GoldLeftShouldBe_, 230_000L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheProtectedWindowWaitsForEverySkillToBeReady()
        {
            await new Spec("A character whose skill is cooling down keeps the scroll")
                .GivenAsync(TheCharacterWears_AtLevel_, BearStamina, (byte)0)
                .And(TheCharacterHas_Gold, 30_000L)
                .And(TheCharacterHasPlentyOfMaterials)
                .And(TheCharacterHas_SafeguardScrolls, (short)1)
                .And(ASkillIsReadyIn_Seconds, 5)
                .WhenAsync(UpgradingWithASafeguard)
                .Then(TheMessageShouldBe_, Game18NConstString.CantUpTattooWhileUseSkill)
                .And(SafeguardScrollsLeftShouldBe_, 1)
                .ExecuteAsync();
        }

        private static Item Material(short vnum, MaterialType material) =>
            new() { VNum = vnum, Type = NoscorePocketType.Etc, Material = material };

        private async Task TheCharacterWears_AtLevel_(SkillDto tattoo, byte level)
        {
            await World.Create<NosCore.GameObject.Services.SkillService.SkillService>().LearnTattooAsync(Session.Character, tattoo);
            await World.Create<NosCore.GameObject.Services.SkillService.SkillService>()
                .SetTattooLevelAsync(Session.Character.Skills[tattoo.SkillVNum], level);
        }

        private void TheCharacterHas_Gold(long gold) => Session.Character.Gold = gold;

        private void TheCharacterHasPlentyOfMaterials()
        {
            foreach (var material in Materials)
            {
                Place(material, Plenty);
            }
        }

        private void TheCharacterHas_Removers(short amount) => Place(TattooRemover, amount);

        private void TheCharacterHas_SafeguardScrolls(short amount) => Place(SafeguardScroll, amount);

        private void Place(Item item, short amount)
        {
            var inst = InventoryItemInstance.Create(new ItemInstance(item) { Amount = amount }, Session.Character.CharacterId);
            inst.Slot = (short)_nextSlot++;
            inst.Type = item.Type;
            Session.Character.InventoryService[inst.ItemInstanceId] = inst;
        }

        private void TheRollIs_(int roll) => _random.Setup(r => r.Next(0, 100)).Returns(roll);

        private void ASkillIsReadyIn_Seconds(int seconds) =>
            Session.Character.PendingResets[1] = World.Clock.GetCurrentInstant() + Duration.FromSeconds(seconds);

        private Task Upgrading() => Send(Upgrade);

        private Task Removing() => Send(Removal);

        private async Task UpgradingWithASafeguard() =>
            _result = await _safeguard.ExecuteAsync(Session, new UpgradePacket
            {
                UpgradeType = UpgradePacketType.UpgradeTattooProtected,
                InventoryType = (PocketType)3,
                Slot = BearStamina.SkillVNum,
            });

        private async Task Send(byte mode) =>
            _result = await _operation.ExecuteAsync(Session, new UpgradePacket
            {
                UpgradeType = UpgradePacketType.UpgradeTattoo,
                InventoryType = (PocketType)mode,
                Slot = BearStamina.SkillVNum,
            });

        private void TheTattooLevelShouldBe_(byte level) => Assert.AreEqual(level, Session.Character.Skills[BearStamina.SkillVNum].Level);

        private async Task TheStoredLevelShouldBe_(byte level)
        {
            var characterId = Session.Character.CharacterId;
            var row = await World.CharacterSkillDao.FirstOrDefaultAsync(s => s.CharacterId == characterId && s.SkillVNum == BearStamina.SkillVNum);
            Assert.AreEqual(level, row?.Level);
        }

        private async Task TheTattooShouldNotBeStored_(short vnum)
        {
            var characterId = Session.Character.CharacterId;
            Assert.IsNull(await World.CharacterSkillDao.FirstOrDefaultAsync(s => s.CharacterId == characterId && s.SkillVNum == vnum));
        }

        private void TheSkillListShouldShowLevel_(byte level)
        {
            var entry = _result.OfType<SkiPacket>().Single().Skills?.Single(s => s?.SkillVnum == BearStamina.SkillVNum);
            Assert.AreEqual(level, entry?.Level);
        }

        private void TheUpgradedMessageShouldName_AndLevel_(short vnum, int level)
        {
            var message = _result.OfType<MsgiPacket>().Single();
            Assert.AreEqual(Game18NConstString.TattooUpgraded, message.Message);
            Assert.AreEqual((byte)5, message.ArgumentType);
            Assert.AreEqual(vnum, message.Game18NArguments[0]);
            Assert.AreEqual(level, Convert.ToInt32(message.Game18NArguments[1]));
        }

        private void TheRemovedMessageShouldName_(short vnum)
        {
            var message = _result.OfType<MsgiPacket>().Single();
            Assert.AreEqual(Game18NConstString.TattooRemoved, message.Message);
            Assert.AreEqual(vnum, message.Game18NArguments[0]);
        }

        private void TheMessageShouldBe_(Game18NConstString message) =>
            Assert.AreEqual(message, _result.OfType<MsgiPacket>().Single().Message);

        private void TheInfoShouldBe_(Game18NConstString message) =>
            Assert.AreEqual(message, _result.OfType<InfoiPacket>().Single().Message);

        private void TheCharacterShouldNotKnow_(short vnum) => Assert.IsFalse(Session.Character.Skills.ContainsKey(vnum));

        private void GoldLeftShouldBe_(long gold) => Assert.AreEqual(gold, Session.Character.Gold);

        private void MaterialsLeftShouldBe_(int[] amounts) =>
            CollectionAssert.AreEqual(amounts, Materials.Select(m => Session.Character.InventoryService.CountItem(m.VNum)).ToArray());

        private void RemoversLeftShouldBe_(int amount) =>
            Assert.AreEqual(amount, Session.Character.InventoryService.CountItem(TattooRemover.VNum));

        private void SafeguardScrollsLeftShouldBe_(int amount) =>
            Assert.AreEqual(amount, Session.Character.InventoryService.CountItem(SafeguardScroll.VNum));

        private void NothingShouldBeSent() => Assert.AreEqual(0, _result.Count);
    }
}
