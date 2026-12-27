//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Messaging;
using NosCore.Algorithm.LoyaltyService;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Services.MateService;
using NosCore.GameObject.Ecs.Extensions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Algorithm.MateExperienceService;
using NosCore.Algorithm.MateHpService;
using NosCore.Algorithm.MateMpService;
using NosCore.Algorithm.MateStatService;
using NosCore.Algorithm.PartnerStatService;
using NosCore.Core.Services.IdService;
using NosCore.Dao.Interfaces;
using NosCore.GameObject.Services.InventoryService;
using NosCore.Data.Dto;
using NosCore.Packets.Enumerations;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Character;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Services.BattleService;
using NosCore.Packets.ServerPackets.Mates;
using NosCore.Shared.Enumerations;
using System.Collections.Generic;
using NosCore.Packets.ServerPackets.Visibility;
using System.Linq;
using System.Threading.Tasks;
using Mate = NosCore.GameObject.Services.MateService.Mate;
using MatePlacement = NosCore.GameObject.Services.MateService.MatePlacement;
using MateStatsService = NosCore.GameObject.Services.MateService.MateStatsService;
using MateServiceImpl = NosCore.GameObject.Services.MateService.MateService;
using NosCore.Tests.Shared;
using NosCore.Data.Enumerations.I18N;
using NosCore.Shared.I18N;

namespace NosCore.GameObject.Tests.Services.MateService
{
    [TestClass]
    public class MateServiceTests
    {
        private const short ChickenVNum = 333;
        private const short PartnerVNum = 317;
        private const long CharacterId = 42;

        private static NpcMonsterDto Creature(short vNum, string name, int maxHp, int maxMp)
        {
            var i18N = new I18NString();
            i18N[RegionType.EN] = name;
            return new NpcMonsterDto
            {
                NpcMonsterVNum = vNum,
                Name = i18N,
                Level = 1,
                MaxHp = maxHp,
                MaxMp = maxMp
            };
        }

        private static MateServiceImpl Build(IEnumerable<MateDto> rows, params NpcMonsterDto[] creatures)
        {
            var dao = DaoMock.Create<MateDto, long>();
            dao.Setup(s => s.Where(It.IsAny<System.Linq.Expressions.Expression<System.Func<MateDto, bool>>>()))
                .Returns((System.Linq.Expressions.Expression<System.Func<MateDto, bool>> predicate) =>
                    (rows.Where(predicate.Compile()).ToList()).AsAsyncQueryable());

            return new MateServiceImpl(dao.Object, new NpcMonsterCatalog(creatures.ToList()),
                new IdService<Mate>(2000000), new MateStatsService(new MateExperienceService(), new MateHpService(), new MateMpService(), new MateStatService(), new PartnerStatService()), NullLogger<MateServiceImpl>.Instance, TestLocalizers.Log,
                new NosCore.GameObject.Services.MateService.PartnerSkillCatalog(new()), new LoyaltyService(), new Moq.Mock<IGameEventDispatcher>().Object, new Moq.Mock<ITeamPresenceService>().Object,
                new Moq.Mock<ICardCatalog>().Object);
        }

        // The map packets come from the mate's entity, so the mate has to be out on a map.
        private static async Task<MateComponentBundle> OutAsync(Mate mate, short x = 0, short y = 0)
        {
            var map = (await TestWorld.CreateAsync()).GetBaseMap(TestWorld.TestMapId);
            var entity = new MateComponentBundle(map.EcsWorld.CreateMate((int)mate.MateTransportId, mate, map, x, y, 2), map.EcsWorld);
            mate.Entity = entity;
            return entity;
        }

