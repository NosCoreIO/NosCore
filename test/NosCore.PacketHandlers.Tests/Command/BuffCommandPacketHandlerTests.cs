//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Packets.Enumerations;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.CommandPackets;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.PacketHandlers.Command;
using NosCore.Tests.Shared;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Tests.Command
{
    // How long a buff lasts and how it shows is tested on BuffService; these check what the command asks of it.
    [TestClass]
    public class BuffCommandPacketHandlerTests
    {
        private const short CardId = 140;
        private TestWorld World;
        private ClientSession Session;
        private Mock<IBuffService> Buffs;
        private readonly BCardDto[] CardEffects = [new BCardDto { CardId = CardId }];

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            var cards = World.Freeze<Mock<ICardCatalog>>();
            cards.Setup(c => c.GetCard(CardId)).Returns(new CardDto { CardId = CardId, Duration = 6000 });
            cards.Setup(c => c.GetCardBCards(CardId)).Returns(CardEffects);
            Buffs = World.Freeze<Mock<IBuffService>>();
        }

        [TestMethod]
        public async Task TheGameMasterBuffsItselfWithTheCard()
        {
            await World.Create<BuffCommandPacketHandler>().ExecuteAsync(new BuffCommandPacket { CardId = CardId }, Session);

            var id = Session.Character.VisualId;
            Buffs.Verify(s => s.ApplyAsync(It.Is<IAliveEntity>(t => t.VisualId == id), It.Is<CardDto>(c => c.CardId == CardId),
                CardEffects, It.Is<IAliveEntity>(c => c.VisualId == id), -1), Times.Once);
        }

        [TestMethod]
        public async Task AnUnknownCardGivesNoBuff()
        {
            await World.Create<BuffCommandPacketHandler>().ExecuteAsync(new BuffCommandPacket { CardId = 9999 }, Session);

            Buffs.VerifyNoOtherCalls();
            Assert.AreEqual(Game18NConstString.CanNotFind, Session.LastPackets.OfType<Infoi2Packet>().Single().Message);
        }
    }
}
