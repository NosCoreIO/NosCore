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
using NodaTime;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.Battle;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.MateService;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Messaging.Handlers.Battle
{
    [TestClass]
    public class MateSynergyHandlerTests
    {
        private TestWorld World;
        private PlayerComponentBundle Player;
        private MapInstance _map;
        private Mate _pet;
        private Mate _partner;
        private MonsterComponentBundle _monster;
        private Mock<IBuffService> _buffs;
        private Mock<IRandomProvider> _random;
        private readonly List<BCardDto> _cards = [];

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Player = (await World.CreateSessionAsync()).Character;
            _map = Player.MapInstance;
            _pet = TestMates.Pet(Player.CharacterId);
            _partner = TestMates.Partner(Player.CharacterId);
            foreach (var mate in new[] { _pet, _partner })
            {
                Player.Mates[mate.MateTransportId] = mate;
                await mate.SpawnAsync(Player, _map, 5, 5, World.Create<NosCore.GameObject.Services.MateService.PartnerSkillCatalog>());
            }

            _monster = _map.SpawnMonster(new NpcMonsterDto { NpcMonsterVNum = 2, MaxHp = 1000, IsHostile = true }, 6, 5, false);
            _buffs = World.Freeze<Mock<IBuffService>>();
            _buffs.Setup(b => b.GetActiveBuffs(It.IsAny<IAliveEntity>())).Returns(new List<BuffInstance>());
            _buffs.Setup(b => b.GetActiveBuffs(Player)).Returns(() =>
                [new BuffInstance(1004, BuffType.Good, null, Instant.MinValue, Instant.MaxValue, _cards)]);
            _random = World.Freeze<Mock<IRandomProvider>>();
        }

        private void Carry(BCardEffect effect, int first, int second = 0) =>
            _cards.Add(new BCardDto { Type = effect.Type(), SubType = effect.SubType(), FirstData = first, SecondData = second });

        private MateComponentBundle Pet => _pet.Entity.NotNull();

        private MateComponentBundle Partner => _partner.Entity.NotNull();

        private Task Died(IAliveEntity victim, IAliveEntity? killer) =>
            World.Create<MateSynergyHandler>().Handle(new EntityDiedEvent(victim, killer));

        [TestMethod]
        public async Task AKillByTheCharacterOrAMateHealsTheActiveMates()
        {
            Carry(BCardEffect.MateSynergyMateHpRestoredOnMonsterKill, 25);
            var pet = Pet;
            pet.Hp = 10;

            await Died(_monster, Partner);

            Assert.AreEqual(10 + Pet.MaxHp * 25 / 100, Pet.Hp);
        }

        [TestMethod]
        public async Task AKnockedOutMateHealsTheCharacterAndTheOtherMates()
        {
            Carry(BCardEffect.MateSynergyOwnerHpRestoredOnMateDefeat, 20);
            Carry(BCardEffect.MateSynergyMateHpRestoredOnMateDefeat, 40);
            Player.Hp = 1;
            var partner = Partner;
            partner.Hp = 0;
            var pet = Pet;
            pet.Hp = 10;

            await Died(Partner, _monster);

            Assert.AreEqual(1 + Player.MaxHp * 20 / 100, Player.Hp);
            Assert.AreEqual(10 + Pet.MaxHp * 40 / 100, Pet.Hp);
            Assert.AreEqual(0, Partner.Hp);
        }

        [TestMethod]
        public async Task TheCharactersOwnKillRollsForACardAndForHealingAllMates()
        {
            Carry(BCardEffect.MateSynergyBuffOnSelfOnMonsterKillChance, 50, 1035);
            Carry(BCardEffect.MateSynergyAllMatesHpRestoredOnMonsterKillChance, 100, 10);
            _random.Setup(r => r.Next(0, 100)).Returns(0);
            var pet = Pet;
            pet.Hp = 10;

            await Died(_monster, Player);

            Assert.AreEqual(10 + Pet.MaxHp * 10 / 100, Pet.Hp);
            _buffs.Verify(b => b.InflictCardsAsync(Player, Player, It.Is<IReadOnlyList<BCardDto>>(c =>
                c.Single().FirstData == 50 && c.Single().SecondData == 1035)), Times.Once);
        }

        [TestMethod]
        public async Task WithoutTheCardsNothingIsHealed()
        {
            var pet = Pet;
            pet.Hp = 10;

            await Died(_monster, Player);

            Assert.AreEqual(10, Pet.Hp);
        }
    }
}