        [TestMethod]
        public async Task LoadingAttachesTheCreatureAndGivesEachMateItsOwnTransportIdAsync()
        {
            var service = Build(new[]
            {
                new MateDto { MateId = 1, CharacterId = CharacterId, VNum = ChickenVNum, MateType = MateType.Pet, Level = 1 },
                new MateDto { MateId = 2, CharacterId = CharacterId, VNum = ChickenVNum, MateType = MateType.Pet, Level = 1 }
            }, Creature(ChickenVNum, "Chicken", 157, 10));

            var mates = await service.LoadAsync(CharacterId, new Inventory());

            Assert.AreEqual(2, mates.Count);
            Assert.IsTrue(mates.All(s => s.NpcMonster.NpcMonsterVNum == ChickenVNum),
                "a mate without its creature attached cannot say its own name");
            Assert.AreNotEqual(mates[0].MateTransportId, mates[1].MateTransportId,
                "two mates sharing a transport id means the client addresses the wrong one");
        }

        [TestMethod]
        public async Task AMateThatWasDownWhenItsOwnerLeftStandsAgainWithOneHpAsync()
        {
            var service = Build([new MateDto { MateId = 1, CharacterId = CharacterId, VNum = ChickenVNum, MateType = MateType.Pet, Level = 1, Hp = 0, IsTeamMember = true }],
                Creature(ChickenVNum, "Chicken", 157, 10));

            var mate = (await service.LoadAsync(CharacterId, new Inventory())).Single();

            Assert.AreEqual(1, mate.Hp);
            Assert.AreEqual(MateState.WithOwner, mate.State);
        }

        [TestMethod]
        public async Task PetsAndPartnersAreNumberedSeparatelyFromZeroAsync()
        {
            var service = Build(new[]
            {
                new MateDto { MateId = 1, CharacterId = CharacterId, VNum = PartnerVNum, MateType = MateType.Partner },
                new MateDto { MateId = 2, CharacterId = CharacterId, VNum = ChickenVNum, MateType = MateType.Pet },
                new MateDto { MateId = 3, CharacterId = CharacterId, VNum = ChickenVNum, MateType = MateType.Pet }
            }, Creature(ChickenVNum, "Chicken", 157, 10), Creature(PartnerVNum, "Bob", 870, 200));

            var mates = await service.LoadAsync(CharacterId, new Inventory());

            CollectionAssert.AreEqual(new byte[] { 0, 1 },
                mates.Where(s => s.MateType == MateType.Pet).Select(s => s.PetSlot).ToArray());
            CollectionAssert.AreEqual(new byte[] { 0 },
                mates.Where(s => s.MateType == MateType.Partner).Select(s => s.PetSlot).ToArray());
        }

        [TestMethod]
        public async Task ARowPointingAtAnUnknownCreatureIsSkippedRatherThanSentAsync()
        {
            var service = Build(new[]
            {
                new MateDto { MateId = 1, CharacterId = CharacterId, VNum = 9999, MateType = MateType.Pet }
            }, Creature(ChickenVNum, "Chicken", 157, 10));

            Assert.AreEqual(0, (await service.LoadAsync(CharacterId, new Inventory())).Count);
        }

        [TestMethod]
        public async Task AnotherCharactersMatesAreNotLoadedAsync()
        {
            var service = Build(new[]
            {
                new MateDto { MateId = 1, CharacterId = CharacterId, VNum = ChickenVNum, MateType = MateType.Pet },
                new MateDto { MateId = 2, CharacterId = CharacterId + 1, VNum = ChickenVNum, MateType = MateType.Pet }
            }, Creature(ChickenVNum, "Chicken", 157, 10));

            var mates = await service.LoadAsync(CharacterId, new Inventory());

            Assert.AreEqual(1, mates.Count);
            Assert.AreEqual(1L, mates[0].MateId);
        }

        [TestMethod]
        public async Task PetsGetScpAndPartnersGetScnAsync()
        {
            var service = Build(new[]
            {
                new MateDto { MateId = 1, CharacterId = CharacterId, VNum = ChickenVNum, MateType = MateType.Pet },
                new MateDto { MateId = 2, CharacterId = CharacterId, VNum = PartnerVNum, MateType = MateType.Partner }
            }, Creature(ChickenVNum, "Chicken", 157, 10), Creature(PartnerVNum, "Bob", 870, 200));

            var packets = MateServiceImpl
                .GenerateScPackets(await service.LoadAsync(CharacterId, new Inventory()), new Inventory(),
                    CardWithoutSkills()).ToList();

            Assert.AreEqual(1, packets.OfType<ScpPacket>().Count());
            Assert.AreEqual(1, packets.OfType<ScnPacket>().Count());
        }

