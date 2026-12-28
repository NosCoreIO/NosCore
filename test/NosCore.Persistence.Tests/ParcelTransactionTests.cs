//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Core;
using NosCore.Data.Dto;
using NosCore.GameObject.InterChannelCommunication.Hubs.AuthHub;
using NosCore.GameObject.Networking.ClientSession.DisconnectHandlers;
using NosCore.GameObject.Services.ChannelService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.Packets.Enumerations;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.Instances.Abstractions;
using NosCore.GameObject.InterChannelCommunication.Hubs.MailHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.CharacterService.Parts;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.MailService;
using NosCore.GameObject.Services.SaveService;
using NosCore.GameObject.Services.ShellOptionService;
using NosCore.Tests.Shared;
using SpecLight;
using Entities = NosCore.Database.Entities;

namespace NosCore.Persistence.Tests
{
    [TestClass]
    public class ParcelTransactionTests
    {
        private const short Potion = 1012;
        private const short Weapon = 1;
        private const short FairyBead = 4194;
        private const short Sent = 5;

        private PostgresDatabase _database;
        private TestWorld World;
        private ClientSession Player;
        private ParcelPostService Post;
        private ParcelRegistry Boxes;
        private ParcelClaimOutcome Outcome;

        [TestInitialize]
        public async Task SetupAsync()
        {
            _database = await PostgresDatabase.CreateAsync();
            World = await TestWorld.CreateAsync(_database);
            World.UseReal<IShellOptionService, ShellOptionService>();
            World.Inject<IEnumerable<ICharacterPart>>([World.Create<InventoryPart>()]);
            World.Inject<ISaveService>(World.Create<SaveService>());
            World.Inject<IItemCatalog>(new ItemCatalog(World.ItemList));
            World.ChannelHub.Setup(c => c.GetCommunicationChannels()).ReturnsAsync([]);
            World.Freeze<Mock<IPubSubHub>>().Setup(p => p.GetSubscribersAsync()).ReturnsAsync([]);
            Boxes = World.Create<ParcelRegistry>();
            World.Inject<IParcelRegistry>(Boxes);
            World.Inject<IMailHub>(new MailHub(World.Create<MailService>()));
            Player = await World.CreateSessionAsync();
            Player.Character.Inventory.Clear();
            Post = World.Create<ParcelPostService>();
        }

