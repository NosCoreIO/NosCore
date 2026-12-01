//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Services.FairyBeadService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.Enumerations;
using NosCore.Tests.Shared;
using NosCore.Tests.Shared.BDD;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.FairyBeadService
{
    [TestClass]
    public class FairyBeadServiceTests : SpecBase
    {
        private const short FairyBeadVNum = 4194;
        private const short HolderVNum = 4195;
        private const short FairyVNum = 274;
        private const short BeadSlot = 1;
        private const short FairySlot = 0;

        private InventoryItemInstance? _bead;
        private FairyStored? _stored;
        private WearableInstance? _takenOut;
        private Exception? _error;

        [TestInitialize]
        public override async Task SetupAsync()
        {
            DefaultItems.Add(new Item
            {
                Type = NoscorePocketType.Equipment, VNum = FairyBeadVNum, ItemType = ItemType.Box, ItemSubType = 5,
                Effect = ItemEffectType.Holder, EffectValue = (int)HolderEffectValue.Fairy
            });
            DefaultItems.Add(new Item
            {
                Type = NoscorePocketType.Equipment, VNum = HolderVNum, ItemType = ItemType.Box,
                Effect = ItemEffectType.Holder, EffectValue = (int)HolderEffectValue.SpecialistCard
            });
            DefaultItems.Add(new Item
            {
                Type = NoscorePocketType.Equipment, VNum = FairyVNum, ItemType = ItemType.Jewelery,
                EquipmentSlot = EquipmentType.Fairy, ElementRate = 10
            });
            await base.SetupAsync();
            World.Inject<IItemGenerationService>(ItemProvider);
        }

        [TestMethod]
        public async Task AFairyGoesIntoTheBeadWithItsBond()
        {
            await new Spec("Storing a fairy keeps its level and the character it is bound to")
                .Given(A_InTheBeadSlot, FairyBeadVNum)
                .And(ABoundFairyAt_Percent, (short)40)
                .When(StoringTheFairyFrom_, NoscorePocketType.Equipment)
                .Then(TheBeadKeepsTheFairyAt_Percent, (short)40)
                .And(TheBeadKeepsTheBond)
                .And(TheFairyIsGoneFromTheBag)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task NothingIsStoredInAShop()
        {
            await new Spec("A character running a shop cannot put a fairy in a bead")
                .Given(A_InTheBeadSlot, FairyBeadVNum)
                .And(ABoundFairyAt_Percent, (short)40)
                .And(TheCharacterIsInAShop)
                .When(StoringTheFairyFrom_, NoscorePocketType.Equipment)
                .Then(NothingIsStored)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task OnlyTheEquipmentPocketHoldsTheFairy()
        {
            await new Spec("A fairy slot named in another pocket is refused")
                .Given(A_InTheBeadSlot, FairyBeadVNum)
                .And(ABoundFairyAt_Percent, (short)40)
                .When(StoringTheFairyFrom_, NoscorePocketType.Main)
                .Then(NothingIsStored)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnotherKindOfBeadTakesNoFairy()
        {
            await new Spec("A specialist holder does not take a fairy")
                .Given(A_InTheBeadSlot, HolderVNum)
                .And(ABoundFairyAt_Percent, (short)40)
                .When(StoringTheFairyFrom_, NoscorePocketType.Equipment)
                .Then(NothingIsStored)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFairyBeadIsRecognised()
        {
            await new Spec("Only a holder whose value is the fairy is a fairy bead")
                .Given(A_InTheBeadSlot, FairyBeadVNum)
                .Then(TheBeadIs_AFairyBead, true)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASpecialistHolderIsNotAFairyBead()
        {
            await new Spec("A specialist holder is not a fairy bead")
                .Given(A_InTheBeadSlot, HolderVNum)
                .Then(TheBeadIs_AFairyBead, false)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TakingOutGivesTheKeptFairyAndLeavesTheBead()
        {
            await new Spec("Taking a fairy out gives a new fairy with the kept level and bond and leaves the bead as it was")
                .Given(A_InTheBeadSlot, FairyBeadVNum)
                .And(TheBeadKeepsABoundFairyAt_Percent, (short)25)
                .When(TakingTheFairyOut)
                .Then(TheFairyTakenOutIsAt_Percent, (short)25)
                .And(TheFairyTakenOutKeepsTheBond)
                .And(TheBeadKeepsTheFairyAt_Percent, (short)25)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnEmptyBeadHasNothingToTakeOut()
        {
            await new Spec("Taking a fairy out of an empty bead is an error")
                .Given(A_InTheBeadSlot, FairyBeadVNum)
                .When(TakingTheFairyOut)
                .Then(TakingOutFailed)
                .ExecuteAsync();
        }

        private void A_InTheBeadSlot(short vnum) =>
            _bead = Session.Character.InventoryService.AddItemToPocket(
                InventoryItemInstance.Create(ItemProvider.Create(vnum, 1), Session.Character.CharacterId),
                NoscorePocketType.Equipment, BeadSlot).NotNull().Single();

        private void ABoundFairyAt_Percent(short elementRate)
        {
            var fairy = (WearableInstance)ItemProvider.Create(FairyVNum, 1);
            fairy.ElementRate = elementRate;
            fairy.BoundCharacterId = Session.Character.CharacterId;
            Session.Character.InventoryService.AddItemToPocket(
                InventoryItemInstance.Create(fairy, Session.Character.CharacterId),
                NoscorePocketType.Equipment, FairySlot);
        }

        private void TheBeadKeepsABoundFairyAt_Percent(short elementRate)
        {
            Bead().HoldingVNum = FairyVNum;
            Bead().ElementRate = elementRate;
            Bead().BoundCharacterId = Session.Character.CharacterId;
        }

        private void TheCharacterIsInAShop() => Session.Character.InShop = true;

        private void StoringTheFairyFrom_(NoscorePocketType pocket) =>
            _stored = World.Create<GameObject.Services.FairyBeadService.FairyBeadService>()
                .Store(Session.Character, BeadSlot, pocket, FairySlot);

        private void TakingTheFairyOut()
        {
            try
            {
                _takenOut = World.Create<GameObject.Services.FairyBeadService.FairyBeadService>().TakeOut(Bead());
            }
            catch (InvalidOperationException e)
            {
                _error = e;
            }
        }

        private BoxInstance Bead() => (BoxInstance)_bead.NotNull().ItemInstance;

        private void TheBeadKeepsTheFairyAt_Percent(short elementRate)
        {
            Assert.AreEqual(FairyVNum, Bead().HoldingVNum);
            Assert.AreEqual(elementRate, Bead().ElementRate);
        }

        private void TheBeadKeepsTheBond() => Assert.AreEqual(Session.Character.CharacterId, Bead().BoundCharacterId);

        private void TheFairyIsGoneFromTheBag()
        {
            Assert.IsNotNull(_stored);
            Assert.IsNull(_stored.Remaining);
            Assert.IsFalse(Session.Character.InventoryService.Values.Any(i => i.ItemInstance.ItemVNum == FairyVNum));
        }

        private void NothingIsStored()
        {
            Assert.IsNull(_stored);
            Assert.IsNull(Bead().HoldingVNum);
            Assert.IsTrue(Session.Character.InventoryService.Values.Any(i => i.ItemInstance.ItemVNum == FairyVNum));
        }

        private void TheBeadIs_AFairyBead(bool expected) =>
            Assert.AreEqual(expected, World.Create<GameObject.Services.FairyBeadService.FairyBeadService>()
                .IsFairyBead(Bead()));

        private void TheFairyTakenOutIsAt_Percent(short elementRate)
        {
            Assert.AreEqual(FairyVNum, _takenOut.NotNull().ItemVNum);
            Assert.AreEqual(elementRate, _takenOut.NotNull().ElementRate);
        }

        private void TheFairyTakenOutKeepsTheBond() =>
            Assert.AreEqual(Session.Character.CharacterId, _takenOut.NotNull().BoundCharacterId);

        private void TakingOutFailed()
        {
            Assert.IsNotNull(_error);
            Assert.IsNull(_takenOut);
        }
    }
}
