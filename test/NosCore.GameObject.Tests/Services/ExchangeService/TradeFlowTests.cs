//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Audit;
using NosCore.Database.Mapping;
using NosCore.Algorithm.BankService;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NodaTime.Testing;
using NosCore.Core.Configuration;
using NosCore.Dao;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.Data.WebApi;
using NosCore.GameObject.InterChannelCommunication.Hubs.BlacklistHub;
using NosCore.GameObject.Services.BlackListService;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Lifecycles;
using NosCore.GameObject.Services.ShopService;
using NosCore.Packets.ServerPackets.Exchanges;
using NosCore.GameObject.Networking.ClientSession.DisconnectHandlers;
using NosCore.GameObject.Services.ExchangeService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.SaveService;
using NosCore.GameObject.Services.TransferService;
using NosCore.Packets.ClientPackets.Exchanges;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using DbEquipmentOption = NosCore.Database.Entities.EquipmentOption;

namespace NosCore.GameObject.Tests.Services.ExchangeService
{
    [TestClass]
    public class TradeFlowTests
    {
        private TestWorld World;
        private ClientSession Requester;
        private ClientSession Target;
        private readonly List<ISessionDisconnectHandler> TargetDisconnectHandlers = new();
        private NosCore.GameObject.Services.ExchangeService.ExchangeService Exchange;
        private TradeService Requests;
        private TradeService Offers;
        private Mock<IBlacklistHub> Blacklist;
        private FakeClock Clock;
        private ItemGenerationService ItemProvider;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Requester = await World.CreateSessionAsync();
            Target = await World.CreateSessionAsync(disconnectHandlers: TargetDisconnectHandlers);
            Requester.Character.Gold = 0;
            Target.Character.Gold = 0;
            Requester.Character.BankGold = 0;
            Target.Character.BankGold = 0;

            Clock = new FakeClock(Instant.FromUtc(2021, 01, 01, 01, 01, 01));
            Blacklist = new Mock<IBlacklistHub>();
            Blacklist.Setup(x => x.GetBlacklistedAsync(It.IsAny<long>()))
                .Returns(Task.FromResult(new List<CharacterRelationStatus>()));

            Exchange = new NosCore.GameObject.Services.ExchangeService.ExchangeService(World.InventoryService, 
                Options.Create(new WorldConfiguration
                {
                    Database = new(),
                    MasterCommunication = new(),
                    BackpackSize = 48,
                    MaxItemAmount = 999,
                    MaxGoldAmount = 1_000_000_000,
                    MaxBankGoldAmount = 100_000_000_000
                }),
                NullLogger<NosCore.GameObject.Services.ExchangeService.ExchangeService>.Instance,
                World.LogLanguageLocalizer, World.SessionRegistry, Clock);

            Requests = TradeWith(CreateTransferService());
            Offers = TradeWith(CreateTransferService());

            ItemProvider = World.CreateItemGenerator(new List<ItemDto>
            {
                new Item { Type = NoscorePocketType.Main, VNum = 1012, IsTradable = true },
                new Item
                {
                    Type = NoscorePocketType.Equipment, VNum = 1, IsTradable = true, ItemType = ItemType.Armor,
                    EquipmentSlot = EquipmentType.Armor
                }
            });
        }

        private TradeService TradeWith(ITransferService transfer) =>
            new(Exchange, NullLogger<TradeService>.Instance, new BlacklistCacheService(Blacklist.Object, World.Clock, World.SessionRegistry), World.LogLanguageLocalizer,
                World.SessionRegistry, transfer, Clock, World.Create<IBankService>(), World.ActionLog.Object);


        private NosCore.GameObject.Services.TransferService.TransferService CreateTransferService()
        {
            World.Inject<IDao<EquipmentOptionDto, Guid>>(new Dao<DbEquipmentOption, EquipmentOptionDto, Guid>(
                NullLogger<Dao<DbEquipmentOption, EquipmentOptionDto, Guid>>.Instance, TestLocalizers.DaoLog, World.DbContextBuilder, EntityMapper.Instance));
            return new NosCore.GameObject.Services.TransferService.TransferService(World.InventoryService, 
                Options.Create(new WorldConfiguration
                {
                    Database = new(),
                    MasterCommunication = new(),
                    BackpackSize = 48,
                    MaxItemAmount = 999,
                    MaxGoldAmount = 1_000_000_000,
                    MaxBankGoldAmount = 100_000_000_000
                }),
                NullLogger<NosCore.GameObject.Services.TransferService.TransferService>.Instance, World.LogLanguageLocalizer,
                World.Create<ISaveService>(), World.Create<GameObject.Services.ShellOptionService.ShellOptionService>());
        }