        [TestCleanup]
        public async Task CleanupAsync()
        {
            if (_database is { } database)
            {
                await database.DisposeAsync();
            }
        }

        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public async Task AFailedMoveKeepsThePrizeButDoesNotRefundItemsStillInTheBag(bool refund)
        {
            TheBagAlreadyHoldsPotions();
            var saves = World.Create<ISaveService>();
            Assert.IsTrue(await saves.SaveAsync(Player));
            await TheStoredBagHolds_(Sent);
            World.InventoryService.RemoveItemAmountByVNum(Player.Character, Potion, Sent);
            TheBagHolds_(0);

            // Send the same item as a refund or a prize while the transfer is writing.
            Player.Account.PlaySessionId = Guid.NewGuid();
            World.Inject<IParcelPostService>(Post);
            var transfer = new Mock<ISaveService>();
            transfer.Setup(s => s.SaveAsync(Player)).Returns(async () =>
            {
                var item = World.GenerateItemProvider().Create(Potion, Sent);
                var delivery = World.Create<ItemDeliveryService>();
                await World.GetBaseMap(1).Executor.RunAsync(() => refund
                    ? delivery.RefundEntryAsync(Player.Character, item)
                    : delivery.GiveAsync(Player.Character, item));
                await using var context = _database.CreateContext();
                Assert.AreEqual(refund ? 0 : 1, await context.Set<Entities.Mail>().CountAsync(m => !m.IsSenderCopy));
                Assert.AreEqual(refund, Post.Held.Single().StoredMailId == null);
                return false;
            });
            World.Inject(transfer.Object);
            World.Inject(new Channel { ClientName = "world", Host = "127.0.0.1", Port = 1337 });
            World.Freeze<Mock<IAuthHub>>().Setup(h => h.ReserveChannelChangeAsync(Player.Account.Name, It.IsAny<List<long>>(),
                Player.SessionId, It.IsAny<bool>(), It.IsAny<bool>(), It.IsAny<Guid>())).ReturnsAsync(2);
            Assert.IsFalse(await World.Create<ChannelService>().MoveToMapAsync(Player,
                new ChannelInfo { Id = 2, Host = "127.0.0.1", Port = 1338 }, ItModeType.ShipToAct4, 1, 2, 2));

            TheCharacterCannotBeSaved();
            await Post.RetryAsync();
            Assert.IsFalse(await saves.SaveAsync(Player));
            await TheStoredBoxHolds_(refund ? 0 : 1);
            Assert.AreEqual(1, await Post.CountAsync(Player.Character.CharacterId));
            World.SessionRegistry.Unregister(Player.ConnectedChannel.Id);
            Assert.AreEqual(refund ? 0 : 1, await Post.CountAsync(Player.Character.CharacterId));
            await Post.RetryAsync(storageOnly: true);
            await Post.RetryAsync();

            await TheStoredBagHolds_(Sent);
            await TheStoredBoxHolds_(refund ? 0 : 1);
            Assert.AreEqual(refund ? 0 : 1, await Post.CountAsync(Player.Character.CharacterId));
            Assert.IsEmpty(Post.Held);
        }

        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public async Task OnlyASaveAfterTheTimeSpaceChargeConfirmsTheRefund(bool paid)
        {
            TheBagAlreadyHoldsPotions();
            var saves = World.Create<ISaveService>();
            Assert.IsTrue(await saves.SaveAsync(Player));
            var script = new Mock<IInstanceScript>();
            script.SetupGet(s => s.Definition).Returns(new ScriptedInstanceDefinition { RequiredItems = [new InstanceGift(Potion, Sent)] });
            var entrance = new ScriptedInstance { Logic = script.Object };
            await Player.Character.TakeRequiredItemsAsync(World.InventoryService, entrance);
            TheBagHolds_(0);
            if (paid)
            {
                await saves.SaveIfLiveAsync(Player);
            }

            await TheStoredBagHolds_(paid ? 0 : Sent);
            TheCharacterCannotBeSaved();
            Player.Character.IsDisconnecting = true;
            World.Inject<IParcelPostService>(Post);
            await World.Create<ItemDeliveryService>().RefundEntryAsync(Player.Character, World.GenerateItemProvider().Create(Potion, Sent));
            Assert.IsFalse(await saves.SaveAsync(Player));
            World.SessionRegistry.Unregister(Player.ConnectedChannel.Id);
            await Post.RetryAsync(storageOnly: true);
            await Post.RetryAsync();
            await TheStoredBagHolds_(paid ? 0 : Sent);
            await using var context = _database.CreateContext();
            Assert.AreEqual(paid ? 1 : 0, await context.Set<Entities.Mail>().CountAsync(m => !m.IsSenderCopy));
            Assert.IsEmpty(Post.Held);
        }

        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public async Task APeriodicSaveCoversAnEarlierUnsentRefund(bool entry)
        {
            TheBagAlreadyHoldsPotions();
            var saves = World.Create<ISaveService>();
            Assert.IsTrue(await saves.SaveAsync(Player));
            var source = Player.Character.Inventory.Values.Single();
            var script = new Mock<IInstanceScript>();
            var entrance = new ScriptedInstance { Logic = script.Object };
            var bag = new Mock<IInventoryService>();
            bag.Setup(b => b.RestoreConsumed(It.IsAny<InventoryHolder>(), source, Sent)).Returns(([], Sent));
            var delivery = new ItemDeliveryService(bag.Object, Post, World.WorldConfiguration);
            TheCharacterCannotBeSaved();
            if (entry)
            {
                script.SetupGet(s => s.Definition).Returns(new ScriptedInstanceDefinition { RequiredItems = [new InstanceGift(Potion, Sent)] });
                await Player.Character.TakeRequiredItemsAsync(World.InventoryService, entrance);
                Player.Character.IsDisconnecting = true;
                await delivery.RefundEntryAsync(Player.Character, World.GenerateItemProvider().Create(Potion, Sent));
                Player.Character.IsDisconnecting = false;
                script.SetupGet(s => s.Definition).Returns(new ScriptedInstanceDefinition());
                await Player.Character.TakeRequiredItemsAsync(World.InventoryService, entrance);
            }
            else
            {
                Assert.IsTrue(Player.Character.Inventory.TryConsume(source, Sent));
                await delivery.ReturnConsumedAsync(Player.Character, source, Sent);
            }

            Assert.AreEqual(1, Post.Held.Count);
            TheCharacterCanBeSavedAgain();
            await saves.SaveIfLiveAsync(Player);
            await TheStoredBagHolds_(0);
            TheCharacterCannotBeSaved();
            Assert.IsFalse(await saves.SaveAsync(Player));
            World.SessionRegistry.Unregister(Player.ConnectedChannel.Id);
            await Post.RetryAsync();
            await Post.RetryAsync();
            await TheStoredBoxHolds_(1);
            Assert.IsEmpty(Post.Held);
        }

