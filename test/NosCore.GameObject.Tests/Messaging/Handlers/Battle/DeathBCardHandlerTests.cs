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
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.Battle;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Tests.Services.BattleService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.SkillService;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Messaging.Handlers.Battle
{
    [TestClass]
    public class DeathBCardHandlerTests
    {
        // Monster.dat: the Mandra (vnum 19) cries for 30% of its killer's HP when it dies.
        private const short MandraVnum = 19;
        private const int CryPercent = 30;

        private TestWorld World;
        private ClientSession _session;
        private MapInstance _map;
        private readonly Mock<INpcCombatCatalog> _catalog = new();
        private readonly Mock<IBuffService> _buffs = new();
        private readonly Mock<IEquipmentStatsService> _equipment = new();
        private readonly Mock<IPassiveSkillService> _passives = new();

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _map = _session.Character.MapInstance;
            _map.LoadMonsters(
                new List<MapMonsterDto> { new() { MapMonsterId = 200, MapId = _map.Map.MapId, MapX = 1, MapY = 1, VNum = MandraVnum } },
                new NpcMonsterCatalog(new List<NpcMonsterDto>
                {
                    new() { NpcMonsterVNum = MandraVnum, MaxHp = 100, Level = 5, IsHostile = true },
                }));
            _catalog.Setup(c => c.GetDeathBCards(MandraVnum)).Returns(new[]
            {
                new BCardDto { Type = BCardType.CardType.SpecialEffects, SubType = 11, FirstData = CryPercent },
            });
            _buffs.Setup(b => b.GetActiveBuffs(It.IsAny<IAliveEntity>())).Returns(new List<BuffInstance>());
            _passives.Setup(p => p.GetBCards(It.IsAny<PlayerComponentBundle>())).Returns(new List<BCardDto>());
            Wearing();
        }

        [TestMethod]
        public async Task AMandraCryTakesAShareOfItsKillersHp()
        {
            await new Spec("A Mandra's cry takes the share its card names of the HP its killer has left")
                .Given(TheCharacterHas_HpOutOf_, 1000, 1000)
                .WhenAsync(TheCharacterKillsTheMandra)
                .Then(TheCharacterShouldHave_Hp, 700)
                .And(TheMapShouldSeeTheCryOnTheCharacter)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACryNeverTakesMoreThanAShareOfWhatIsLeft()
        {
            await new Spec("A hurt killer loses a share of the HP they have left, not of their max HP")
                .Given(TheCharacterHas_HpOutOf_, 200, 1000)
                .WhenAsync(TheCharacterKillsTheMandra)
                .Then(TheCharacterShouldHave_Hp, 140)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task EarDefendersBlockTheCry()
        {
            await new Spec("A hat with the special immunity spares its wearer the Mandra's cry")
                .Given(TheCharacterHas_HpOutOf_, 1000, 1000)
                .And(TheCharacterWearsAHatWithTheSpecialImmunity)
                .WhenAsync(TheCharacterKillsTheMandra)
                .Then(TheCharacterShouldHave_Hp, 1000)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ABuffWithTheImmunityAlsoBlocksTheCry()
        {
            await new Spec("The immunity counts wherever the killer bears it")
                .Given(TheCharacterHas_HpOutOf_, 1000, 1000)
                .And(TheCharacterBearsABuffWithTheSpecialImmunity)
                .WhenAsync(TheCharacterKillsTheMandra)
                .Then(TheCharacterShouldHave_Hp, 1000)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheCryTakesNothingFromAKillerWhoseHpCannotBeLost()
        {
            await new Spec("A card under which HP cannot be lost holds against the cry")
                .Given(TheCharacterHas_HpOutOf_, 1000, 1000)
                .And(TheCharactersHpCannotBeLost)
                .WhenAsync(TheCharacterKillsTheMandra)
                .Then(TheCharacterShouldHave_Hp, 1000)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task OtherResistancesDoNotBlockTheCry()
        {
            await new Spec("Only the special immunity stops the cry")
                .Given(TheCharacterHas_HpOutOf_, 1000, 1000)
                .And(TheCharacterWearsAHatAgainstBadEffects)
                .WhenAsync(TheCharacterKillsTheMandra)
                .Then(TheCharacterShouldHave_Hp, 700)
                .ExecuteAsync();
        }

        private void TheCharacterHas_HpOutOf_(int hp, int maxHp)
        {
            _session.Character.MaxHp = maxHp;
            _session.Character.Hp = hp;
        }

        // Item.dat: Mandra Ear Defenders (vnum 203) carry BCard 25/41 with no values.
        private void TheCharacterWearsAHatWithTheSpecialImmunity() =>
            Wearing(new BCardDto { Type = BCardType.CardType.Buff, SubType = 41 });

        private void TheCharacterWearsAHatAgainstBadEffects() =>
            Wearing(new BCardDto { Type = BCardType.CardType.DebuffResistance, SubType = 12, FirstData = 5, SecondData = 100 });

        private void TheCharacterBearsABuffWithTheSpecialImmunity() =>
            _buffs.Setup(b => b.GetActiveBuffs(It.IsAny<IAliveEntity>())).Returns(new List<BuffInstance>
            {
                new(1, BuffType.Good, null, Instant.MinValue, Instant.MaxValue,
                    new[] { new BCardDto { Type = BCardType.CardType.Buff, SubType = 41 } }),
            });

        private void TheCharactersHpCannotBeLost() =>
            _buffs.Setup(b => b.HasEffect(It.IsAny<IAliveEntity>(), BCardEffect.TimeCircleSkillsDisableHpConsumption)).Returns(true);

        private Task TheCharacterKillsTheMandra() =>
            new DeathBCardHandler(_catalog.Object, Effects.Held(_buffs.Object, _equipment.Object, _passives.Object), _buffs.Object)
                .Handle(new EntityDiedEvent(_map.EnumerateMonsters().Single(), _session.Character));

        private void TheMapShouldSeeTheCryOnTheCharacter() =>
            PacketAssert.AreEqual(new EffectPacket
            {
                EffectType = VisualType.Player, VisualEntityId = _session.Character.VisualId, Id = 6004,
            }, _map.LastPackets.OfType<EffectPacket>().Single());

        private void TheCharacterShouldHave_Hp(int hp) => Assert.AreEqual(hp, _session.Character.Hp);

        private void Wearing(params BCardDto[] bCards) =>
            _equipment.Setup(e => e.Resolve(It.IsAny<IAliveEntity>())).Returns(EquipmentStats.None with { BCards = bCards });
    }
}
