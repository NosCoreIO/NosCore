//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.Quest;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.QuestService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Messaging.Handlers.Quest
{
    [TestClass]
    public class QuestDignityHandlerTests
    {
        private TestWorld World;
        private ClientSession _session;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _session.Character.Level = 11;
        }

        [TestMethod]
        [DataRow((short)0, (short)50)]
        [DataRow((short)50, (short)100)]
        public async Task CompletingAQuestGivesBackFiftyDignity(short before, short after)
        {
            await new Spec("Completing a quest gives back 50 dignity, announced, and moves the bar")
                .Given(TheCharacterHas_Dignity, before)
                .WhenAsync(AQuestIsCompleted)
                .Then(TheCharacterShouldHave_Dignity, after)
                .And(TheBarShouldShow_Dignity, after)
                .And(TheGainOf_ShouldBeAnnounced, (short)50)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AGainCutByTheMaximumIsNotAnnounced()
        {
            await new Spec("A quest completed near the maximum fills dignity to it without a line")
                .Given(TheCharacterHas_Dignity, (short)89)
                .WhenAsync(AQuestIsCompleted)
                .Then(TheCharacterShouldHave_Dignity, (short)100)
                .And(TheBarShouldShow_Dignity, (short)100)
                .And(NothingShouldBeAnnounced)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ATimeSpaceQuestRestoresDignityToTheMaximum()
        {
            await new Spec("Completing a time-space quest puts dignity back at the maximum, however low it was")
                .Given(TheCharacterHas_Dignity, (short)-72)
                .WhenAsync(ATimeSpaceQuestIsCompleted)
                .Then(TheCharacterShouldHave_Dignity, (short)100)
                .And(TheBarShouldShow_Dignity, (short)100)
                .And(NothingShouldBeAnnounced)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AtTheMaximumTheBarIsStillSent()
        {
            await new Spec("A quest completed at the maximum leaves dignity there and still refreshes the bar")
                .Given(TheCharacterHas_Dignity, (short)100)
                .WhenAsync(AQuestIsCompleted)
                .Then(TheCharacterShouldHave_Dignity, (short)100)
                .And(TheBarShouldShow_Dignity, (short)100)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ANewCharacterGainsNoDignityFromAQuest()
        {
            await new Spec("Below level 11 a completed quest leaves dignity where it was")
                .Given(TheCharacterIsLevel_, (byte)10)
                .And(TheCharacterHas_Dignity, (short)0)
                .WhenAsync(AQuestIsCompleted)
                .Then(TheCharacterShouldHave_Dignity, (short)0)
                .And(TheBarShouldNotMove)
                .ExecuteAsync();
        }

        private void TheCharacterIsLevel_(byte level) => _session.Character.Level = level;

        private void TheBarShouldNotMove() => Assert.IsFalse(_session.LastPackets.OfType<FdPacket>().Any());

        private void TheCharacterHas_Dignity(short dignity) => _session.Character.Dignity = dignity;

        private Task AQuestIsCompleted() => CompleteAsync(QuestType.Dialog1);

        private Task ATimeSpaceQuestIsCompleted() => CompleteAsync(QuestType.TimesSpace);

        private Task CompleteAsync(QuestType type) => World.Create<QuestDignityHandler>().Handle(new QuestCompletedEvent(_session.Character,
            new CharacterQuest { QuestId = 1527, Quest = new GameObject.Services.QuestService.Quest { QuestId = 1527, QuestType = type, QuestObjectives = [] } }));

        private void TheGainOf_ShouldBeAnnounced(short amount) =>
            PacketAssert.AreEqual(new SayiPacket
            {
                VisualType = VisualType.Player,
                VisualId = _session.Character.CharacterId,
                Type = SayColorType.Red,
                Message = Game18NConstString.DignityIncreased,
                ArgumentType = 4,
                Game18NArguments = { amount }
            }, _session.LastPackets.OfType<SayiPacket>().Single());

        private void TheCharacterShouldHave_Dignity(short dignity) => Assert.AreEqual(dignity, _session.Character.Dignity);

        private void TheBarShouldShow_Dignity(short dignity) =>
            Assert.AreEqual(dignity, _session.LastPackets.OfType<FdPacket>().Single().Dignity);

        private void NothingShouldBeAnnounced() => Assert.IsFalse(_session.LastPackets.OfType<SayiPacket>().Any());
    }
}
