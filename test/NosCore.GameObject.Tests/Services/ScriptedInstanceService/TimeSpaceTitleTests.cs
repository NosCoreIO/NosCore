//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.Instances.Abstractions;
using NosCore.Packets.ServerPackets.Event;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Services.ScriptedInstanceService
{
    [TestClass]
    public class TimeSpaceTitleTests
    {
        private const short TimeSpaceId = 63;

        private TestWorld World;
        private ClientSession _session;
        private GameObject.Services.ScriptedInstanceService.ScriptedInstance _entrance;

        private sealed class Script : InstanceScript
        {
            public Script() => Definition = InstanceDefinitionBuilder.Named(TimeSpaceId, LanguageKey.TIMESPACE_63_TITLE).Build();
        }

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _entrance = new GameObject.Services.ScriptedInstanceService.ScriptedInstance { Logic = new Script() };
            World.Freeze<Mock<IScriptedInstanceService>>().Setup(s => s.LoadAsync(_entrance)).ReturnsAsync(true);
        }

        [TestMethod]
        public async Task TheWindowShowsTheTitleInTheViewersLanguage()
        {
            await new Spec("A French account opening time-space 63's stone reads its French title")
                .Given(TheAccountLanguageIs_, RegionType.FR)
                .WhenAsync(TheStoneIsShown)
                .Then(TheTitleAndDescriptionShouldBe_, World.GameLanguageLocalizer[LanguageKey.TIMESPACE_63_TITLE, RegionType.FR].Value)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnotherLanguageGetsItsOwnTitle()
        {
            await new Spec("An English account opening the same stone reads the English title")
                .Given(TheAccountLanguageIs_, RegionType.EN)
                .WhenAsync(TheStoneIsShown)
                .Then(TheTitleAndDescriptionShouldBe_, World.GameLanguageLocalizer[LanguageKey.TIMESPACE_63_TITLE, RegionType.EN].Value)
                .ExecuteAsync();
        }

        private void TheAccountLanguageIs_(RegionType language) => _session.Account.Language = language;

        private Task TheStoneIsShown() => World.Create<TimeSpaceEntryService>().ShowAsync(_session, _entrance);

        private void TheTitleAndDescriptionShouldBe_(string title)
        {
            var shown = _session.LastPackets.OfType<RbrPacket>().Single().TitleAndDescription;
            Assert.AreEqual(title, shown?.Title);
            Assert.AreEqual(title, shown?.Description);
        }
    }
}