        [TestMethod]
        public async Task AcceptingWithoutARequestOpensNoExchange()
        {
            await new Spec("Accepting a trade nobody requested opens no exchange")
                .WhenAsync(TargetAccepts)
                .Then(NoExchangeIsOpen)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AcceptingARequestOpensTheExchange()
        {
            await new Spec("Accepting a pending request opens the exchange")
                .GivenAsync(RequesterAsksForATrade)
                .WhenAsync(TargetAccepts)
                .Then(ExchangeIsOpen)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task EachTradeWindowOpensOnThePartner()
        {
            await new Spec("Each player's trade window is opened with the other player's id")
                .GivenAsync(RequesterAsksForATrade)
                .WhenAsync(TargetAccepts)
                .Then(EachWindowNamesThePartner)
                .ExecuteAsync();
        }

        private void EachWindowNamesThePartner()
        {
            Assert.AreEqual(Target.Character.VisualId, Requester.LastPackets.OfType<ServerExcListPacket>().Single().VisualId);
            Assert.AreEqual(Requester.Character.VisualId, Target.LastPackets.OfType<ServerExcListPacket>().Single().VisualId);
        }

        [TestMethod]
        public async Task EachTradeWindowIsToldItsOwnersGoldAndBank()
        {
            await new Spec("Each player's trade window gets their own gold and bank balance")
                .GivenAsync(RequesterAsksForATrade)
                .And(RequesterBankGoldIs_, 5_000L)
                .WhenAsync(TargetAccepts)
                .Then(EachWindowGetsItsOwnersBalance)
                .ExecuteAsync();
        }

        private void EachWindowGetsItsOwnersBalance()
        {
            var requesterBank = Requester.LastPackets.OfType<GbexPacket>().Single();
            var targetBank = Target.LastPackets.OfType<GbexPacket>().Single();
            Assert.AreEqual(5L, requesterBank.BankGold);
            Assert.AreEqual(Requester.Character.Gold, requesterBank.Gold);
            Assert.AreEqual(0L, targetBank.BankGold);
            Assert.AreEqual(Target.Character.Gold, targetBank.Gold);
        }

        [TestMethod]
        public async Task AGoldOnlyOfferListsNoItem()
        {
            await new Spec("An offer of gold alone shows the partner the gold and no item entry")
                .GivenAsync(ExchangeIsOpened)
                .And(RequesterGoldIs_, 500L)
                .WhenAsync(RequesterOffersGold_, 500L)
                .Then(TargetSeesGold_WithNoItem, 500L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnOfferedEquipmentEntryCarriesItsTwoTrailingFields()
        {
            await new Spec("An offered piece of equipment is shown with the two trailing fields of an equipment entry")
                .GivenAsync(ExchangeIsOpened)
                .And(RequesterHoldsArmor)
                .WhenAsync(RequesterOffersArmor)
                .Then(TargetSeesTheArmorEntry)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARequestCanOnlyBeAcceptedOnce()
        {
            await new Spec("A request is consumed when it is accepted")
                .GivenAsync(ExchangeWasOpenedAndCancelled)
                .WhenAsync(TargetAccepts)
                .Then(NoExchangeIsOpen)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AcceptingSomeoneWhoStartedAnotherTradeSaysSo()
        {
            await RequesterAsksForATrade();
            var other = await World.CreateSessionAsync();
            Assert.IsTrue(Exchange.OpenExchange(Requester.Character, other.Character));

            await TargetAccepts();

            var told = Target.LastPackets.OfType<Infoi2Packet>().Single();
            Assert.AreEqual(Game18NConstString.TradingWithSomeoneElse, told.Message);
            CollectionAssert.AreEqual(new object[] { Requester.Character.Name }, told.Game18NArguments.ToArray());
            Assert.IsFalse(Target.Character.InExchange);
        }

        [TestMethod]
        public async Task AcceptingWhileAlreadyTradingSaysSo()
        {
            await RequesterAsksForATrade();
            var other = await World.CreateSessionAsync();
            Assert.IsTrue(Exchange.OpenExchange(Target.Character, other.Character));

            await TargetAccepts();

            Assert.AreEqual(Game18NConstString.AlreadyTrading, Target.LastPackets.OfType<InfoiPacket>().Single().Message);
            Assert.IsFalse(Requester.Character.InExchange);
        }

        [TestMethod]
        public async Task AcceptingSomeoneWhoOpenedAShopSaysSo()
        {
            await RequesterAsksForATrade();
            Assert.IsTrue(Requester.Character.TryOpenShop(new Shop()));

            await TargetAccepts();

            Assert.AreEqual(Game18NConstString.CanNotTradeShopOwners, Target.LastPackets.OfType<InfoiPacket>().Single().Message);
            Assert.IsFalse(Target.Character.InExchange);
        }

        [TestMethod]
        public async Task AnExpiredRequestCannotBeAccepted()
        {
            await new Spec("A request older than its lifetime can no longer be accepted")
                .GivenAsync(RequesterAsksForATrade)
                .And(SecondsPass_, 31)
                .WhenAsync(TargetAccepts)
                .Then(NoExchangeIsOpen)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheRequesterReadsWhoDeclined()
        {
            await new Spec("A declined trade tells the one who asked who declined it")
                .GivenAsync(RequesterAsksForATrade)
                .WhenAsync(TargetDeclines)
                .Then(RequesterReadsThatTheTargetCancelled)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task DecliningWithoutARequestSendsNothing()
        {
            await new Spec("Declining a trade nobody requested tells nobody")
                .WhenAsync(TargetDeclines)
                .Then(RequesterReceivedNoCancellation)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ATargetWhoBlacklistedTheRequesterIsNotAsked()
        {
            await new Spec("A player who blacklisted the requester is not asked to trade")
                .Given(TargetBlacklistedRequester)
                .WhenAsync(RequesterAsksForATrade)
                .Then(TargetWasAskedTimes_, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RequestsAreRateLimitedPerRequester()
        {
            await new Spec("A second request inside the cooldown is not forwarded")
                .GivenAsync(RequesterAsksForATrade)
                .WhenAsync(RequesterAsksForATrade)
                .Then(TargetWasAskedTimes_, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task BankGoldIsOfferedInThousandsAndCappedByTheBalance()
        {
            await new Spec("A bank offer above the balance, counted in thousands, is refused")
                .GivenAsync(ExchangeIsOpened)
                .And(RequesterBankGoldIs_, 5_000L)
                .WhenAsync(RequesterOffersBankUnits_, 6L)
                .AndAsync(BothConfirm)
                .Then(RequesterBankGoldShouldBe_, 5_000L)
                .And(TargetBankGoldShouldBe_, 0L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task BankGoldOfferMovesTheThousandsShown()
        {
            await new Spec("A bank offer moves the offered thousands")
                .GivenAsync(ExchangeIsOpened)
                .And(RequesterBankGoldIs_, 5_000L)
                .WhenAsync(RequesterOffersBankUnits_, 5L)
                .AndAsync(BothConfirm)
                .Then(RequesterBankGoldShouldBe_, 0L)
                .And(TargetBankGoldShouldBe_, 5_000L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASettledTradeRecordsWhatTheGiverGave()
        {
            await new Spec("A settled trade records each item, the gold and the bank gold the giver handed over")
                .GivenAsync(ExchangeIsOpened)
                .And(RequesterHoldsArmor)
                .And(RequesterGoldIs_, 1_000L)
                .And(RequesterBankGoldIs_, 5_000L)
                .AndAsync(RequesterOffersArmorGoldAndBankUnits)
                .WhenAsync(BothConfirm)
                .Then(TheRequesterShouldBeRecordedGiving_, PlayerActionType.TradeItemGiven)
                .And(TheRequesterShouldBeRecordedGiving_Of_, PlayerActionType.TradeGoldGiven, 1_000L)
                .And(TheRequesterShouldBeRecordedGiving_Of_, PlayerActionType.TradeBankGoldGiven, 5_000L)
                .And(TheTargetShouldBeRecordedGivingNothing)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ANegativeGoldOfferIsRefused()
        {
            await new Spec("An exc_list with a negative gold amount is not stored")
                .GivenAsync(ExchangeIsOpened)
                .And(RequesterGoldIs_, 1_000L)
                .WhenAsync(RequesterOffersGold_, -500L)
                .Then(NoGoldIsOffered)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ANegativeBankGoldOfferIsRefused()
        {
            await new Spec("An exc_list with a negative bank amount is not stored")
                .GivenAsync(ExchangeIsOpened)
                .WhenAsync(RequesterOffersBankUnits_, -5L)
                .Then(NoGoldIsOffered)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task BalancesAreCheckedAgainAtConfirmation()
        {
            await new Spec("An offer the balance no longer covers at confirmation is not traded")
                .GivenAsync(ExchangeIsOpened)
                .And(RequesterBankGoldIs_, 5_000L)
                .AndAsync(RequesterOffersBankUnits_, 5L)
                .And(RequesterBankGoldIs_, 0L)
                .WhenAsync(BothConfirm)
                .Then(RequesterBankGoldShouldBe_, 0L)
                .And(TargetBankGoldShouldBe_, 0L)
                .And(NothingShouldBeRecorded)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ChangingTheOfferClearsBothConfirmations()
        {
            await new Spec("Changing an offer after the partner confirmed needs a new confirmation")
                .GivenAsync(ExchangeIsOpened)
                .And(RequesterGoldIs_, 1_000L)
                .AndAsync(RequesterOffersGold_, 1_000L)
                .AndAsync(TargetConfirms)
                .AndAsync(RequesterOffersGold_, 1L)
                .WhenAsync(RequesterConfirms)
                .Then(TargetGoldShouldBe_, 0L)
                .And(ExchangeIsOpen)
                .And(TargetConfirmationIsCleared)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AClaimedTradeCannotBeCancelled()
        {
            await new Spec("Once both confirmations claimed the trade, a cancel from the partner is refused")
                .GivenAsync(ExchangeIsOpened)
                .And(BothConfirmationsClaimTheTrade)
                .WhenAsync(TargetCancels)
                .Then(ExchangeIsOpen)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AClaimedTradeIsNotClosedByAnInvalidOffer()
        {
            await new Spec("Once both confirmations claimed the trade, an invalid exc_list from the partner does not close it")
                .GivenAsync(ExchangeIsOpened)
                .And(BothConfirmationsClaimTheTrade)
                .WhenAsync(TargetOffersAnEmptySlot)
                .Then(ExchangeIsOpen)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFailingSettlementStillClosesBothTradeWindows()
        {
            await new Spec("A settlement that throws closes the trade for both players before the error reaches the boundary")
                .GivenAsync(ExchangeIsOpened)
                .And(TheTransferHasABug)
                .WhenAsync(BothConfirmAndTheBugSurfaces)
                .Then(RequesterWasToldTheTradeFailed)
                .And(TargetWasToldTheTradeFailed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task LeavingDuringASettlementWaitsForIt()
        {
            await new Spec("A player leaving while their trade settles waits for it and is not told it failed")
                .GivenAsync(ExchangeIsOpened)
                .And(BothConfirmationsClaimTheTrade)
                .When(TargetDisconnects)
                .Then(TheDisconnectIsStillWaiting)
                .And(ExchangeIsOpen)
                .AndAsync(TheSettlementClosesTheTrade)
                .And(RequesterReceivedNoFailure)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AConfirmationWaitingForThePartnersPacketLetsTheMapRunIt()
        {
            await new Spec("A confirmation waiting for a partner packet that needs the map lets the map run it")
                .GivenAsync(ExchangeIsOpened)
                .AndAsync(TargetConfirms)
                .And(ATargetPacketHoldsItsLockAndWaitsForTheMap)
                .WhenAsync(RequesterConfirmsInAHandlerOnTheMap)
                .Then(TheTargetPacketShouldHaveRunBeforeTheHandlerEnded)
                .And(RequesterWasToldTheTradeSucceeded)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACancellationWaitingForThePartnersPacketLetsTheMapRunIt()
        {
            await new Spec("A cancellation waiting for a partner packet that needs the map lets the map run it")
                .GivenAsync(ExchangeIsOpened)
                .And(ATargetPacketHoldsItsLockAndWaitsForTheMap)
                .WhenAsync(RequesterCancelsInAHandlerOnTheMap)
                .Then(TheTargetPacketShouldHaveRunBeforeTheHandlerEnded)
                .And(NoExchangeIsOpen)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task LeavingWaitsForASlowSettlement()
        {
            await new Spec("A player leaving while a slow settlement writes waits for its real outcome")
                .GivenAsync(ExchangeIsOpened)
                .And(TheTransferIsHeld)
                .AndAsync(TargetConfirms)
                .And(RequesterConfirmsWhileTheTransferIsHeld)
                .When(TargetDisconnects)
                .Then(TheDisconnectIsStillWaiting)
                .And(RequesterReceivedNoFailure)
                .AndAsync(TheTransferCompletes)
                .And(RequesterWasToldTheTradeSucceeded)
                .And(RequesterReceivedNoFailure)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheRemainingPlayerIsToldTheOutcomeWhenThePartnerLeavesDuringSettlement()
        {
            await new Spec("A partner whose whole session ends during settlement does not stop the other player hearing the outcome")
                .GivenAsync(ExchangeIsOpened)
                .And(TheTransferIsHeld)
                .AndAsync(TargetConfirms)
                .And(RequesterConfirmsWhileTheTransferIsHeld)
                .When(TargetSessionEnds)
                .Then(TheDisconnectIsStillWaiting)
                .AndAsync(TheTransferCompletes)
                .And(RequesterWasToldTheTradeSucceeded)
                .And(RequesterReceivedNoFailure)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task LeavingAnOpenTradeClosesIt()
        {
            await new Spec("A player leaving a trade nobody is settling closes it as failed")
                .GivenAsync(ExchangeIsOpened)
                .When(TargetDisconnects)
                .ThenAsync(TheDisconnectCompletes)
                .And(NoExchangeIsOpen)
                .And(RequesterWasToldTheTradeFailed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ConcurrentConfirmationsSettleTheTradeOnce()
        {
            await new Spec("Both sides confirming at the same moment settle the trade once")
                .WhenAsync(TradesAreConfirmedConcurrently_, 50)
                .Then(EveryTradeSettledOnce)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnOfferWithAZeroAmountIsRefused()
        {
            await new Spec("An exc_list entry with a zero amount is refused")
                .GivenAsync(ExchangeIsOpened)
                .And(RequesterHoldsItemsInSlotZero)
                .WhenAsync(RequesterOffersAmount_, (short)0)
                .Then(NothingIsOffered)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AWornItemCannotBeOffered()
        {
            await new Spec("An exc_list entry pointing at a worn item is refused")
                .GivenAsync(ExchangeIsOpened)
                .And(RequesterWearsArmor)
                .WhenAsync(RequesterOffersWornArmor)
                .Then(NothingIsOffered)
                .ExecuteAsync();
        }

        private Task RequesterAsksForATrade() => Requests.RequestAsync(Requester, Target.Character.VisualId);

        private Task TargetAccepts() => Requests.AcceptAsync(Target, Requester.Character.VisualId);

        private Task TargetDeclines() => Requests.DeclineAsync(Target, Requester.Character.VisualId);

        private Task RequesterConfirms() => Confirm(Requester);

        private Task TargetConfirms() => Confirm(Target);

        private Task Confirm(ClientSession session) => Requests.ConfirmAsync(session);

        private async Task BothConfirm()
        {
            await RequesterConfirms();
            await TargetConfirms();
        }

        private async Task ExchangeIsOpened()
        {
            await RequesterAsksForATrade();
            await TargetAccepts();
            Assert.IsTrue(Requester.Character.InExchange);
        }

        private async Task ExchangeWasOpenedAndCancelled()
        {
            await ExchangeIsOpened();
            await Requests.CancelAsync(Requester);
        }

        private void SecondsPass_(int seconds) => Clock.AdvanceSeconds(seconds);

        private void BothConfirmationsClaimTheTrade()
        {
            Assert.IsNull(Exchange.ConfirmExchange(Target.Character));
            Assert.IsNotNull(Exchange.ConfirmExchange(Requester.Character));
        }

        private Task _disconnect;
        private Task _settlement;
        private readonly TaskCompletionSource<List<KeyValuePair<long, IvnPacket>>?> _heldTransfer = new();
        private TradeService _heldTrade;

        private void TargetSessionEnds()
        {
            TargetDisconnectHandlers.Add(new ExchangeDisconnectHandler(Exchange, World.SessionRegistry));
            _disconnect = Target.OnDisconnectedAsync();
        }

        private void TheTransferIsHeld()
        {
            var transfer = new Mock<ITransferService>();
            transfer.Setup(t => t.TransferAsync(It.IsAny<PlayerComponentBundle>(), It.IsAny<TransferOffer>(),
                    It.IsAny<PlayerComponentBundle>(), It.IsAny<TransferOffer>()))
                .Returns(_heldTransfer.Task);
            _heldTrade = TradeWith(transfer.Object);
        }

        private void RequesterConfirmsWhileTheTransferIsHeld()
        {
            _settlement = _heldTrade.ConfirmAsync(Requester);
            Assert.IsFalse(_settlement.IsCompleted);
        }

        private async Task TheTransferCompletes()
        {
            _heldTransfer.SetResult(new List<KeyValuePair<long, IvnPacket>>());
            await _settlement.WaitAsync(TimeSpan.FromSeconds(5));
            await _disconnect.WaitAsync(TimeSpan.FromSeconds(5));
        }

        private readonly TaskCompletionSource _handlerHoldsTheMap = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private Task _targetPacket = Task.CompletedTask;
        private bool _targetPacketRan;
        private bool _targetPacketRanBeforeTheHandlerEnded;

        private void ATargetPacketHoldsItsLockAndWaitsForTheMap()
        {
            var held = Target.PacketLock.AcquireAsync().AsTask();
            Assert.IsTrue(held.IsCompleted);
            _targetPacket = Task.Run(async () =>
            {
                using (await held)
                {
                    await _handlerHoldsTheMap.Task;
                    await Requester.Character.MapInstance.Executor.RunAsync(() =>
                    {
                        _targetPacketRan = true;
                        return Task.CompletedTask;
                    });
                }
            });
        }

        private Task RequesterConfirmsInAHandlerOnTheMap() => InAHandlerOnTheMap(() => Requests.ConfirmAsync(Requester));

        private Task RequesterCancelsInAHandlerOnTheMap() => InAHandlerOnTheMap(() => Exchange.CancelExchangeAsync(Requester));

        private async Task InAHandlerOnTheMap(Func<Task> work)
        {
            await Requester.Character.MapInstance.Executor.RunHandlerAsync(async () =>
            {
                _handlerHoldsTheMap.SetResult();
                await work();
                _targetPacketRanBeforeTheHandlerEnded = _targetPacketRan;
            });
            await _targetPacket.WaitAsync(TimeSpan.FromSeconds(10));
        }

        private void TheTargetPacketShouldHaveRunBeforeTheHandlerEnded() =>
            Assert.IsTrue(_targetPacketRanBeforeTheHandlerEnded);

        private void RequesterWasToldTheTradeSucceeded() =>
            Assert.IsTrue(Requester.LastPackets.OfType<ExcClosePacket>().Any(p => p.Type == ExchangeResultType.Success));

        private void TargetDisconnects() =>
            _disconnect = new ExchangeDisconnectHandler(Exchange, World.SessionRegistry).HandleDisconnectAsync(Target);

        private void TheDisconnectIsStillWaiting()
        {
            Thread.Sleep(200);
            Assert.IsFalse(_disconnect.IsCompleted);
        }

        private async Task TheSettlementClosesTheTrade()
        {
            Exchange.CloseExchange(Requester.Character, ExchangeResultType.Success);
            await _disconnect.WaitAsync(TimeSpan.FromSeconds(5));
        }

        private Task TheDisconnectCompletes() => _disconnect.WaitAsync(TimeSpan.FromSeconds(5));

        private void RequesterReceivedNoFailure() =>
            Assert.IsFalse(Requester.LastPackets.OfType<ExcClosePacket>().Any(p => p.Type == ExchangeResultType.Failure));

        private void TheTransferHasABug()
        {
            var transfer = new Mock<ITransferService>();
            transfer.Setup(t => t.TransferAsync(It.IsAny<PlayerComponentBundle>(), It.IsAny<TransferOffer>(),
                    It.IsAny<PlayerComponentBundle>(), It.IsAny<TransferOffer>()))
                .ThrowsAsync(new InvalidOperationException());
            Requests = TradeWith(transfer.Object);
        }

        private async Task BothConfirmAndTheBugSurfaces()
        {
            await RequesterConfirms();
            await Assert.ThrowsExactlyAsync<InvalidOperationException>(TargetConfirms);
        }

        private void TargetWasToldTheTradeFailed() =>
            Assert.IsTrue(Target.LastPackets.OfType<ExcClosePacket>().Any(p => p.Type == ExchangeResultType.Failure));

        private void RequesterWasToldTheTradeFailed() =>
            Assert.IsTrue(Requester.LastPackets.OfType<ExcClosePacket>().Any(p => p.Type == ExchangeResultType.Failure));

        private Task TargetCancels() =>
            Requests.CancelAsync(Target);

        private Task TargetOffersAnEmptySlot() => Offers.OfferAsync(Target, 0, 0, new List<ExcListSubPacket?> { new() { Slot = 5, PocketType = PocketType.Main, Amount = 1 } });

        private void TargetBlacklistedRequester()
        {
            var requesterId = Requester.Character.VisualId;
            var targetId = Target.Character.VisualId;
            Blacklist.Setup(x => x.GetBlacklistedAsync(targetId))
                .Returns(Task.FromResult(new List<CharacterRelationStatus> { new() { CharacterId = requesterId } }));
        }

        private void RequesterBankGoldIs_(long gold) => Requester.Character.BankGold = gold;

        private void RequesterGoldIs_(long gold) => Requester.Character.Gold = gold;

        private Task RequesterOffersArmorGoldAndBankUnits() => Offers.OfferAsync(Requester, 1_000, 5,
            new List<ExcListSubPacket?> { new() { Slot = 0, PocketType = PocketType.Equipment, Amount = 1 } });

        private void TheRequesterShouldBeRecordedGiving_(PlayerActionType type) =>
            Assert.AreEqual(1, World.RecordedActions().Count(r => r.CharacterId == Requester.Character.CharacterId
                && r.Action.Type == type && r.Action.ItemVNum == 1 && r.Action.Amount == 1 && r.Action.ItemInstanceId != null
                && r.Action.OtherCharacterId == Target.Character.CharacterId));

        private void TheRequesterShouldBeRecordedGiving_Of_(PlayerActionType type, long gold) =>
            Assert.AreEqual(1, World.RecordedActions().Count(r => r.CharacterId == Requester.Character.CharacterId
                && r.Action.Type == type && r.Action.Gold == gold && r.Action.OtherCharacterId == Target.Character.CharacterId));

        private void TheTargetShouldBeRecordedGivingNothing() =>
            Assert.AreEqual(0, World.RecordedActions().Count(r => r.CharacterId == Target.Character.CharacterId));

        private void NothingShouldBeRecorded() => Assert.AreEqual(0, World.RecordedActions().Count);

        private Task RequesterOffersBankUnits_(long units) => Offers.OfferAsync(Requester, 0, units, null);

        private Task RequesterOffersGold_(long gold) => Offers.OfferAsync(Requester, gold, 0, null);

        private void RequesterHoldsItemsInSlotZero() =>
            World.InventoryService.AddItemToPocket(Requester.Character,
                InventoryItemInstance.Create(ItemProvider.Create(1012, 10), 0), NoscorePocketType.Main, 0);

        private Task RequesterOffersAmount_(short amount) => Offers.OfferAsync(Requester, 0, 0, new List<ExcListSubPacket?> { new() { Slot = 0, PocketType = PocketType.Main, Amount = amount } });

        private void TargetSeesGold_WithNoItem(long gold) =>
            PacketAssert.AreEqual(new ServerExcListPacket
            {
                VisualType = VisualType.Player,
                VisualId = Requester.Character.VisualId,
                Gold = gold,
                BankGold = 0,
                SubPackets = []
            }, Target.LastPackets.OfType<ServerExcListPacket>().Last());

        private void RequesterHoldsArmor() =>
            World.InventoryService.AddItemToPocket(Requester.Character,
                InventoryItemInstance.Create(ItemProvider.Create(1), 0), NoscorePocketType.Equipment, 0);

        private Task RequesterOffersArmor() => Offers.OfferAsync(Requester, 0, 0,
            new List<ExcListSubPacket?> { new() { Slot = 0, PocketType = PocketType.Equipment, Amount = 1 } });

        private void TargetSeesTheArmorEntry() =>
            PacketAssert.AreEqual(new ServerExcListPacket
            {
                VisualType = VisualType.Player,
                VisualId = Requester.Character.VisualId,
                Gold = 0,
                BankGold = 0,
                SubPackets =
                [
                    new ServerExcListSubPacket
                    {
                        ExchangeSlot = 0, PocketType = PocketType.Equipment, ItemVnum = 1, AmountOrRare = 0, Upgrade = 0,
                        Unknown = 0, Unknown2 = 0
                    }
                ]
            }, Target.LastPackets.OfType<ServerExcListPacket>().Last());

        private void RequesterWearsArmor() =>
            Assert.IsNotNull(World.InventoryService.AddItemToPocket(Requester.Character,
                InventoryItemInstance.Create(ItemProvider.Create(1), 0), NoscorePocketType.Wear)?.FirstOrDefault());

        private Task RequesterOffersWornArmor() => Offers.OfferAsync(Requester, 0, 0, new List<ExcListSubPacket?>
            {
                new() { Slot = (short)EquipmentType.Armor, PocketType = (PocketType)NoscorePocketType.Wear, Amount = 1 }
            });

        private readonly List<(long RequesterGold, long TargetGold)> _concurrentResults = new();

        private async Task TradesAreConfirmedConcurrently_(int rounds)
        {
            for (var round = 0; round < rounds; round++)
            {
                Clock.AdvanceSeconds(10);
                Requester.Character.Gold = 1_000;
                Target.Character.Gold = 0;
                await ExchangeIsOpened();
                await RequesterOffersGold_(1_000);

                using var barrier = new Barrier(2);
                await Task.WhenAll(
                    Task.Run(async () => { barrier.SignalAndWait(); await RequesterConfirms(); }),
                    Task.Run(async () => { barrier.SignalAndWait(); await TargetConfirms(); }));

                _concurrentResults.Add((Requester.Character.Gold, Target.Character.Gold));
                if (Requester.Character.InExchange)
                {
                    Exchange.CloseExchange(Requester.Character, ExchangeResultType.Failure);
                }
            }
        }

        private void EveryTradeSettledOnce()
        {
            foreach (var (requesterGold, targetGold) in _concurrentResults)
            {
                Assert.AreEqual(0L, requesterGold);
                Assert.AreEqual(1_000L, targetGold);
            }
        }

        private void NoExchangeIsOpen()
        {
            Assert.IsFalse(Requester.Character.InExchange);
            Assert.IsFalse(Target.Character.InExchange);
        }

        private void ExchangeIsOpen()
        {
            Assert.AreEqual(Target.Character.VisualId, Requester.Character.Exchange?.PartnerId);
        }

        private void TargetConfirmationIsCleared() =>
            Assert.IsFalse(Target.Character.Exchange?.ExchangeConfirmed ?? false);

        private void RequesterReadsThatTheTargetCancelled()
        {
            var line = Requester.LastPackets.OfType<Sayi2Packet>().Single(p => p.Message == Game18NConstString.CancelledTrade);
            Assert.AreEqual(SayColorType.Yellow, line.Type);
            Assert.AreEqual(Requester.Character.CharacterId, line.VisualId);
            CollectionAssert.AreEqual(new object[] { Target.Character.Name.NotNull() }, line.Game18NArguments.ToList());
        }

        private void RequesterReceivedNoCancellation() =>
            Assert.IsFalse(Requester.LastPackets.OfType<Sayi2Packet>().Any(p => p.Message == Game18NConstString.CancelledTrade));

        private void TargetWasAskedTimes_(int times) =>
            Assert.AreEqual(times, Target.LastPackets.OfType<Dlgi2Packet>().Count(p => p.Question == Game18NConstString.WantAcceptTrade));

        private void RequesterBankGoldShouldBe_(long gold) => Assert.AreEqual(gold, Requester.Character.BankGold);

        private void TargetBankGoldShouldBe_(long gold) => Assert.AreEqual(gold, Target.Character.BankGold);

        private void TargetGoldShouldBe_(long gold) => Assert.AreEqual(gold, Target.Character.Gold);

        private void NoGoldIsOffered()
        {
            var offer = Requester.Character.Exchange;
            Assert.AreEqual(0L, offer?.Gold ?? 0);
            Assert.AreEqual(0L, offer?.BankGold ?? 0);
        }

        private void NothingIsOffered()
        {
            Assert.AreEqual(0, Requester.Character.Exchange?.ExchangeItems.Count ?? 0);
        }
    }
}