        [TestMethod]
        public async Task APrizeCanSaveTheBagBeforeATransferIsRefused()
        {
            TheBagAlreadyHoldsPotions();
            var saves = World.Create<ISaveService>();
            Assert.IsTrue(await saves.SaveAsync(Player));
            var source = Player.Character.Inventory.Values.Single();
            var full = new Mock<IInventoryService>();
            full.Setup(b => b.RestoreConsumed(It.IsAny<InventoryHolder>(), source, Sent)).Returns(([], Sent));
            World.Inject<IItemDeliveryService>(new ItemDeliveryService(full.Object, Post, World.WorldConfiguration));

            var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var accept = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var transfer = World.Create<BagTransferService>().TakeOutAsync(Player, source, Sent, () =>
            {
                started.SetResult();
                return accept.Task;
            });
            try
            {
                await started.Task.WaitAsync(TimeSpan.FromSeconds(10));
                await AParcelOfPotionsWaits();
                await TheStoredBagHolds_(0);
                TheCharacterCannotBeSaved();
            }
            finally
            {
                accept.TrySetResult(false);
                await transfer;
            }

            Assert.IsFalse(await transfer);
            Assert.IsFalse(await saves.SaveAsync(Player));
            World.SessionRegistry.Unregister(Player.ConnectedChannel.Id);
            await Post.RetryAsync();
            await Post.RetryAsync();
            await TheStoredBoxHolds_(2);
            Assert.IsEmpty(Post.Held);
        }

        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public async Task AChargeDuringASaveCountsOnlyIfItPrecedesTheBagSnapshot(bool before)
        {
            TheBagAlreadyHoldsPotions();
            Assert.IsTrue(await World.Create<ISaveService>().SaveAsync(Player));
            var script = new Mock<IInstanceScript>();
            script.SetupGet(s => s.Definition).Returns(new ScriptedInstanceDefinition { RequiredItems = [new InstanceGift(Potion, Sent)] });
            var entrance = new ScriptedInstance { Logic = script.Object };
            var charge = new Mock<ICharacterPart>();
            charge.SetupGet(p => p.Order).Returns(before ? -101 : -99);
            var player = Player.Character;
            charge.Setup(p => p.SaveAsync(player)).Returns(() =>
                Player.Character.TakeRequiredItemsAsync(World.InventoryService, entrance));
            World.Inject<IEnumerable<ICharacterPart>>([charge.Object, World.Create<InventoryPart>()]);
            Assert.IsTrue(await World.Create<SaveService>().SaveAsync(Player));
            await TheStoredBagHolds_(before ? 0 : Sent);

            TheCharacterCannotBeSaved();
            Player.Character.IsDisconnecting = true;
            World.Inject<IParcelPostService>(Post);
            await World.Create<ItemDeliveryService>().RefundEntryAsync(Player.Character, World.GenerateItemProvider().Create(Potion, Sent));
            Assert.IsFalse(await World.Create<ISaveService>().SaveAsync(Player));
            World.SessionRegistry.Unregister(Player.ConnectedChannel.Id);
            await Post.RetryAsync();
            await Post.RetryAsync();
            await TheStoredBoxHolds_(before ? 1 : 0);
            Assert.IsEmpty(Post.Held);
        }

        [TestMethod]
        public async Task AReplacementSessionCannotConfirmTheOriginalPlayersRefund()
        {
            TheBagAlreadyHoldsPotions();
            Assert.IsTrue(await World.Create<ISaveService>().SaveAsync(Player));
            World.InventoryService.RemoveItemAmountByVNum(Player.Character, Potion, Sent);
            TheBagHolds_(0);
            var replacement = await World.CreateSessionAsync();
            var id = Player.Character.CharacterId;
            World.SessionRegistry.UpdateCharacter(replacement.ConnectedChannel.Id, id, null);
            Assert.AreSame(replacement, World.SessionRegistry.GetSessionByCharacterId(id));

            await RefundPotionsAsync();
            await Post.RetryAsync();
            await TheStoredBoxHolds_(0);
            World.SessionRegistry.Unregister(Player.ConnectedChannel.Id);
            await Post.RetryAsync();
            await TheStoredBagHolds_(Sent);
            await TheStoredBoxHolds_(0);
            Assert.IsEmpty(Post.Held);
        }

