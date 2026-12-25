//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.FamilyService;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    [TestClass]
    public class MateFamilyBoostTests
    {
        private TestWorld World;
        private ClientSession _session;
        private MateComponentBundle _pet;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            var pet = TestMates.Pet(_session.Character.CharacterId);
            pet.DamageMinimum = 100;
            pet.DamageMaximum = 100;
            pet.CloseDefence = 100;
            _session.Character.Mates[pet.MateTransportId] = pet;
            await pet.SpawnAsync(_session.Character, _session.Character.MapInstance, 5, 5, World.Create<NosCore.GameObject.Services.MateService.PartnerSkillCatalog>());
            _pet = pet.Entity.NotNull();
        }

        [TestMethod]
        public void TheFamilyAttackAndDefenceBoostRaisesTheOwnersNosMate()
        {
            var without = World.Create<BattleStatsProvider>().GetStats(_pet);
            _session.Character.Family = new Family
            {
                MateBonusBCards =
                [
                    Card(BCardEffect.ItemAttackIncreased, 10),
                    Card(BCardEffect.DodgeAndDefencePercentDefenceIncreased, 10),
                ],
            };

            var with = World.Create<BattleStatsProvider>().GetStats(_pet);

            Assert.IsTrue(without.Defence > 0);
            Assert.AreEqual(without.DamageDealtPercent + 10, with.DamageDealtPercent);
            Assert.AreEqual(without.Defence * 110 / 100, with.Defence);
        }

        [TestMethod]
        public void QuestBonusesForMembersDoNotReachTheirNosMates()
        {
            var without = World.Create<BattleStatsProvider>().GetStats(_pet);
            _session.Character.Family = new Family
            {
                BonusBCards = [Card(BCardEffect.ItemAttackIncreased, 10)],
            };

            var with = World.Create<BattleStatsProvider>().GetStats(_pet);

            Assert.AreEqual(without.DamageDealtPercent, with.DamageDealtPercent);
        }

        private static BCardDto Card(BCardEffect effect, int value) =>
            new() { Type = effect.Type(), SubType = effect.SubType(), FirstData = value };
    }
}
