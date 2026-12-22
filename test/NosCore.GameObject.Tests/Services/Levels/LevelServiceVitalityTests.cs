//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.ExperienceService;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.Levels
{
    [TestClass]
    public class LevelServiceVitalityTests
    {
        private const int MaxHpAtNewLevel = 4321;
        private const int MaxMpAtNewLevel = 1234;

        private TestWorld World;
        private ClientSession Session;
        private Mock<IVitalityService> Vitality;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            Vitality = World.Freeze<Mock<IVitalityService>>();
            Vitality.Setup(v => v.Refresh(It.IsAny<PlayerComponentBundle>()))
                .Callback<PlayerComponentBundle>(c =>
                {
                    c.MaxHp = MaxHpAtNewLevel;
                    c.MaxMp = MaxMpAtNewLevel;
                })
                .Returns(true);
        }

        [TestMethod]
        public async Task ASetLevelFillsTheBarsOfTheNewLevel()
        {
            await new Spec("A set level fills the bars of the new level")
                .WhenAsync(SettingTheLevelTo30)
                .Then(TheBarsAreFullAtTheNewMaximum)
                .And(TheStatBarShowsTheNewMaximum)
                .ExecuteAsync();
        }

        private Task SettingTheLevelTo30() => World.Create<LevelService>().SetLevelAsync(Session.Character, 30);

        private void TheBarsAreFullAtTheNewMaximum()
        {
            Assert.AreEqual(MaxHpAtNewLevel, Session.Character.Hp);
            Assert.AreEqual(MaxMpAtNewLevel, Session.Character.Mp);
        }

        private void TheStatBarShowsTheNewMaximum() =>
            PacketAssert.AreEqual(Session.Character.GenerateStat(), Session.LastPackets.OfType<StatPacket>().Last());
    }
}
