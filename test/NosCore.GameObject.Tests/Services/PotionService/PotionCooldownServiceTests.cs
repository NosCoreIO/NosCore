//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NodaTime;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.PotionService;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.PotionService
{
    [TestClass]
    public class PotionCooldownServiceTests
    {
        private const short OtherMapId = 145;

        private readonly List<MapTypeMapDto> _mapTypeMaps = new();
        private readonly List<MapTypeDto> _mapTypes = new();
        private TestWorld World;
        private ClientSession Session;
        private GameObject.Services.PotionService.PotionCooldownService Service;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            World.Inject(_mapTypeMaps);
            World.Inject(_mapTypes);
            Service = World.Create<GameObject.Services.PotionService.PotionCooldownService>();
        }

        [TestMethod]
        public async Task APotionIsReadyAfterTheDefaultDelay()
        {
            await new Spec("On a map of no type the next potion is ready 300 ms after the last")
                .Given(APotionIsDrunk)
                .And(_MillisecondsPass, 299)
                .Then(TheNextPotionIs_, false)
                .And(_MillisecondsPass, 1)
                .Then(TheNextPotionIs_, true)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheLongestDelayOfTheMapsTypesApplies()
        {
            await new Spec("A map of two types waits for the longer of their delays")
                .Given(TheMapIsOfType_WithDelay_, MapTypeType.Act4, (short)1000)
                .And(TheMapIsOfType_WithDelay_, MapTypeType.Act52, (short)2000)
                .And(APotionIsDrunk)
                .And(_MillisecondsPass, 1999)
                .Then(TheNextPotionIs_, false)
                .And(_MillisecondsPass, 1)
                .Then(TheNextPotionIs_, true)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ATypeOfAnotherMapDoesNotApply()
        {
            await new Spec("A delay set on another map's type does not hold the potion back")
                .Given(AnotherMapIsOfType_WithDelay_, MapTypeType.Act4, (short)5000)
                .And(APotionIsDrunk)
                .And(_MillisecondsPass, 300)
                .Then(TheNextPotionIs_, true)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AShorterDelayThanTheDefaultApplies()
        {
            await new Spec("A map type with a delay shorter than the default uses its own")
                .Given(TheMapIsOfType_WithDelay_, MapTypeType.Act4, (short)100)
                .And(APotionIsDrunk)
                .And(_MillisecondsPass, 100)
                .Then(TheNextPotionIs_, true)
                .ExecuteAsync();
        }

        private void TheMapIsOfType_WithDelay_(MapTypeType type, short delay) =>
            AddType(Session.Character.MapInstance.Map.MapId, type, delay);

        private void AnotherMapIsOfType_WithDelay_(MapTypeType type, short delay) => AddType(OtherMapId, type, delay);

        private void AddType(short mapId, MapTypeType type, short delay)
        {
            _mapTypes.Add(new MapTypeDto { MapTypeId = type, PotionDelay = delay });
            _mapTypeMaps.Add(new MapTypeMapDto { MapId = mapId, MapTypeId = type });
        }

        private void APotionIsDrunk() => Service.Start(Session.Character);

        private void _MillisecondsPass(int ms) => World.Clock.Advance(Duration.FromMilliseconds(ms));

        private void TheNextPotionIs_(bool ready) => Assert.AreEqual(ready, Service.IsReady(Session.Character));
    }
}
