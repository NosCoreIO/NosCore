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
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.ItemInfoService;
using NosCore.GameObject.Services.UpgradeService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.UpgradeService
{
    [TestClass]
    public class UpgradeAnnouncementServiceTests
    {
        private const short CardVNum = 912;

        private TestWorld World;
        private ClientSession _upgrader;
        private ClientSession _bystander;
        private SpecialistInstance _card;
        private UpgradeAnnouncementService _service;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _upgrader = await World.CreateSessionAsync();
            _bystander = await World.CreateSessionAsync();
            Register(_upgrader);
            Register(_bystander);
            _card = new SpecialistInstance(new Item
            {
                VNum = CardVNum, Type = NoscorePocketType.Equipment, ItemType = ItemType.Specialist,
                EquipmentSlot = EquipmentType.Sp,
            })
            {
                Amount = 1,
                Upgrade = 15,
                SpLevel = 99,
            };
            World.Inject<IItemInfoService>(World.Create<GameObject.Services.ItemInfoService.ItemInfoService>());
            _service = World.Create<UpgradeAnnouncementService>();
        }

        [TestMethod]
        public async Task EveryPlayerIsToldOfTheUpgrade()
        {
            await new Spec("Every player gets the upgrade line naming the player, the card and its level")
                .WhenAsync(TheCardIsAnnounced)
                .Then(TheBystanderGetsTheUpgradeLine)
                .And(TheBystanderSeesTheCard)
                .ExecuteAsync();
        }

        private Task TheCardIsAnnounced() => _service.AnnounceAsync(_upgrader, _card, 15);

        private void TheBystanderGetsTheUpgradeLine() =>
            PacketAssert.AreEqual(new Msgi2Packet
            {
                Type = MessageType.DefaultAndNotification,
                Message = Game18NConstString.PetUpgradedSkill,
                ArgumentType = 15,
                Game18NArguments = { _upgrader.Character.Name, CardVNum, (byte)15 },
            }, _bystander.LastPackets.OfType<Msgi2Packet>().Single());

        private void TheBystanderSeesTheCard()
        {
            var line = _bystander.LastPackets.OfType<SayItemtPacket>().Single();
            Assert.AreEqual((VisualType.Player, _upgrader.Character.VisualId, (byte)16, (byte)4, CardVNum),
                (line.VisualType, line.VisualId, line.OratorSlot, line.Type, line.ItemVNum));
            Assert.IsInstanceOfType<SlInfoPacket>(line.ItemInfo);
        }

        private void Register(ClientSession session) =>
            World.SessionRegistry.Register(new SessionInfo
            {
                ChannelId = session.Channel.NotNull().Id,
                SessionId = session.SessionId,
                Sender = session,
                AccountName = session.Account.Name,
                Disconnect = () => Task.CompletedTask,
                CharacterId = session.Character.CharacterId,
                MapInstanceId = session.Character.MapInstance.MapInstanceId,
            });
    }
}
