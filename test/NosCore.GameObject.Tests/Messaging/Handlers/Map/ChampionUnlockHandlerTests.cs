//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.Map;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Messaging.Handlers.Map
{
    [TestClass]
    public class ChampionUnlockHandlerTests
    {
        private const short Archipelago = 1;
        private const short Elsewhere = 0;

        private TestWorld World;
        private ClientSession Session;
        private ChampionUnlockHandler Handler;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            World.Inject(new List<TeleporterDto>
            {
                new() { MapNpcId = 1, Runner = NrunRunnerType.GoToForgottenArchipelago, Index = 0, MapId = Archipelago },
                new() { MapNpcId = 1, Runner = NrunRunnerType.Teleport, Index = 0, MapId = Elsewhere },
            });
            Handler = World.Create<ChampionUnlockHandler>();
        }

        [TestMethod]
        [DataRow(85)]
        [DataRow(88)]
        public async Task TheArchipelagoOpensChampionLevels(int level)
        {
            await new Spec("Arriving in the Forgotten Archipelago from level 85 opens champion levels")
                .Given(TheCharacterIsLevel_WithChampionLevel_, level, 0)
                .WhenAsync(TheCharacterArrivesOn_, Archipelago)
                .Then(TheChampionLevelShouldBe_, 1)
                .And(TheUnlockShouldBeTold_Times, 1)
                .And(TheBarsShouldShowChampionLevel_, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACharacterBelowTheLevelStaysWithoutChampionLevels()
        {
            await new Spec("A character below level 85 arrives without opening champion levels")
                .Given(TheCharacterIsLevel_WithChampionLevel_, 84, 0)
                .WhenAsync(TheCharacterArrivesOn_, Archipelago)
                .Then(TheChampionLevelShouldBe_, 0)
                .And(TheUnlockShouldBeTold_Times, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AChampionKeepsTheirLevel()
        {
            await new Spec("A champion who comes back keeps their champion level")
                .Given(TheCharacterIsLevel_WithChampionLevel_, 90, 12)
                .WhenAsync(TheCharacterArrivesOn_, Archipelago)
                .Then(TheChampionLevelShouldBe_, 12)
                .And(TheUnlockShouldBeTold_Times, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnotherMapOpensNothing()
        {
            await new Spec("Arriving on any other map opens no champion levels")
                .Given(TheCharacterIsLevel_WithChampionLevel_, 85, 0)
                .WhenAsync(TheCharacterArrivesOn_, Elsewhere)
                .Then(TheChampionLevelShouldBe_, 0)
                .And(TheUnlockShouldBeTold_Times, 0)
                .ExecuteAsync();
        }

        private void TheCharacterIsLevel_WithChampionLevel_(int level, int championLevel)
        {
            Session.Character.Level = (byte)level;
            Session.Character.HeroLevel = (byte)championLevel;
            Session.LastPackets.Clear();
        }

        private Task TheCharacterArrivesOn_(short mapId) =>
            Handler.HandleAsync(new MapInstanceEnteredEvent(Session, World.GetBaseMap(mapId), World.GetBaseMap(Elsewhere)));

        private void TheChampionLevelShouldBe_(int level) => Assert.AreEqual((byte)level, Session.Character.HeroLevel);

        private void TheUnlockShouldBeTold_Times(int times) =>
            Assert.AreEqual(times, Session.LastPackets.OfType<MsgiPacket>().Count(m => m.Message == Game18NConstString.HeroLevelUnlocked));

        private void TheBarsShouldShowChampionLevel_(int level) =>
            Assert.AreEqual((byte)level, Session.LastPackets.OfType<LevPacket>().Single().HeroLevel);
    }
}
