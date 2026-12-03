//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Core.Services.IdService;
using NosCore.Data.CommandPackets;
using NosCore.Data.Enumerations.Character;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.MateService;
using NosCore.PacketHandlers.Command;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Shared.I18N;
using NosCore.Tests.Shared;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Tests.Command
{
    [TestClass]
    public class MateCommandPacketHandlerTests
    {
        private const short PetVNum = 417;
        private const short PartnerVNum = 317;
        private TestWorld World;
        private MateCommandPacketHandler Handler;
        private ClientSession Session;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            var monsters = new List<NpcMonsterDto>
            {
                new() { NpcMonsterVNum = PetVNum, MaxHp = 500, MaxMp = 200 },
                new() { NpcMonsterVNum = PartnerVNum, MaxHp = 900, MaxMp = 300 },
            };
            World.Inject(monsters);
            World.Inject<INpcMonsterCatalog>(new NpcMonsterCatalog(monsters));
            World.Inject<IMateService>(new MateService(World.MateDao, new NpcMonsterCatalog(monsters), new IdService<Mate>(1),
                World.Create<MateStatsService>(), NullLogger<MateService>.Instance,
                new Mock<ILogLanguageLocalizer<LogLanguageKey>>().Object));
            Handler = World.Create<MateCommandPacketHandler>();
        }

        private Task GiveAsync(short vnum, MateType type, byte? level = null) =>
            Handler.ExecuteAsync(new MateCommandPacket { VNum = vnum, MateType = type, Level = level }, Session);

        [TestMethod]
        public async Task TheGameMastersNewPetJoinsItsTeamBesideIt()
        {
            await GiveAsync(PetVNum, MateType.Pet);

            var mate = Session.Character.Mates.Values.Single();
            Assert.AreEqual((PetVNum, MateType.Pet, true), ((short)mate.VNum, mate.MateType, mate.IsTeamMember));
            Assert.IsNotNull(mate.Entity);
            Assert.AreEqual(1, World.MateDao.LoadAll().Count());
        }

        [TestMethod]
        public async Task APartnerTakesItsOwnPlaceInTheTeam_AtTheLevelAsked()
        {
            await GiveAsync(PetVNum, MateType.Pet);
            await GiveAsync(PartnerVNum, MateType.Partner, 30);

            var partner = Session.Character.Mates.Values.Single(m => m.MateType == MateType.Partner);
            Assert.AreEqual((true, (byte)30), (partner.IsTeamMember, partner.Level));
        }

        [TestMethod]
        public async Task ASecondPet_StaysOutOfTheTeam()
        {
            await GiveAsync(PetVNum, MateType.Pet);
            await GiveAsync(PetVNum, MateType.Pet);

            Assert.AreEqual(1, Session.Character.Mates.Values.Count(m => m.IsTeamMember));
            Assert.AreEqual(1, Session.Character.Mates.Values.Count(m => m.Entity != null));
        }

        [TestMethod]
        public async Task AnUnknownMonsterGivesNothing()
        {
            await GiveAsync(9999, MateType.Pet);

            Assert.AreEqual(0, Session.Character.Mates.Count);
        }
    }
}
