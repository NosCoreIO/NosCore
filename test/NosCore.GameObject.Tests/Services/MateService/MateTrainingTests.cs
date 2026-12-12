//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.UseItem;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.MateService;
using NosCore.GameObject.Services.MinilandService;
using NosCore.Packets.ClientPackets.Inventory;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Mates;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.MateService
{
    [TestClass]
    public class MateTrainingTests
    {
        private const short TrainerItem = 2079;
        private const short Trainer = 900;

        private TestWorld World;
        private ClientSession _session;
        private MapInstance _map;
        private InventoryItemInstance _item;
        private Mock<IRandomProvider> _random;
        private Mock<IMinilandRegistry> _minilands;
        private GameObject.Services.MateService.Mate _pet;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            World.Inject(new List<NpcMonsterDto> { new() { NpcMonsterVNum = Trainer, MaxHp = 121, Level = 1 } });
            World.Inject(new List<BCardDto>
            {
                new() { ItemVNum = TrainerItem, Type = BCardType.CardType.Summons, SubType = 31, FirstData = 1, SecondData = Trainer },
            });
            World.UseReal<ICardCatalog, CardCatalog>();
            _random = World.Freeze<Mock<IRandomProvider>>();
            _minilands = World.Freeze<Mock<IMinilandRegistry>>();
            World.UseReal<IMateTrainingService, MateTrainingService>();

            _session = await World.CreateSessionAsync();
            _map = _session.Character.MapInstance;
            _session.Character.PositionX = 5;
            _session.Character.PositionY = 7;
            _item = InventoryItemInstance.Create(new TrainerInstance { Amount = 2 }, _session.Character.CharacterId);
            _item.Type = NoscorePocketType.Etc;
            _item.Slot = 0;
            _session.Character.InventoryService[_item.ItemInstanceId] = _item;

            _pet = TestMates.Pet(_session.Character.CharacterId);
            _session.Character.Mates[_pet.MateTransportId] = _pet;
            await _pet.SpawnAsync(_session.Character, _map, 5, 6, World.Create<NosCore.GameObject.Services.MateService.PartnerSkillCatalog>());
            _session.LastPackets.Clear();
        }

        [TestMethod]
        public async Task TheTrainerStandsBesideItsOwnerInTheirMiniland()
        {
            TheCharacterStandsInTheirMiniland();

            await UseAsync();

            var trainer = TheTrainer();
            Assert.AreEqual(Trainer, trainer.NpcMonster?.NpcMonsterVNum);
            Assert.AreEqual((short)7, trainer.PositionX);
            Assert.AreEqual((short)7, trainer.PositionY);
            Assert.AreEqual((short)1, _item.ItemInstance.Amount);
        }

        [TestMethod]
        public async Task ATrainerOutsideTheOwnersMinilandIsRefusedAndKept()
        {
            _minilands.Setup(m => m.GetByMapInstanceId(_map.MapInstanceId))
                .Returns(new Miniland { OwnerId = _session.Character.CharacterId + 1, MapInstanceId = _map.MapInstanceId });

            await UseAsync();

            Assert.IsFalse(_map.EnumerateMonsters().Any());
            Assert.AreEqual((short)2, _item.ItemInstance.Amount);
            PacketAssert.AreEqual(new MsgiPacket { Type = MessageType.Default, Message = Game18NConstString.TrainingOnlyMiniland },
                _session.LastPackets.OfType<MsgiPacket>().Single());
        }

        [TestMethod]
        public async Task ALuckyHitOnTheTrainerRaisesThePetsAttackLevel()
        {
            var trainer = await ATrainerIsOutAsync();
            TheRollIs(MateTrainingService.TrainingChance - 1);

            await World.Create<MateTrainingService>().TrainAsync(ThePet, trainer);

            Assert.AreEqual((byte)1, _pet.Attack);
            Assert.AreEqual((byte)0, _pet.Defence);
            Assert.AreEqual((byte)1, _session.LastPackets.OfType<ScpPacket>().Single().AttackUpgrade);
            PacketAssert.AreEqual(new MsgiPacket
            {
                Type = MessageType.Default,
                Message = Game18NConstString.PetAttackLevelIncreased,
                ArgumentType = 8,
                Game18NArguments = { _pet.VNum }
            }, _session.LastPackets.OfType<MsgiPacket>().Single());
        }

        [TestMethod]
        public async Task ALuckyHitFromTheTrainerRaisesThePetsDefenceLevel()
        {
            var trainer = await ATrainerIsOutAsync();
            TheRollIs(0);

            await World.Create<MateTrainingService>().TrainAsync(trainer, ThePet);

            Assert.AreEqual((byte)0, _pet.Attack);
            Assert.AreEqual((byte)1, _pet.Defence);
            Assert.AreEqual(Game18NConstString.PetDefenceLevelIncreased, _session.LastPackets.OfType<MsgiPacket>().Single().Message);
        }

        [TestMethod]
        public async Task MostHitsTeachNothing()
        {
            var trainer = await ATrainerIsOutAsync();
            TheRollIs(MateTrainingService.TrainingChance);

            await World.Create<MateTrainingService>().TrainAsync(ThePet, trainer);

            Assert.AreEqual((byte)0, _pet.Attack);
            Assert.IsFalse(_session.LastPackets.OfType<MsgiPacket>().Any());
        }

        [TestMethod]
        public async Task ATrainedLevelStopsAtTen()
        {
            var trainer = await ATrainerIsOutAsync();
            TheRollIs(0);
            _pet.Attack = MateTrainingService.MaxTrainingLevel;

            await World.Create<MateTrainingService>().TrainAsync(ThePet, trainer);

            Assert.AreEqual(MateTrainingService.MaxTrainingLevel, _pet.Attack);
        }

        [TestMethod]
        public async Task AnOrdinaryMonsterTrainsNothing()
        {
            var monster = _map.SpawnMonster(new NpcMonsterDto { NpcMonsterVNum = 2, MaxHp = 1000 }, 6, 6, false);
            TheRollIs(0);

            await World.Create<MateTrainingService>().TrainAsync(ThePet, monster);

            Assert.AreEqual((byte)0, _pet.Attack);
        }

        [TestMethod]
        public async Task APartnerDoesNotTrain()
        {
            var trainer = await ATrainerIsOutAsync();
            TheRollIs(0);
            var partner = TestMates.Partner(_session.Character.CharacterId);
            _session.Character.Mates[partner.MateTransportId] = partner;
            await partner.SpawnAsync(_session.Character, _map, 6, 7, World.Create<NosCore.GameObject.Services.MateService.PartnerSkillCatalog>());

            await World.Create<MateTrainingService>().TrainAsync(partner.Entity.NotNull(), trainer);

            Assert.AreEqual((byte)0, partner.Attack);
        }

        [TestMethod]
        public void APetFightsWithTheLevelsItTrained()
        {
            _pet.Attack = 4;
            _pet.Defence = 3;

            var stats = World.Create<BattleStatsProvider>().GetStats(ThePet);

            Assert.AreEqual(4, stats.MeleeUpgrade);
            Assert.AreEqual(4, stats.RangedUpgrade);
            Assert.AreEqual(3, stats.DefenceUpgrade);
        }

        private MateComponentBundle ThePet => _pet.Entity.NotNull();

        private void TheCharacterStandsInTheirMiniland() =>
            _minilands.Setup(m => m.GetByMapInstanceId(_map.MapInstanceId))
                .Returns(new Miniland { OwnerId = _session.Character.CharacterId, MapInstanceId = _map.MapInstanceId });

        private async Task<MonsterComponentBundle> ATrainerIsOutAsync()
        {
            TheCharacterStandsInTheirMiniland();
            await UseAsync();
            _session.LastPackets.Clear();
            return TheTrainer();
        }

        private MonsterComponentBundle TheTrainer()
        {
            var trainer = _map.EnumerateMonsters().Single();
            Assert.IsTrue(trainer.World.HasComponent<TrainingDummyComponent>(trainer.Entity));
            return trainer;
        }

        private void TheRollIs(int roll) => _random.Setup(r => r.Next(0, 100)).Returns(roll);

        private Task UseAsync() => World.Create<MateTrainerHandler>().HandleRoutedAsync(new ItemUsedEvent(_session, _item,
            new UseItemPacket { Type = PocketType.Etc, Slot = 0 }));

        private sealed class TrainerInstance : NosCore.Data.Dto.ItemInstanceDto, IItemInstance
        {
            public new Guid Id { get; set; } = Guid.NewGuid();
            public new short ItemVNum { get; set; } = TrainerItem;
            public Item Item { get; set; } = new()
            {
                VNum = TrainerItem, Type = NoscorePocketType.Etc, ItemType = ItemType.Teacher
            };
            public object Clone() => MemberwiseClone();
        }
    }
}