        [TestMethod]
        public async Task AMateNeverRenamedLeavesItsNameToTheClientAsync()
        {
            var service = Build(new[]
            {
                new MateDto { MateId = 1, CharacterId = CharacterId, VNum = ChickenVNum, MateType = MateType.Pet, IsTeamMember = true },
                new MateDto { MateId = 2, CharacterId = CharacterId, VNum = PartnerVNum, MateType = MateType.Partner }
            }, Creature(ChickenVNum, "Joyeux Mouton", 157, 10), Creature(PartnerVNum, "Bob", 870, 200));

            var mates = await service.LoadAsync(CharacterId, new Inventory());
            var pet = mates.Single(s => s.MateType == MateType.Pet);
            var partner = mates.Single(s => s.MateType == MateType.Partner);

            Assert.AreEqual("@", pet.GenerateScp().Name);
            Assert.AreEqual("@", partner.GenerateScn(new Inventory(), CardWithoutSkills()).Name);
            Assert.AreEqual("@", pet.GenerateSubPinit().Name);
            Assert.AreEqual("@", (await OutAsync(pet)).GenerateIn().InNonPlayerSubPacket.NotNull().Name);
        }

        [TestMethod]
        public async Task APartnerSpawnsWithItsSlotAndAPetWithoutOneAsync()
        {
            var service = Build(new[]
            {
                new MateDto { MateId = 1, CharacterId = CharacterId, VNum = ChickenVNum, MateType = MateType.Pet },
                new MateDto { MateId = 2, CharacterId = CharacterId, VNum = PartnerVNum, MateType = MateType.Partner },
                new MateDto { MateId = 3, CharacterId = CharacterId, VNum = PartnerVNum, MateType = MateType.Partner }
            }, Creature(ChickenVNum, "Chicken", 157, 10), Creature(PartnerVNum, "Bob", 870, 200));

            var mates = await service.LoadAsync(CharacterId, new Inventory());
            var secondPartner = mates.Last(s => s.MateType == MateType.Partner);

            Assert.IsNull((await OutAsync(mates.Single(s => s.MateType == MateType.Pet)))
                .GenerateIn().InNonPlayerSubPacket.NotNull().PartnerSlot);
            Assert.AreEqual((short)secondPartner.PetSlot, (await OutAsync(secondPartner))
                .GenerateIn().InNonPlayerSubPacket.NotNull().PartnerSlot);
            Assert.AreEqual(1, secondPartner.PetSlot);
        }

        [TestMethod]
        public async Task OnlyAPartnerWearingAnotherLookIsFlaggedAsMorphedAsync()
        {
            var service = Build(new[]
            {
                new MateDto { MateId = 1, CharacterId = CharacterId, VNum = ChickenVNum, MateType = MateType.Pet, Skin = 2000 },
                new MateDto { MateId = 2, CharacterId = CharacterId, VNum = PartnerVNum, MateType = MateType.Partner },
                new MateDto { MateId = 3, CharacterId = CharacterId, VNum = PartnerVNum, MateType = MateType.Partner, Skin = 2001 }
            }, Creature(ChickenVNum, "Chicken", 157, 10), Creature(PartnerVNum, "Bob", 870, 200));

            var mates = await service.LoadAsync(CharacterId, new Inventory());

            Assert.IsFalse((await OutAsync(mates[0])).GenerateIn().InNonPlayerSubPacket.NotNull().HasMorph);
            Assert.IsFalse((await OutAsync(mates[1])).GenerateIn().InNonPlayerSubPacket.NotNull().HasMorph);
            Assert.IsTrue((await OutAsync(mates[2])).GenerateIn().InNonPlayerSubPacket.NotNull().HasMorph);
        }

