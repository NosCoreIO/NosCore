//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs.Lifecycles;
using NosCore.GameObject.Ecs;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations.Group;
using NosCore.Data.WebApi;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.GroupService;
using NosCore.GameObject.InterChannelCommunication.Hubs.BlacklistHub;
using NosCore.GameObject.Networking;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.ExchangeService;
using NosCore.GameObject.Services.TransferService;
using NosCore.Packets.ClientPackets.Exchanges;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Exchanges;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;
using Microsoft.Extensions.Logging;
using SpecLight;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Services.ExchangeService
{
    [TestClass]
    public class TradeRequestTests
    {
        private TestWorld World;
        private TradeService Trade;
        private ClientSession Session;
        private ClientSession TargetSession;
        private Mock<IExchangeService> ExchangeService;
        private Mock<IBlacklistHub> BlacklistHub;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            TargetSession = await World.CreateSessionAsync();
            ExchangeService = World.Freeze<Mock<IExchangeService>>();
            BlacklistHub = World.Freeze<Mock<IBlacklistHub>>();
            BlacklistHub.Setup(x => x.GetBlacklistedAsync(It.IsAny<long>()))
                .Returns(Task.FromResult(new List<CharacterRelationStatus>()));

            Trade = World.Create<TradeService>();
        }

        [TestMethod]
        public async Task RequestingExchangeWhileInShopShouldBeIgnored()
        {
            await new Spec("Requesting exchange while in shop should be ignored")
                .Given(CharacterIsInShop)
                .WhenAsync(RequestingExchange)
                .Then(NoExchangeShouldBeOpened)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AskingAShopOwnerToTradeIsRefused()
        {
            await new Spec("Asking a shop owner to trade is refused")
                .Given(TargetIsInShop)
                .WhenAsync(RequestingExchange)
                .Then(ShouldBeTold_, Game18NConstString.CanNotTradeShopOwners)
                .And(TargetShouldNotBeAsked)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RequestingExchangeWhenTargetAlreadyInExchangeShouldFail()
        {
            await new Spec("Requesting exchange when target already in exchange should fail")
                .Given(TargetIsAlreadyInExchange)
                .WhenAsync(RequestingExchange)
                .Then(ShouldReceiveTradingWithSomeoneMessage)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RequestingExchangeWhenTargetBlocksExchangeShouldFail()
        {
            await new Spec("Requesting exchange when target blocks exchange should fail")
                .Given(TargetBlocksExchange)
                .WhenAsync(RequestingExchange)
                .Then(ShouldReceiveBlockingTradesMessage)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RequestingExchangeWithSelfShouldFail()
        {
            await new Spec("Requesting exchange with self should fail")
                .Given(TargetIsSelf)
                .WhenAsync(RequestingExchangeWithSelf)
                .Then(ShouldBeTold_, Game18NConstString.WantTradeYourself)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RequestingExchangeWhenTargetAllowsExchangeShouldInviteTarget()
        {
            await new Spec("Requesting exchange when target allows exchange should invite the target")
                .Given(TargetAllowsExchange)
                .WhenAsync(RequestingExchange)
                .Then(TargetShouldBeAskedToTrade)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RequestingExchangeWithSelfShouldNotOpenExchange()
        {
            await new Spec("Requesting exchange with self should not open an exchange")
                .Given(TargetIsSelf)
                .WhenAsync(RequestingExchangeWithSelf)
                .Then(NoExchangeShouldBeOpened)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RequestingExchangeWithBlacklistedPlayerShouldFail()
        {
            await new Spec("Requesting exchange with blacklisted player should fail")
                .Given(TargetIsBlacklisted)
                .WhenAsync(RequestingExchange)
                .Then(ShouldReceiveBlacklistedMessage)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AskingToTradeRightAfterAttackingIsRefused()
        {
            await new Spec("A player who attacked in the last 20 seconds cannot ask to trade")
                .Given(TargetAllowsExchange)
                .And(TheRequesterAttacked_SecondsAgo, 19)
                .WhenAsync(RequestingExchange)
                .Then(ShouldBeTold_, Game18NConstString.CanNotTradeDuringCombat)
                .And(TargetShouldNotBeAsked)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AskingSomeoneWhoWasJustHitIsRefused()
        {
            await new Spec("A player hit in the last 20 seconds cannot be asked to trade")
                .Given(TargetAllowsExchange)
                .And(TheTargetWasHit_SecondsAgo, 5)
                .WhenAsync(RequestingExchange)
                .Then(ShouldBeTold_, Game18NConstString.CanNotTradeSomeoneInCombat)
                .And(TargetShouldNotBeAsked)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TwentySecondsAfterTheLastHitTradingIsAllowedAgain()
        {
            await new Spec("Twenty seconds after the last attack a trade can be asked for again")
                .Given(TargetAllowsExchange)
                .And(TheRequesterAttacked_SecondsAgo, 20)
                .WhenAsync(RequestingExchange)
                .Then(TargetShouldBeAskedToTrade)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task CancellingExchangeShouldCloseExchange()
        {
            await new Spec("Cancelling exchange should close exchange")
                .Given(ExchangeIsOpen)
                .WhenAsync(CancellingExchange)
                .Then(ExchangeShouldBeClosed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ConfirmingWithoutAnOpenTradeConfirmsNothing()
        {
            await Trade.ConfirmAsync(Session);

            ExchangeService.Verify(x => x.ConfirmExchange(It.IsAny<PlayerComponentBundle>()), Times.Never);
            Assert.AreEqual(0, Session.LastPackets.Count);
        }

        [TestMethod]
        public async Task ConfirmingWhenThePartnerLeftTheMapConfirmsNothing()
        {
            ExchangeIsOpen();
            TargetSession.Character.MapInstance = World.GetBaseMap(0);

            await Trade.ConfirmAsync(Session);

            ExchangeService.Verify(x => x.ConfirmExchange(It.IsAny<PlayerComponentBundle>()), Times.Never);
        }

        [TestMethod]
        public async Task TheFirstToConfirmWaitsForThePartner()
        {
            ExchangeIsOpen();

            await Trade.ConfirmAsync(Session);

            ShouldBeTold_(Game18NConstString.TradeWaitingConfirm);
            ExchangeService.Verify(x => x.CloseExchange(It.IsAny<PlayerComponentBundle>(), It.IsAny<ExchangeResultType>()), Times.Never);
        }

        [TestMethod]
        public async Task ARefusedTradeTellsEachSideItsReasonAndClosesAsFailed()
        {
            ExchangeIsOpen();
            TheTradeIsClaimed();
            var ownReason = new InfoiPacket { Message = Game18NConstString.NotEnoughSpace };
            var partnerReason = new InfoiPacket { Message = Game18NConstString.NotEnoughSpaceForTrade };
            ExchangeService.Setup(x => x.ValidateExchange(It.IsAny<ClientSession>(), It.IsAny<PlayerComponentBundle>(),
                    It.IsAny<ExchangeData>(), It.IsAny<ExchangeData>()))
                .Returns(new Tuple<ExchangeResultType, Dictionary<long, NosCore.Packets.Interfaces.IPacket>?>(ExchangeResultType.Failure,
                    new Dictionary<long, NosCore.Packets.Interfaces.IPacket>
                    {
                        [Session.Character.CharacterId] = ownReason,
                        [TargetSession.Character.CharacterId] = partnerReason
                    }));

            await Trade.ConfirmAsync(Session);

            Assert.IsTrue(Session.LastPackets.Contains(ownReason));
            Assert.IsTrue(TargetSession.LastPackets.Contains(partnerReason));
            Assert.IsFalse(Session.LastPackets.Contains(partnerReason));
            ExchangeService.Verify(x => x.CloseExchange(It.IsAny<PlayerComponentBundle>(), ExchangeResultType.Failure), Times.Once);
            Assert.AreEqual(1, Session.LastPackets.OfType<ExcClosePacket>().Count());
            Assert.AreEqual(1, TargetSession.LastPackets.OfType<ExcClosePacket>().Count());
        }

        [TestMethod]
        public async Task ATransferThatFailsClosesTheTradeAsFailed()
        {
            World.Freeze<Mock<ITransferService>>()
                .Setup(x => x.TransferAsync(It.IsAny<PlayerComponentBundle>(), It.IsAny<TransferOffer>(),
                    It.IsAny<PlayerComponentBundle>(), It.IsAny<TransferOffer>()))
                .ReturnsAsync((List<KeyValuePair<long, IvnPacket>>?)null);
            Trade = World.Create<TradeService>();
            ExchangeIsOpen();
            TheTradeIsClaimed();
            ExchangeService.Setup(x => x.ValidateExchange(It.IsAny<ClientSession>(), It.IsAny<PlayerComponentBundle>(),
                    It.IsAny<ExchangeData>(), It.IsAny<ExchangeData>()))
                .Returns(new Tuple<ExchangeResultType, Dictionary<long, NosCore.Packets.Interfaces.IPacket>?>(ExchangeResultType.Success, null));

            await Trade.ConfirmAsync(Session);

            ExchangeService.Verify(x => x.CloseExchange(It.IsAny<PlayerComponentBundle>(), ExchangeResultType.Failure), Times.Once);
        }

        [TestMethod]
        public async Task CancellingWithoutAnOpenTradeCancelsNothing()
        {
            await CancellingExchange();

            ExchangeService.Verify(x => x.CancelExchangeAsync(It.IsAny<ClientSession>()), Times.Never);
        }

        [TestMethod]
        public async Task AcceptingATradeThatCannotOpenShowsNoWindow()
        {
            TargetAllowsExchange();
            ExchangeService.Setup(x => x.TakeRequest(It.IsAny<PlayerComponentBundle>(), It.IsAny<long>())).Returns(true);
            ExchangeService.Setup(x => x.OpenExchange(It.IsAny<PlayerComponentBundle>(), It.IsAny<PlayerComponentBundle>())).Returns(false);

            await Trade.AcceptAsync(Session, TargetSession.Character.VisualId);

            Assert.IsFalse(Session.LastPackets.OfType<ServerExcListPacket>().Any());
            Assert.IsFalse(TargetSession.LastPackets.OfType<ServerExcListPacket>().Any());
        }

        [TestMethod]
        [DataRow(true, Game18NConstString.CanNotTradeDuringCombat)]
        [DataRow(false, Game18NConstString.CanNotTradeSomeoneInCombat)]
        public async Task AcceptingATradeInCombatOpensNothing(bool acceptingFights, Game18NConstString message)
        {
            TargetAllowsExchange();
            if (acceptingFights)
            {
                TheRequesterAttacked_SecondsAgo(5);
            }
            else
            {
                TheTargetWasHit_SecondsAgo(5);
            }

            ExchangeService.Setup(x => x.TakeRequest(It.IsAny<PlayerComponentBundle>(), It.IsAny<long>())).Returns(true);

            await Trade.AcceptAsync(Session, TargetSession.Character.VisualId);

            NoExchangeShouldBeOpened();
            ShouldBeTold_(message);
        }

        [TestMethod]
        public async Task AcceptingATradeFromSomeoneOnTheBlacklistOpensNothing()
        {
            TargetIsBlacklisted();
            ExchangeService.Setup(x => x.TakeRequest(It.IsAny<PlayerComponentBundle>(), It.IsAny<long>())).Returns(true);

            await Trade.AcceptAsync(Session, TargetSession.Character.VisualId);

            NoExchangeShouldBeOpened();
        }

        [TestMethod]
        public async Task AskingToTradeWhileAlreadyTradingIsRefused()
        {
            await new Spec("Asking to trade while already trading is refused")
                .Given(ExchangeIsOpen)
                .WhenAsync(RequestingExchange)
                .Then(ShouldBeTold_, Game18NConstString.AlreadyTrading)
                .And(TargetShouldNotBeAsked)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARaidMemberCannotAskToTrade()
        {
            await new Spec("A raid member cannot ask to trade")
                .Given(TargetAllowsExchange)
                .And(TheRequesterIsInARaidTeam)
                .WhenAsync(RequestingExchange)
                .Then(ShouldBeTold_, Game18NConstString.RaidMembersCannotTrade)
                .And(TargetShouldNotBeAsked)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task NoOneCanAskARaidMemberToTrade()
        {
            await new Spec("No one can ask a raid member to trade")
                .Given(TargetAllowsExchange)
                .And(TheTargetIsInARaidTeam)
                .WhenAsync(RequestingExchange)
                .Then(ShouldBeTold_, Game18NConstString.CantTradeRaidMember)
                .And(TargetShouldNotBeAsked)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AcceptingAfterJoiningARaidOpensNothing()
        {
            TargetAllowsExchange();
            TheRequesterIsInARaidTeam();
            ExchangeService.Setup(x => x.TakeRequest(It.IsAny<PlayerComponentBundle>(), It.IsAny<long>())).Returns(true);

            await Trade.AcceptAsync(Session, TargetSession.Character.VisualId);

            NoExchangeShouldBeOpened();
        }

        [TestMethod]
        public async Task AcceptingAPlayerWhoHasJoinedARaidSinceOpensNothing()
        {
            TargetAllowsExchange();
            TheTargetIsInARaidTeam();
            ExchangeService.Setup(x => x.TakeRequest(It.IsAny<PlayerComponentBundle>(), It.IsAny<long>())).Returns(true);

            await Trade.AcceptAsync(Session, TargetSession.Character.VisualId);

            NoExchangeShouldBeOpened();
            ShouldBeTold_(Game18NConstString.CantTradeRaidMember);
        }

        private void TheRequesterIsInARaidTeam() =>
            Session.Character.JoinGroup(new Group(GroupType.Team, World.SessionGroupFactory));

        private void TheTargetIsInARaidTeam() =>
            TargetSession.Character.JoinGroup(new Group(GroupType.Team, World.SessionGroupFactory));

        [TestMethod]
        public async Task AcceptingWhileBlockingTradesOpensNothing()
        {
            TargetAllowsExchange();
            Session.Character.ExchangeBlocked = true;
            ExchangeService.Setup(x => x.TakeRequest(It.IsAny<PlayerComponentBundle>(), It.IsAny<long>())).Returns(true);

            await Trade.AcceptAsync(Session, TargetSession.Character.VisualId);

            NoExchangeShouldBeOpened();
        }

        private void TheTradeIsClaimed()
        {
            var own = Session.Character.Exchange.NotNull();
            var partner = TargetSession.Character.Exchange.NotNull();
            ExchangeService.Setup(x => x.ConfirmExchange(It.IsAny<PlayerComponentBundle>()))
                .Returns(new ClaimedExchange(own, partner));
            ExchangeService.Setup(x => x.CloseExchange(It.IsAny<PlayerComponentBundle>(), It.IsAny<ExchangeResultType>()))
                .Returns(new ExcClosePacket { Type = ExchangeResultType.Failure });
        }


        private void CharacterIsInShop()
        {
            Session.Character.Occupation = OccupationState.KeepingShop;
            Session.Character.MapInstance = World.GetBaseMap(1);
            TargetSession.Character.MapInstance = Session.Character.MapInstance;
        }

        private void TargetIsInShop()
        {
            Session.Character.MapInstance = World.GetBaseMap(1);
            TargetSession.Character.MapInstance = Session.Character.MapInstance;
            TargetSession.Character.Occupation = OccupationState.KeepingShop;
        }

        private void TargetIsAlreadyInExchange()
        {
            Session.Character.MapInstance = World.GetBaseMap(1);
            TargetSession.Character.MapInstance = Session.Character.MapInstance;
            TargetSession.Character.Occupation = OccupationState.Trading;
        }

        private void TargetBlocksExchange()
        {
            Session.Character.MapInstance = World.GetBaseMap(1);
            TargetSession.Character.MapInstance = Session.Character.MapInstance;
            TargetSession.Character.ExchangeBlocked = true;
        }

        private void TargetAllowsExchange()
        {
            Session.Character.MapInstance = World.GetBaseMap(1);
            TargetSession.Character.MapInstance = Session.Character.MapInstance;
            TargetSession.Character.ExchangeBlocked = false;
        }

        private void TargetIsSelf()
        {
            Session.Character.MapInstance = World.GetBaseMap(1);
        }

        private void TargetIsBlacklisted()
        {
            Session.Character.MapInstance = World.GetBaseMap(1);
            TargetSession.Character.MapInstance = Session.Character.MapInstance;
            var visualId = Session.Character.VisualId;
            var targetVisualId = TargetSession.Character.VisualId;
            BlacklistHub.Setup(x => x.GetBlacklistedAsync(visualId))
                .Returns(Task.FromResult(new List<CharacterRelationStatus>
                {
                    new() { CharacterId = targetVisualId }
                }));
        }

        private void ExchangeIsOpen()
        {
            Session.Character.MapInstance = World.GetBaseMap(1);
            TargetSession.Character.MapInstance = Session.Character.MapInstance;
            Assert.IsTrue(PlayerOccupation.TryStartTrade(Session.Character, TargetSession.Character));
            ExchangeService.Setup(x => x.CancelExchangeAsync(It.IsAny<ClientSession>())).ReturnsAsync(true);
        }

        private void TheRequesterAttacked_SecondsAgo(int seconds) =>
            Session.Character.LastAttack = World.Clock.GetCurrentInstant() - NodaTime.Duration.FromSeconds(seconds);

        private void TheTargetWasHit_SecondsAgo(int seconds) =>
            TargetSession.Character.LastDamaged = World.Clock.GetCurrentInstant() - NodaTime.Duration.FromSeconds(seconds);

        private void ShouldBeTold_(Game18NConstString message) =>
            Assert.AreEqual(message, Session.LastPackets.OfType<InfoiPacket>().Single().Message);

        private void TargetShouldNotBeAsked() =>
            Assert.IsFalse(TargetSession.LastPackets.OfType<Dlgi2Packet>().Any());

        private async Task RequestingExchange()
        {
            await Trade.RequestAsync(Session, TargetSession.Character.VisualId);
        }

        private async Task RequestingExchangeWithSelf()
        {
            await Trade.RequestAsync(Session, Session.Character.VisualId);
        }

        private async Task CancellingExchange()
        {
            await Trade.CancelAsync(Session);
        }

        private void NoExchangeShouldBeOpened()
        {
            ExchangeService.Verify(x => x.OpenExchange(It.IsAny<PlayerComponentBundle>(), It.IsAny<PlayerComponentBundle>()), Times.Never);
        }

        private void ShouldReceiveTradingWithSomeoneMessage()
        {
            var packet = Session.LastPackets.FirstOrDefault(s => s is Infoi2Packet) as Infoi2Packet;
            Assert.IsNotNull(packet);
            Assert.AreEqual(Game18NConstString.TradingWithSomeoneElse, packet.Message);
        }

        private void ShouldReceiveBlockingTradesMessage()
        {
            var packet = Session.LastPackets.FirstOrDefault(s => s is Infoi2Packet) as Infoi2Packet;
            Assert.IsNotNull(packet);
            Assert.AreEqual(Game18NConstString.BlockingTrades, packet.Message);
        }

        private void TargetShouldBeAskedToTrade()
        {
            var packet = TargetSession.LastPackets.OfType<Dlgi2Packet>().FirstOrDefault();
            Assert.IsNotNull(packet);
            Assert.AreEqual(Game18NConstString.WantAcceptTrade, packet.Question);
        }

        private void ShouldReceiveBlacklistedMessage()
        {
            var packet = Session.LastPackets.FirstOrDefault(s => s is SayiPacket) as SayiPacket;
            Assert.IsNotNull(packet);
            Assert.AreEqual(Game18NConstString.AlreadyBlacklisted, packet.Message);
        }

        private void ExchangeShouldBeClosed()
        {
            ExchangeService.Verify(x => x.CancelExchangeAsync(It.IsAny<ClientSession>()), Times.Once);
        }
    }
}