        [TestMethod]
        public async Task ARefundDuringAStalledReservationAlsoSavesTheEntryCost()
        {
            var returning = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var exit = World.Freeze<Mock<IInstanceExitService>>();
            Player = await World.CreateSessionAsync(disconnectHandlers: [World.Create<TimeSpaceEntryDisconnectHandler>()]);
            Player.Character.Inventory.Clear();
            TheBagAlreadyHoldsPotions();
            Assert.IsTrue(await World.Create<ISaveService>().SaveAsync(Player));
            await TheStoredBagHolds_(Sent);
            World.InventoryService.RemoveItemAmountByVNum(Player.Character, Potion, Sent);
            TheBagHolds_(0);
            exit.Setup(s => s.ReturnEntryItemsAsync(Player)).Returns(async () =>
            {
                await RefundPotionsAsync();
                returning.SetResult();
            });

            World.Inject(new Channel { ClientName = "world", Host = "127.0.0.1", Port = 1337 });
            var reserving = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var reserved = new TaskCompletionSource<long?>(TaskCreationOptions.RunContinuationsAsynchronously);
            World.Freeze<Mock<IAuthHub>>().Setup(h => h.ReserveChannelChangeAsync(Player.Account.Name, It.IsAny<List<long>>(),
                Player.SessionId, It.IsAny<bool>(), It.IsAny<bool>(), It.IsAny<Guid>())).Callback(() => reserving.SetResult()).Returns(reserved.Task);
            var move = World.Create<ChannelService>().MoveToMapAsync(Player, new ChannelInfo { Id = 2, Host = "127.0.0.1", Port = 1338 },
                ItModeType.ShipToAct4, 1, 2, 2);
            await reserving.Task.WaitAsync(TimeSpan.FromSeconds(5));
            var closing = Player.OnDisconnectedAsync();
            try
            {
                await returning.Task.WaitAsync(SessionPacketLock.DisconnectTimeout + TimeSpan.FromSeconds(5));
                await TheStoredBoxHolds_(1);
                await TheStoredBagHolds_(0);
            }
            finally
            {
                reserved.SetResult(null);
                await Task.WhenAll(move, closing).WaitAsync(TimeSpan.FromSeconds(5));
            }
        }