        [TestMethod]
        public async Task ThePartyPanelTellsAPartnerFromAPetAsync()
        {
            var service = Build(new[]
            {
                new MateDto { MateId = 1, CharacterId = CharacterId, VNum = ChickenVNum, MateType = MateType.Pet },
                new MateDto { MateId = 2, CharacterId = CharacterId, VNum = PartnerVNum, MateType = MateType.Partner }
            }, Creature(ChickenVNum, "Chicken", 157, 10), Creature(PartnerVNum, "Bob", 870, 200));

            var mates = await service.LoadAsync(CharacterId, new Inventory());

            Assert.IsFalse(mates.Single(s => s.MateType == MateType.Pet).GenerateSubPinit().IsPartner);
            Assert.IsTrue(mates.Single(s => s.MateType == MateType.Partner).GenerateSubPinit().IsPartner);
        }

        [TestMethod]
        public async Task ARenamedMateKeepsItsOwnNameAsync()
        {
            var service = Build(new[]
            {
                new MateDto { MateId = 1, CharacterId = CharacterId, VNum = ChickenVNum, MateType = MateType.Pet, Name = "Poule" }
            }, Creature(ChickenVNum, "Chicken", 157, 10));

            Assert.AreEqual("Poule", (await service.LoadAsync(CharacterId, new Inventory()))[0].GenerateScp().Name);
        }

        [TestMethod]
        public async Task ScpReportsTheExperienceTheCaptureReportsAsync()
        {
            var service = Build(new[]
            {
                new MateDto { MateId = 1, CharacterId = CharacterId, VNum = ChickenVNum, MateType = MateType.Pet, Level = 3 }
            }, Creature(ChickenVNum, "Chicken", 157, 10));

            var packet = (await service.LoadAsync(CharacterId, new Inventory()))[0].GenerateScp();

            Assert.AreEqual(90L, packet.XpLoad);
        }

        [TestMethod]
        public async Task TheSpawnPacketMarksTheMateAsBelongingToItsOwnerAsync()
        {
            var service = Build(new[]
            {
                new MateDto { MateId = 1, CharacterId = CharacterId, VNum = ChickenVNum, MateType = MateType.Pet }
            }, Creature(ChickenVNum, "Chicken", 156, 10));

            var mate = (await service.LoadAsync(CharacterId, new Inventory()))[0];
            mate.Hp = mate.MaxHp / 2;
            var packet = (await OutAsync(mate, 26, 26)).GenerateIn();

            Assert.AreEqual(VisualType.Npc, packet.VisualType);
            Assert.AreEqual(CharacterId, packet.InNonPlayerSubPacket.NotNull().Owner);
            Assert.AreEqual(3, packet.InNonPlayerSubPacket.NotNull().GroupEffect);
            Assert.AreEqual(mate.MateTransportId, packet.VisualId);
            Assert.AreEqual(26, packet.PositionX);
            Assert.AreEqual(50, packet.InNonPlayerSubPacket.NotNull().InAliveSubPacket.NotNull().Hp,
                "the spawn carries health as a percentage, not as points");
        }

        [TestMethod]
        public async Task AMateShowsItsOwnersSideOnlyInGlacernonAsync()
        {
            var service = Build(new[]
            {
                new MateDto { MateId = 1, CharacterId = CharacterId, VNum = ChickenVNum, MateType = MateType.Pet }
            }, Creature(ChickenVNum, "Chicken", 157, 10));

            var entity = await OutAsync((await service.LoadAsync(CharacterId, new Inventory()))[0]);
            entity.Faction = NosCore.Packets.Enumerations.FactionType.Demon;

            Assert.AreEqual(InFactionType.None, entity.GenerateIn().InNonPlayerSubPacket.NotNull().Faction);
            entity.MapInstance.IsAct4 = true;
            Assert.AreEqual(InFactionType.Demon, entity.GenerateIn().InNonPlayerSubPacket.NotNull().Faction);
        }

