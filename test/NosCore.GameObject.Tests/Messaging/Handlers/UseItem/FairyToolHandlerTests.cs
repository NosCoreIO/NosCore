//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.UseItem;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.ClientPackets.Inventory;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Messaging.Handlers.UseItem
{
    [TestClass]
    public class FairyToolHandlerTests
    {
        private FairyBench _bench;
        private InventoryItemInstance _tool;

        [TestInitialize]
        public async Task SetupAsync() => _bench = await FairyBench.CreateAsync();

        [TestMethod]
        public async Task TheGoldenToolRemovesAnOvercharge()
        {
            _bench.WithFairy(4);
            _bench.Fairy.IsOvercharged = true;

            await UseAsync<FairyOverchargeRemovalHandler>(ItemEffectType.FairyOverchargeRemoval);

            Assert.IsFalse(_bench.Fairy.IsOvercharged);
            ToolIsSpent(true, Game18NConstString.FairyNoLongerOvercharged);
        }

        [TestMethod]
        public async Task TheGoldenToolIsKeptWhenTheFairyIsNotOvercharged()
        {
            _bench.WithFairy(4);

            await UseAsync<FairyOverchargeRemovalHandler>(ItemEffectType.FairyOverchargeRemoval);

            ToolIsSpent(false, Game18NConstString.FairyNotOvercharged);
        }

        [TestMethod]
        public async Task ARestorationShowsTheOptionItWouldRemove()
        {
            _bench.WithFairy(3);

            await UseAsync<FairyRestorationHandler>(ItemEffectType.FairyRestoration, mode: 0);

            var question = _bench.Session.LastPackets.OfType<PaCompl2Packet>().Single();
            Assert.AreEqual((30, Game18NConstString.ConfirmEffectDeletionAndLevelReduction), (question.OptionValue, question.Message));
            Assert.AreEqual((1, (short?)FairyBench.FairySlot), (((UseItemPacket)question.YesPacket.NotNull()).Mode, ((UseItemPacket)question.YesPacket.NotNull()).TargetSlot));
            Assert.AreEqual((byte)3, _bench.Fairy.Upgrade);
        }

        [TestMethod]
        public async Task ARestorationTakesALevelItsOptionTheLockAndTheOvercharge()
        {
            _bench.WithFairy(3);
            _bench.Fairy.IsOvercharged = true;
            _bench.Fairy.EquipmentOptions.NotNull()[0].IsLocked = true;

            await UseAsync<FairyRestorationHandler>(ItemEffectType.FairyRestoration, mode: 1);

            Assert.AreEqual((2, false, true), (_bench.Fairy.Upgrade, _bench.Fairy.IsOvercharged, _bench.Fairy.IsRestored));
            CollectionAssert.AreEqual(new[] { (20, false), (10, false) },
                _bench.Fairy.OptionsNewestFirst().Select(o => (o.Value, o.IsLocked)).ToArray());
            var told = _bench.Session.LastPackets.OfType<PaComplPacket>().Single();
            Assert.AreEqual((30, 2, true), (told.OptionValue, told.Level, told.Unknown));
            Assert.AreEqual(0, _bench.Count(_tool.ItemInstance.ItemVNum));
        }

        [TestMethod]
        public async Task AFairyIsNotRestoredTwiceInARow()
        {
            _bench.WithFairy(3);
            _bench.Fairy.IsRestored = true;

            await UseAsync<FairyRestorationHandler>(ItemEffectType.FairyRestoration, mode: 1);

            Assert.AreEqual((byte)3, _bench.Fairy.Upgrade);
            ToolIsSpent(false, Game18NConstString.FairyRestorationSetAlreadyUsed);
        }

        [TestMethod]
        public async Task TheResetHammerTakesEverythingFromAWornFairy()
        {
            _bench.WithFairy(5, NoscorePocketType.Wear);
            _bench.Fairy.IsOvercharged = true;

            await UseAsync<FairyResetHandler>(ItemEffectType.FairyReset, mode: 1, PocketType.Wear, (short)EquipmentType.Fairy);

            Assert.AreEqual((0, false, 0), (_bench.Fairy.Upgrade, _bench.Fairy.IsOvercharged, _bench.Fairy.EquipmentOptions.NotNull().Count));
            ToolIsSpent(true, Game18NConstString.FairyResetSuccessful);
        }

        [TestMethod]
        public async Task TheResetHammerNeedsALevel()
        {
            _bench.WithFairy(0);

            await UseAsync<FairyResetHandler>(ItemEffectType.FairyReset, mode: 1);

            ToolIsSpent(false, Game18NConstString.FairyResetHammerCannotBeUsed);
        }

        [TestMethod]
        public async Task AnEffectLockListsTheOptionsNewestFirst()
        {
            _bench.WithFairy(2);

            await UseAsync<FairyEffectLockHandler>(ItemEffectType.FairyEffectLock, mode: 1);

            var list = _bench.Session.LastPackets.OfType<PaFixPacket>().Single();
            CollectionAssert.AreEqual(new[] { 20, 10 }, list.Options.NotNull().Select(o => o.Value).ToArray());
            Assert.AreEqual(1, _bench.Count(_tool.ItemInstance.ItemVNum));
        }

        [TestMethod]
        public async Task ASecondEffectLockIsRefused()
        {
            _bench.WithFairy(2);
            _bench.Fairy.EquipmentOptions.NotNull()[0].IsLocked = true;

            await UseAsync<FairyEffectLockHandler>(ItemEffectType.FairyEffectLock, mode: 1);

            ToolIsSpent(false, Game18NConstString.CannotBeUsedAsTheItem);
        }

        [TestMethod]
        public async Task TheResetHammerAsksFirst()
        {
            _bench.WithFairy(5);

            await UseAsync<FairyResetHandler>(ItemEffectType.FairyReset, mode: 0);

            TheUseIsAskedAgainWith(Game18NConstString.ConfirmFairyResetHammerUse);
            Assert.AreEqual((byte)5, _bench.Fairy.Upgrade);
        }

        [TestMethod]
        public async Task AnEffectLockAsksFirst()
        {
            _bench.WithFairy(2);

            await UseAsync<FairyEffectLockHandler>(ItemEffectType.FairyEffectLock, mode: 0);

            TheUseIsAskedAgainWith(Game18NConstString.DoYouWantToUseThe);
            Assert.IsFalse(_bench.Session.LastPackets.OfType<PaFixPacket>().Any());
        }

        [TestMethod]
        public async Task AnEffectLockNeedsAnOption()
        {
            _bench.WithFairy(0);

            await UseAsync<FairyEffectLockHandler>(ItemEffectType.FairyEffectLock, mode: 1);

            ToolIsSpent(false, Game18NConstString.TheFairyEffectLockCannotBe);
        }

        private void TheUseIsAskedAgainWith(Game18NConstString question)
        {
            PacketAssert.AreEqual(new QnaiPacket
            {
                YesPacket = new UseItemPacket
                {
                    VisualType = VisualType.Player, VisualId = _bench.CharacterId, Type = PocketType.Main, Slot = FairyBench.ToolSlot,
                    Mode = 1, Parameter = 0, TargetType = PocketType.Equipment, TargetSlot = FairyBench.FairySlot,
                },
                Question = question,
            }, _bench.Session.LastPackets.OfType<QnaiPacket>().Single());
            Assert.AreEqual(1, _bench.Count(_tool.ItemInstance.ItemVNum));
        }

        private void ToolIsSpent(bool spent, Game18NConstString message)
        {
            Assert.AreEqual(spent ? 0 : 1, _bench.Count(_tool.ItemInstance.ItemVNum));
            Assert.AreEqual(message, _bench.Session.LastPackets.OfType<MsgiPacket>().Single().Message);
        }

        private Task UseAsync<T>(ItemEffectType effect, short mode = 1, PocketType pocket = PocketType.Equipment, short slot = FairyBench.FairySlot)
            where T : class
        {
            _tool = _bench.HoldTool(effect);
            return _bench.World.Create<T>().HandleRoutedAsync(new ItemUsedEvent(_bench.Session, _tool, new UseItemPacket
            {
                VisualType = VisualType.Player, VisualId = _bench.CharacterId, Type = PocketType.Main, Slot = FairyBench.ToolSlot,
                Mode = mode, TargetType = pocket, TargetSlot = slot,
            }));
        }
    }
}
