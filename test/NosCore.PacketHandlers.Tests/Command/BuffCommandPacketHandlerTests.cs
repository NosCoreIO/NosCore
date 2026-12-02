//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.CommandPackets;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.PacketHandlers.Command;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Tests.Shared;
using SpecLight;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Tests.Command
{
    [TestClass]
    public class BuffCommandPacketHandlerTests
    {
        private const short CardId = 378;
        private TestWorld World;
        private BuffService Buffs;
        private BuffCommandPacketHandler Handler;
        private ClientSession Session;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            var cards = World.Freeze<Mock<ICardCatalog>>();
            cards.Setup(c => c.GetCard(CardId)).Returns(new CardDto { CardId = CardId, Duration = 6000 });
            cards.Setup(c => c.GetCardBCards(It.IsAny<short>())).Returns(Array.Empty<BCardDto>());
            Buffs = World.Create<BuffService>();
            World.Inject<IBuffService>(Buffs);
            Handler = World.Create<BuffCommandPacketHandler>();
        }

        [TestMethod]
        public async Task TheGameMasterGetsTheBuffForItsDuration()
        {
            await new Spec("The game master gets the buff for as long as the card lasts")
                .WhenAsync(Buffing_, CardId)
                .Then(TheBuffShouldLast_Seconds, 600)
                .And(ItsIconShouldShow)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnUnknownCardChangesNothing()
        {
            await new Spec("An unknown card gives no buff")
                .WhenAsync(Buffing_, (short)9999)
                .Then(TheGameMasterShouldHaveNoBuff)
                .ExecuteAsync();
        }

        private Task Buffing_(short cardId) => Handler.ExecuteAsync(new BuffCommandPacket { CardId = cardId }, Session);

        private void TheBuffShouldLast_Seconds(int seconds)
        {
            var buff = Buffs.GetActiveBuffs(Session.Character).Single();
            Assert.AreEqual((CardId, seconds), (buff.CardId, (int)(buff.ExpiresAt - World.Clock.GetCurrentInstant()).TotalSeconds));
        }

        private void ItsIconShouldShow() =>
            Assert.AreEqual(CardId, Session.Character.MapInstance.LastPackets.OfType<BfPacket>().Single().Buff?.BuffId);

        private void TheGameMasterShouldHaveNoBuff() =>
            Assert.IsFalse(Buffs.GetActiveBuffs(Session.Character).Any());
    }
}