        [TestMethod]
        public async Task APartnerIsFlaggedDifferentlyFromAPetOnSpawnAsync()
        {
            // The capture carries 1 after a partner's name and 2 after a pet's.
            var service = Build(new[]
            {
                new MateDto { MateId = 1, CharacterId = CharacterId, VNum = ChickenVNum, MateType = MateType.Pet },
                new MateDto { MateId = 2, CharacterId = CharacterId, VNum = PartnerVNum, MateType = MateType.Partner }
            }, Creature(ChickenVNum, "Chicken", 157, 10), Creature(PartnerVNum, "Bob", 870, 200));

            var mates = await service.LoadAsync(CharacterId, new Inventory());

            Assert.AreEqual(MateVisualType.Pet, (await OutAsync(mates.Single(s => s.MateType == MateType.Pet)))
                .GenerateIn().InNonPlayerSubPacket.NotNull().MateType);
            Assert.AreEqual(MateVisualType.Partner, (await OutAsync(mates.Single(s => s.MateType == MateType.Partner)))
                .GenerateIn().InNonPlayerSubPacket.NotNull().MateType);
        }

        [TestMethod]
        public async Task TheHealthBarCarriesTheMateTypeAndTheHpItHasLeftAsync()
        {
            var service = Build(new[]
            {
                new MateDto { MateId = 1, CharacterId = CharacterId, VNum = PartnerVNum, MateType = MateType.Partner }
            }, Creature(PartnerVNum, "Bob", 870, 200));
            var mate = (await service.LoadAsync(CharacterId, new Inventory()))[0];
            mate.Hp = mate.MaxHp / 2;

            var packet = mate.GeneratePst();

            Assert.AreEqual(VisualType.Npc, packet.Type);
            Assert.AreEqual((int)MateType.Partner, packet.GroupOrder);
            Assert.AreEqual(50, packet.HpLeft);
            Assert.AreEqual(mate.MaxHp / 2, packet.HpLoad);
        }

        [TestMethod]
        public async Task OnlyOneMateOfEachTypeIsEverOutAsync()
        {
            // Two rows can claim one slot, and the second would spawn on top of the first.
            var service = Build(new[]
            {
                new MateDto { MateId = 1, CharacterId = CharacterId, VNum = ChickenVNum, MateType = MateType.Pet, IsTeamMember = true },
                new MateDto { MateId = 2, CharacterId = CharacterId, VNum = ChickenVNum, MateType = MateType.Pet, IsTeamMember = true },
                new MateDto { MateId = 3, CharacterId = CharacterId, VNum = PartnerVNum, MateType = MateType.Partner, IsTeamMember = true }
            }, Creature(ChickenVNum, "Chicken", 157, 10), Creature(PartnerVNum, "Bob", 870, 200));

            var mates = await service.LoadAsync(CharacterId, new Inventory());

            Assert.AreEqual(1, mates.Count(s => s.MateType == MateType.Pet && s.IsTeamMember));
            Assert.AreEqual(1, mates.Count(s => s.MateType == MateType.Partner && s.IsTeamMember),
                "a pet and a partner are two different slots and both may be out");
            Assert.AreEqual(1L, mates.Single(s => s.MateType == MateType.Pet && s.IsTeamMember).MateId,
                "the first row keeps the slot, so which mate is out does not change between logins");
        }

        [TestMethod]
        public async Task AMateThatIsNotOutStaysInTheListAsync()
        {
            var service = Build(new[]
            {
                new MateDto { MateId = 1, CharacterId = CharacterId, VNum = ChickenVNum, MateType = MateType.Pet, IsTeamMember = true },
                new MateDto { MateId = 2, CharacterId = CharacterId, VNum = ChickenVNum, MateType = MateType.Pet, IsTeamMember = true }
            }, Creature(ChickenVNum, "Chicken", 157, 10));

            Assert.AreEqual(2, (await service.LoadAsync(CharacterId, new Inventory())).Count);
        }

        private static GameObject.Map.Map OpenGround()
        {
            return new GameObject.Map.Map
            {
                MapId = 1,
                NameI18NKey = "openGround",
                Data = [8, 0, 8, 0, .. new byte[64]]
            };
        }

