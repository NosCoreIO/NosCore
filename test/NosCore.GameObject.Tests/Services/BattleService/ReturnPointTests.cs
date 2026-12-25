//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using NosCore.GameObject.Ecs;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Interaction;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.MapInstanceAccessService;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    [TestClass]
    public class ReturnPointTests
    {
        private const short Act1Map = 2550;
        private const short UntypedMap = 9999;
        private const short Act5Map = 2567;
        private List<RespawnDto> _respawns;
        private PlayerComponentBundle _character;
        private RespawnService _service;

        [TestInitialize]
        public async Task SetupAsync()
        {
            var world = await TestWorld.CreateAsync();
            _character = (await world.CreateSessionAsync()).Character;
            _respawns = _character.Respawns;
            _respawns.Clear();
            _service = new RespawnService(
                new List<MapTypeMapDto>
                {
                    new() { MapId = Act1Map, MapTypeId = MapTypeType.Act1 },
                    new() { MapId = Act5Map, MapTypeId = MapTypeType.Act51 },
                },
                new List<MapTypeDto>
                {
                    new()
                    {
                        MapTypeId = MapTypeType.Act1,
                        RespawnMapTypeId = RespawnType.DefaultAct1,
                        ReturnMapTypeId = RespawnType.ReturnAct1
                    },
                    new()
                    {
                        MapTypeId = MapTypeType.Act51,
                        RespawnMapTypeId = RespawnType.DefaultAct5,
                        ReturnMapTypeId = RespawnType.ReturnAct5
                    },
                },
                new List<RespawnMapTypeDto>(), Mock.Of<IMapInstanceAccessorService>(),
                new NosCore.GameObject.Services.BattleService.RandomProvider());
        }

        [TestMethod]
        public void NoReturnPointUntilOneIsSaved()
        {
            Assert.IsNull(_service.GetReturnPoint(_character, Act1Map));
        }

        [TestMethod]
        public void SavedReturnPointIsReturned()
        {
            _service.SetReturnPoint(_character, Act1Map, 20, 33);

            Assert.AreEqual(((short)Act1Map, (short)20, (short)33), _service.GetReturnPoint(_character, Act1Map));
        }

        [TestMethod]
        public void ReturnPointIsKeptApartFromThePlaceOfRevival()
        {
            _service.SetRespawnPoint(_character, Act1Map, 5, 5);
            _service.SetReturnPoint(_character, Act1Map, 20, 33);
            _service.SetReturnPoint(_character, Act1Map, 21, 34);

            Assert.AreEqual(2, _respawns.Count);
            Assert.AreEqual(((short)Act1Map, (short)21, (short)34), _service.GetReturnPoint(_character, Act1Map));
            Assert.AreEqual((short)5, _respawns.Find(r => r.RespawnMapTypeId == RespawnType.DefaultAct1).NotNull().X);
        }

        [TestMethod]
        public void APointInAnotherGroupReplacesTheLast()
        {
            _service.SetRespawnPoint(_character, Act1Map, 5, 5);
            _service.SetReturnPoint(_character, Act1Map, 76, 59);
            _service.SetReturnPoint(_character, Act5Map, 16, 4);

            Assert.IsNull(_service.GetReturnPoint(_character, Act1Map));
            Assert.AreEqual(((short)Act5Map, (short)16, (short)4), _service.GetReturnPoint(_character, Act5Map));
            Assert.IsTrue(_service.HasReturnPoint(_character));
            Assert.AreEqual(2, _respawns.Count);
        }

        [TestMethod]
        public void NoPointHeldUntilOneIsSaved()
        {
            _service.SetRespawnPoint(_character, Act1Map, 5, 5);

            Assert.IsFalse(_service.HasReturnPoint(_character));
        }

        [TestMethod]
        public void MapWithoutTypeSharesTheAct1ReturnPoint()
        {
            _service.SetReturnPoint(_character, UntypedMap, 20, 33);

            Assert.AreEqual(RespawnType.ReturnAct1, _respawns.Single().RespawnMapTypeId);
            Assert.AreEqual(((short)UntypedMap, (short)20, (short)33), _service.GetReturnPoint(_character, Act1Map));
        }
    }
}