        [TestMethod]
        public async Task AClaimedParcelIsStoredInTheBagAndGoneFromTheBox()
        {
            await new Spec("A claimed parcel is stored in the bag and gone from the box")
                .GivenAsync(AParcelOfPotionsWaits)
                .WhenAsync(ThePlayerClaimsIt)
                .Then(TheClaimIs_, ParcelClaimOutcome.Claimed)
                .AndAsync(TheStoredBagHolds_, (int)Sent)
                .AndAsync(TheStoredBoxHolds_, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AClaimWhoseBagTheDatabaseRefusesLeavesTheParcelInTheBox()
        {
            await new Spec("A claim whose character cannot be saved leaves the parcel in the box, and a later claim gets it")
                .GivenAsync(AParcelOfPotionsWaits)
                .And(TheCharacterCannotBeSaved)
                .WhenAsync(ThePlayerClaimsIt)
                .Then(TheClaimIs_, ParcelClaimOutcome.Nothing)
                .And(TheBagHolds_, 0)
                .AndAsync(TheStoredBoxHolds_, 1)
                .And(TheCharacterCanBeSavedAgain)
                .AndAsync(ThePlayerClaimsIt)
                .And(TheClaimIs_, ParcelClaimOutcome.Claimed)
                .AndAsync(TheStoredBagHolds_, (int)Sent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AParcelJoiningAStackLeavesNoRowBehind()
        {
            await new Spec("A parcel that joins a stack in the bag leaves no item row behind")
                .GivenAsync(AParcelOfPotionsWaits)
                .And(TheBagAlreadyHoldsPotions)
                .WhenAsync(ThePlayerClaimsIt)
                .ThenAsync(TheStoredBagHolds_, 2 * Sent)
                .AndAsync(EveryStoredItemIsInTheBagOrASentCopy)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(Weapon)]
        [DataRow(FairyBead)]
        public async Task AnItemThatWentThroughTheParcelBoxKeepsItsOptions(short vnum)
        {
            await new Spec("A weapon or a fairy bead that went through the parcel box keeps its options")
                .GivenAsync(AnItem_WithAnOptionWaits, vnum)
                .WhenAsync(ThePlayerClaimsIt)
                .ThenAsync(TheItemInTheStoredBagHasItsOption)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AParcelWhoseSenderCannotBeSavedIsHeldAndStoredLater()
        {
            await new Spec("A parcel is not stored while the character that paid for it is not, and waits for a retry")
                .Given(TheCharacterCannotBeSaved)
                .WhenAsync(PotionsAreSentToTheBox)
                .ThenAsync(TheStoredBoxHolds_, 0)
                .AndAsync(TheRetryRuns)
                .AndAsync(TheStoredBoxHolds_, 1)
                .And(NothingIsHeld)
                .ExecuteAsync();
        }

        private Task RefundPotionsAsync() =>
            Post.RefundAsync(Player.Character, World.GenerateItemProvider().Create(Potion, Sent), Sent);

        private Task PotionsAreSentToTheBox() =>
            Post.SendAsync(Player.Character, World.GenerateItemProvider().Create(Potion, Sent), Sent);

        private async Task AParcelOfPotionsWaits()
        {
            await PotionsAreSentToTheBox();
            await TheStoredBoxHolds_(1);
        }

        private async Task AnItem_WithAnOptionWaits(short vnum)
        {
            var item = World.GenerateItemProvider().Create(vnum, 1);
            ((IItemWithOptions)item).EquipmentOptions =
                [new EquipmentOptionDto { Id = Guid.NewGuid(), WearableInstanceId = item.Id, Level = 1, Type = 3, Value = 40 }];
            await Post.SendAsync(Player.Character, item, 1);
        }

        private void TheBagAlreadyHoldsPotions() => World.InventoryService.AddItemToPocket(Player.Character,
            InventoryItemInstance.Create(World.GenerateItemProvider().Create(Potion, Sent), Player.Character.CharacterId));

        private void TheCharacterCannotBeSaved()
        {
            Player.Character.HeadedTo = new HomeCell(9999, 0, 0);
        }

        private void TheCharacterCanBeSavedAgain() => Player.Character.HeadedTo = null;

        private async Task ThePlayerClaimsIt()
        {
            var parcel = Boxes.GetMails(Player.Character.CharacterId, false).Values.Single();
            Outcome = (await World.Create<ParcelClaimService>().ClaimAsync(Player, parcel.MailId)).Outcome;
        }

        private Task TheRetryRuns() => Post.RetryAsync();

        private void TheClaimIs_(ParcelClaimOutcome outcome) => Assert.AreEqual(outcome, Outcome);

        private void NothingIsHeld() => Assert.AreEqual(0, Post.Held.Count);

        private void TheBagHolds_(int amount) => Assert.AreEqual(amount, Player.Character.Inventory.CountItem(Potion));

        private async Task TheStoredBagHolds_(int amount)
        {
            var characterId = Player.Character.CharacterId;
            await using var context = _database.CreateContext();
            Assert.AreEqual(amount, await context.Set<Entities.InventoryItemInstance>()
                .Where(i => i.CharacterId == characterId).SumAsync(i => (int)i.ItemInstance.Amount));
        }

        private async Task TheStoredBoxHolds_(int parcels)
        {
            await using var context = _database.CreateContext();
            Assert.AreEqual(parcels, await context.Set<Entities.Mail>().CountAsync(m => !m.IsSenderCopy));
            Assert.AreEqual(parcels, Boxes.GetMails(Player.Character.CharacterId, false).Count);
        }

        private async Task EveryStoredItemIsInTheBagOrASentCopy()
        {
            await using var context = _database.CreateContext();
            Assert.AreEqual(0, await context.Set<Entities.ItemInstance>().CountAsync(i =>
                !context.Set<Entities.InventoryItemInstance>().Any(b => b.ItemInstanceId == i.Id)
                && !context.Set<Entities.Mail>().Any(m => m.ItemInstanceId == i.Id)));
        }

        private async Task TheItemInTheStoredBagHasItsOption()
        {
            await using var context = _database.CreateContext();
            var item = (await context.Set<Entities.InventoryItemInstance>().SingleAsync()).ItemInstanceId;
            Assert.AreEqual(40, (await context.Set<Entities.EquipmentOption>().SingleAsync(o => o.WearableInstanceId == item)).Value);
        }
    }
}