        [TestMethod]
        public async Task TwoMatesNeverStandOnTheSameSquareAsync()
        {
            // A pet and a partner out at once must not share an offset.
            var service = Build(new[]
            {
                new MateDto { MateId = 1, CharacterId = CharacterId, VNum = ChickenVNum, MateType = MateType.Pet, IsTeamMember = true },
                new MateDto { MateId = 2, CharacterId = CharacterId, VNum = PartnerVNum, MateType = MateType.Partner, IsTeamMember = true }
            }, Creature(ChickenVNum, "Chicken", 157, 10), Creature(PartnerVNum, "Bob", 870, 200));

            var mates = await service.LoadAsync(CharacterId, new Inventory());
            var placed = MatePlacement.Arrange(4, 4, OpenGround(), mates);

            Assert.AreEqual(2, placed.Select(s => (s.X, s.Y)).Distinct().Count());
        }

        [TestMethod]
        public async Task AMateIsNeverPlacedInsideAWallAsync()
        {
            var walled = new GameObject.Map.Map
            {
                MapId = 1,
                NameI18NKey = "walled",
                // Four by four, everything solid but the two squares on the top row.
                Data = [4, 0, 4, 0,
                    0, 0, 1, 1,
                    1, 1, 1, 1,
                    1, 1, 1, 1,
                    1, 1, 1, 1]
            };
            var service = Build(new[]
            {
                new MateDto { MateId = 1, CharacterId = CharacterId, VNum = ChickenVNum, MateType = MateType.Pet, IsTeamMember = true }
            }, Creature(ChickenVNum, "Chicken", 157, 10));

            var mates = await service.LoadAsync(CharacterId, new Inventory());
            var (_, x, y) = MatePlacement.Arrange(0, 0, walled, mates)[0];

            Assert.IsTrue(walled.IsWalkable(x, y), $"placed at {x},{y}, which is not walkable");
        }

        [TestMethod]
        public async Task AMateKeepsTheNameItsOwnerGaveItAsync()
        {
            var service = Build(new[]
            {
                new MateDto { MateId = 1, CharacterId = CharacterId, VNum = ChickenVNum, MateType = MateType.Pet, IsTeamMember = true, Name = "Joyeux Mouton" }
            }, Creature(ChickenVNum, "Chicken", 157, 10));

            var mate = (await service.LoadAsync(CharacterId, new Inventory()))[0];

            Assert.AreEqual("Joyeux Mouton", (await OutAsync(mate)).GenerateIn().InNonPlayerSubPacket.NotNull().Name);
            Assert.AreEqual("Joyeux Mouton", mate.GenerateScp().Name);
            Assert.AreEqual("Joyeux Mouton", mate.GenerateScn(new Inventory(), CardWithoutSkills()).Name);
        }

        [TestMethod]
        public async Task APartnerWearingACardSendsTheCardAndTheFieldTheClientReadsAfterItAsync()
        {
            var service = Build(new[]
            {
                new MateDto { MateId = 1, CharacterId = CharacterId, VNum = PartnerVNum, MateType = MateType.Partner, IsTeamMember = true }
            }, Creature(PartnerVNum, "Bob", 870, 200));
            var partner = (await service.LoadAsync(CharacterId, new Inventory()))[0];
            var card = new SpecialistInstance(new Item { VNum = 4324, ItemType = ItemType.Specialist, EquipmentSlot = EquipmentType.Sp });
            var worn = InventoryItemInstance.Create(card, CharacterId);
            worn.Type = NoscorePocketType.FirstPartnerInventory;
            worn.Slot = (short)EquipmentType.Sp;
            var wearing = new Inventory { [worn.ItemInstanceId] = worn };

            var withCard = partner.GenerateScn(wearing, CardWithoutSkills());
            var withoutCard = partner.GenerateScn(new Inventory(), CardWithoutSkills());

            PacketAssert.AreEqual(new ScnPacket.ScSpDetails { ItemId = 4324 }, withCard.SpDetails.NotNull());
            Assert.AreEqual((byte)0, withCard.Unknown6);
            Assert.IsNull(withoutCard.SpDetails);
            Assert.IsNull(withoutCard.Unknown6);
        }

