//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Messaging;
using NosCore.Algorithm.LoyaltyService;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Core.Services.IdService;
using NosCore.Data.Enumerations.Character;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Ecs.Lifecycles;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.MateService;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Shared.I18N;
using NosCore.Tests.Shared;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Services.MateService
{
    [TestClass]
    public class GiveMateTests
    {
        private const short PetVNum = 417;
        private const short PartnerVNum = 317;
        private TestWorld World;
        private IMateService Mates;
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
            Mates = new NosCore.GameObject.Services.MateService.MateService(World.MateDao, new NpcMonsterCatalog(monsters), new IdService<Mate>(1),
                World.Create<MateStatsService>(), NullLogger<NosCore.GameObject.Services.MateService.MateService>.Instance,
                TestLocalizers.Log, World.Create<PartnerSkillCatalog>(), new LoyaltyService(), World.Create<IGameEventDispatcher>(), World.Create<TeamPresenceService>(), World.Create<ICardCatalog>());
        }

        private Task GiveAsync(short vnum, MateType type, byte level = 1) =>
            Mates.GiveAsync(Session.Character, vnum, type, level);

        [TestMethod]
        public async Task TheGameMastersNewPetJoinsItsTeamBesideIt()
        {
            await GiveAsync(PetVNum, MateType.Pet);

            var mate = Session.Character.Mates.Values.Single();
            Assert.AreEqual((PetVNum, MateType.Pet, true), ((short)mate.VNum, mate.MateType, mate.IsTeamMember));
            Assert.IsNotNull(mate.Entity);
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
        [DataRow(true)]
        [DataRow(false)]
        public async Task AMateGivenToARiderOrAHiddenPlayerStaysOffTheMap(bool rides)
        {
            if (rides)
            {
                Session.Character.Mount();
            }
            else
            {
                Session.Character.Invisible = true;
            }

            await GiveAsync(PetVNum, MateType.Pet);

            var mate = Session.Character.Mates.Values.Single();
            Assert.IsTrue(mate.IsTeamMember);
            Assert.IsNull(mate.Entity);
        }

        [TestMethod]
        public async Task AnUnknownMonsterGivesNothing()
        {
            await GiveAsync(9999, MateType.Pet);

            Assert.AreEqual(0, Session.Character.Mates.Count);
        }
    }
}
