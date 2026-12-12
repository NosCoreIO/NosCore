//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations.Character;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.MateService;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.MateService
{
    [TestClass]
    public class TeamBlessingServiceTests
    {
        // Bushtail Blessing in team.dat: Brown Bushi, Boxer Bushi, Pumpkin Bushtail and Cowboy Bushtail.
        private const short BlessingCardId = 1000;
        private const short BrownBushi = 156;
        private const short BoxerBushi = 769;
        private const short PumpkinBushtail = 1384;
        private const short CowboyBushtail = 844;

        private TestWorld World;
        private ClientSession Session;
        private BuffService Buffs;
        private Mate Pet;
        private Mate Partner;
        private readonly List<TeamBlessingDto> Blessings = [];
        private readonly List<MapTypeMapDto> MapTypes = [];

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            var cards = World.Freeze<Mock<ICardCatalog>>();
            cards.Setup(c => c.GetCard(BlessingCardId)).Returns(new CardDto { CardId = BlessingCardId, Duration = 400 });
            cards.Setup(c => c.GetCardBCards(It.IsAny<short>())).Returns(new List<BCardDto>());
            Buffs = World.Create<BuffService>();
            World.Inject<IBuffService>(Buffs);
            World.Inject(Blessings);
            World.Inject(MapTypes);
            World.Inject(new[] { BrownBushi, BoxerBushi, PumpkinBushtail, CowboyBushtail }
                .Select((vnum, i) => new TeamBlessingMemberDto { TeamBlessingMemberId = 10 + i, TeamBlessingId = 1, NpcMonsterVNum = vnum })
                .ToList());
        }

        [TestMethod]
        public async Task TheWholeTeamBlessesTheNosMatesInTheSpire()
        {
            await new Spec("Owning the four NosMates of a team blesses the NosMates out in the Celestial Spire")
                .Given(TheBlessingGoesTo_, TeamBlessingTarget.NosMates)
                .AndAsync(TheCharacterOwnsTheWholeTeam)
                .And(TheCharacterStandsInTheSpire)
                .WhenAsync(TheBlessingsAreRefreshed)
                .Then(ThePetIsBlessed_, true)
                .And(ThePartnerIsBlessed_, true)
                .And(TheCharacterIsBlessed_, false)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnIncompleteTeamBlessesNobody()
        {
            await new Spec("Missing one NosMate of the team blesses nobody")
                .Given(TheBlessingGoesTo_, TeamBlessingTarget.Everyone)
                .AndAsync(TheCharacterOwnsTheTeamBut_, CowboyBushtail)
                .And(TheCharacterStandsInTheSpire)
                .WhenAsync(TheBlessingsAreRefreshed)
                .Then(TheCharacterIsBlessed_, false)
                .And(ThePetIsBlessed_, false)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASpireBlessingStaysInTheSpire()
        {
            await new Spec("A Celestial Spire blessing does nothing outside the Spire")
                .Given(TheBlessingGoesTo_, TeamBlessingTarget.Everyone)
                .AndAsync(TheCharacterOwnsTheWholeTeam)
                .WhenAsync(TheBlessingsAreRefreshed)
                .Then(TheCharacterIsBlessed_, false)
                .And(ThePetIsBlessed_, false)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task LeavingTheSpireEndsTheBlessing()
        {
            await new Spec("Leaving the Celestial Spire takes the blessing off the character")
                .Given(TheBlessingGoesTo_, TeamBlessingTarget.Character)
                .AndAsync(TheCharacterOwnsTheWholeTeam)
                .And(TheCharacterStandsInTheSpire)
                .AndAsync(TheBlessingsAreRefreshed)
                .WhenAsync(TheCharacterLeavesTheSpire)
                .Then(TheCharacterIsBlessed_, false)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACharacterBlessingSkipsTheNosMates()
        {
            await new Spec("A blessing for the character leaves the NosMates out")
                .Given(TheBlessingGoesTo_, TeamBlessingTarget.Character)
                .AndAsync(TheCharacterOwnsTheWholeTeam)
                .And(TheCharacterStandsInTheSpire)
                .WhenAsync(TheBlessingsAreRefreshed)
                .Then(TheCharacterIsBlessed_, true)
                .And(ThePetIsBlessed_, false)
                .And(ThePartnerIsBlessed_, false)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APetBlessingSkipsThePartner()
        {
            await new Spec("A blessing for the pet leaves the partner out")
                .Given(TheBlessingGoesTo_, TeamBlessingTarget.Pet)
                .AndAsync(TheCharacterOwnsTheWholeTeam)
                .And(TheCharacterStandsInTheSpire)
                .WhenAsync(TheBlessingsAreRefreshed)
                .Then(ThePetIsBlessed_, true)
                .And(ThePartnerIsBlessed_, false)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnEverywhereBlessingWorksOutsideTheSpire()
        {
            await new Spec("A blessing that works everywhere needs no Spire")
                .Given(TheBlessingWorksAnywhereFor_, TeamBlessingTarget.Everyone)
                .AndAsync(TheCharacterOwnsTheWholeTeam)
                .WhenAsync(TheBlessingsAreRefreshed)
                .Then(TheCharacterIsBlessed_, true)
                .And(ThePartnerIsBlessed_, true)
                .ExecuteAsync();
        }

        private void TheBlessingGoesTo_(TeamBlessingTarget target) =>
            Blessings.Add(new TeamBlessingDto
            {
                TeamBlessingId = 1, CardId = BlessingCardId, Scope = TeamBlessingScope.CelestialSpire, Target = target,
            });

        private void TheBlessingWorksAnywhereFor_(TeamBlessingTarget target) =>
            Blessings.Add(new TeamBlessingDto
            {
                TeamBlessingId = 1, CardId = BlessingCardId, Scope = TeamBlessingScope.Everywhere, Target = target,
            });

        private Task TheCharacterOwnsTheWholeTeam() => TheCharacterOwnsTheTeamBut_(0);

        // The pet and the partner are out; the other two wait in the kennel.
        private async Task TheCharacterOwnsTheTeamBut_(short missing)
        {
            var character = Session.Character;
            Pet = TestMates.Pet(character.CharacterId, vnum: BrownBushi);
            Partner = TestMates.Partner(character.CharacterId, vnum: BoxerBushi);
            var kennel = new[] { PumpkinBushtail, CowboyBushtail }.Where(vnum => vnum != missing)
                .Select(vnum => TestMates.Pet(character.CharacterId, isTeamMember: false, vnum: vnum));
            foreach (var mate in new[] { Pet, Partner }.Concat(kennel))
            {
                character.Mates[mate.MateTransportId] = mate;
            }

            await Pet.SpawnAsync(character, character.MapInstance, character.PositionX, character.PositionY, World.Create<NosCore.GameObject.Services.MateService.PartnerSkillCatalog>());
            await Partner.SpawnAsync(character, character.MapInstance, character.PositionX, character.PositionY, World.Create<NosCore.GameObject.Services.MateService.PartnerSkillCatalog>());
        }

        private void TheCharacterStandsInTheSpire() =>
            MapTypes.Add(new MapTypeMapDto { MapId = Session.Character.MapInstance.Map.MapId, MapTypeId = MapTypeType.CelestialSpire });

        // The service reads the map types once, as it does when the server starts.
        private Task TheBlessingsAreRefreshed() =>
            World.Create<TeamBlessingService>().RefreshAsync(Session.Character);

        private Task TheCharacterLeavesTheSpire()
        {
            MapTypes.Clear();
            return TheBlessingsAreRefreshed();
        }

        private void TheCharacterIsBlessed_(bool expected) => AssertBlessed(Session.Character, expected);

        private void ThePetIsBlessed_(bool expected) => AssertBlessed(Pet.Entity ?? throw new AssertFailedException("The pet is not out"), expected);

        private void ThePartnerIsBlessed_(bool expected) => AssertBlessed(Partner.Entity ?? throw new AssertFailedException("The partner is not out"), expected);

        private void AssertBlessed(IAliveEntity entity, bool expected) =>
            Assert.AreEqual(expected, Buffs.GetActiveBuffs(entity).Any(b => b.CardId == BlessingCardId));
    }
}