        [TestMethod]
        public async Task AMatesWindowShowsItsAttackTypeAsync()
        {
            var magicPet = Creature(ChickenVNum, "Joyeux Mouton", 157, 10);
            magicPet.AttackClass = 2;
            var archer = Creature(PartnerVNum, "Bob", 870, 200);
            archer.AttackClass = 1;
            var service = Build(new[]
            {
                new MateDto { MateId = 1, CharacterId = CharacterId, VNum = ChickenVNum, MateType = MateType.Pet, IsTeamMember = true },
                new MateDto { MateId = 2, CharacterId = CharacterId, VNum = PartnerVNum, MateType = MateType.Partner }
            }, magicPet, archer);
            var mates = await service.LoadAsync(CharacterId, new Inventory());

            Assert.AreEqual(AttackType.Magical, mates.Single(s => s.MateType == MateType.Pet).GenerateScp().AttackClass);
            Assert.AreEqual(AttackType.Ranged, mates.Single(s => s.MateType == MateType.Partner)
                .GenerateScn(new Inventory(), CardWithoutSkills()).AttackClass);
        }

        [TestMethod]
        public void AnAdoptedPetTakesTheNextPetSlot()
        {
            var service = Build(System.Array.Empty<MateDto>());
            var existing = new[]
            {
                new Mate { MateType = MateType.Pet, PetSlot = 0, NpcMonster = new NpcMonsterDto(), GearEffects = _ => [] },
                new Mate { MateType = MateType.Pet, PetSlot = 1, NpcMonster = new NpcMonsterDto(), GearEffects = _ => [] },
                new Mate { MateType = MateType.Partner, PetSlot = 0, NpcMonster = new NpcMonsterDto(), GearEffects = _ => [] }
            };

            var mate = service.Adopt(
                new MateDto { MateId = 9, CharacterId = CharacterId, VNum = ChickenVNum, MateType = MateType.Pet, Level = 1 },
                Creature(ChickenVNum, "Chicken", 156, 10), existing, new Inventory());

            Assert.AreEqual(2, mate.PetSlot, "pets and partners are numbered separately");
            Assert.AreEqual(9, mate.MateId, "the row id is what a later save updates");
        }

        [TestMethod]
        public void AnAdoptedPetIsReadyToShow()
        {
            var service = Build(System.Array.Empty<MateDto>());

            var mate = service.Adopt(
                new MateDto { MateId = 9, CharacterId = CharacterId, VNum = ChickenVNum, MateType = MateType.Pet, Level = 1 },
                Creature(ChickenVNum, "Chicken", 156, 10), System.Array.Empty<Mate>(), new Inventory());

            Assert.IsTrue(mate.MateTransportId >= 2000000);
            Assert.AreEqual(ChickenVNum, mate.NpcMonster.NpcMonsterVNum);
            Assert.AreEqual(15, mate.XpLoad, "a level 1 pet needs 15 experience in the recording");
        }

        [TestMethod]
        public void AnAdoptedMateJoinsWithFullHpAndMpAtItsOwnLevel()
        {
            var service = Build(System.Array.Empty<MateDto>());

            var mate = service.Adopt(
                new MateDto { MateId = 9, CharacterId = CharacterId, VNum = ChickenVNum, MateType = MateType.Pet, Level = 90, Hp = 156, Mp = 10 },
                Creature(ChickenVNum, "Chicken", 156, 10), System.Array.Empty<Mate>(), new Inventory());

            Assert.IsTrue(mate.MaxHp > 156, "a level 90 mate outgrows its kind's base HP");
            Assert.AreEqual(mate.MaxHp, mate.Hp);
            Assert.AreEqual(mate.MaxMp, mate.Mp);
        }

        private static NosCore.GameObject.Services.MateService.IPartnerSkillCatalog CardWithoutSkills()
        {
            var specialists = new Mock<NosCore.GameObject.Services.MateService.IPartnerSkillCatalog>();
            specialists.Setup(s => s.CardSkills(It.IsAny<SpecialistInstance>())).Returns([]);
            return specialists.Object;
        }
    }
}
