//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Options;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Core.Configuration;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Interaction;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.SkillService;
using NosCore.GameObject.Services.CharacterService;
using NosCore.GameObject.Services.MateService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Services.CharacterService
{
    [TestClass]
    public class StarterGearTests
    {
        private TestWorld World;
        private const short Weapon = 1;
        private const short Fairy = 2;
        private const short Seed = 1012;
        private const short Costume = 924;
        private const short SpecialistCard = 912;

        private readonly List<IItemInstanceDto> _savedItems = new();
        private readonly List<InventoryItemInstanceDto> _savedSlots = new();
        private IOptions<WorldConfiguration> _configuration;
        private ClientSession _session;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            var configuration = World.WorldConfiguration.Value;
            configuration.BackpackSize = 48;
            configuration.BasicEquipments = new Dictionary<string, Dictionary<StarterOrigin, List<BasicEquipment>>>
            {
                [nameof(CharacterClassType.Adventurer)] = new()
                {
                    [StarterOrigin.CreateAndUpgrade] = new()
                    {
                        new BasicEquipment { VNum = Weapon, Amount = 1, Rare = 2, Upgrade = 3, NoscorePocketType = NoscorePocketType.Equipment },
                        new BasicEquipment { VNum = Seed, Amount = 10, NoscorePocketType = NoscorePocketType.Main }
                    }
                },
                [nameof(CharacterClassType.Swordsman)] = new()
                {
                    [StarterOrigin.Create56] = new() { new BasicEquipment { VNum = Costume, Amount = 1, NoscorePocketType = NoscorePocketType.Equipment } },
                    [StarterOrigin.Create81] = new() { new BasicEquipment { VNum = Fairy, Amount = 1, NoscorePocketType = NoscorePocketType.Equipment } },
                    [StarterOrigin.CreateAndUpgrade] = new() { new BasicEquipment { VNum = Fairy, Amount = 1, NoscorePocketType = NoscorePocketType.Equipment } }
                }
            };
            _configuration = World.WorldConfiguration;
            _session = await World.CreateSessionAsync();
        }

        private async Task CreateAsync(CharacterClassType @class, bool allClassAvailable = false)
        {
            _configuration.Value.AllClassAvailableOnCreate = allClassAvailable;
            var itemInstances = DaoMock.Create<IItemInstanceDto?, Guid>();
            itemInstances.Setup(s => s.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<IItemInstanceDto?>>()))
                .Callback<IEnumerable<IItemInstanceDto?>>(items => _savedItems.AddRange(items.OfType<IItemInstanceDto>()))
                .ReturnsAsync(true);
            var slots = DaoMock.Create<InventoryItemInstanceDto, Guid>();
            slots.Setup(s => s.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<InventoryItemInstanceDto>>()))
                .Callback<IEnumerable<InventoryItemInstanceDto>>(items => _savedSlots.AddRange(items))
                .ReturnsAsync(true);

            World.Inject(itemInstances.Object);
            World.Inject(slots.Object);
            World.UseReal<IRespawnService, RespawnService>();
            var service = World.Create<CharacterCreationService>();
            _session = World.SignInAgain(_session);
            await service.CreateAsync(_session, new CharacterCreationRequest("Starter", 2, @class, default, default, default));
        }

        [TestMethod]
        [DataRow(CharacterClassType.Adventurer, false, 0)]
        [DataRow(CharacterClassType.Swordsman, false, 0)]
        [DataRow(CharacterClassType.Swordsman, true, 60)]
        [DataRow(CharacterClassType.MartialArtist, false, 0)]
        public async Task TheSkillPointsOfTheJobLevelsSkippedAtCreationAreWithheld(CharacterClassType @class,
            bool allClassAvailable, int withheld)
        {
            await CreateAsync(@class, allClassAvailable);

            var character = (await World.CharacterDao.FirstOrDefaultAsync(c => c.Name == "Starter")).NotNull();
            Assert.AreEqual(withheld, character.WithheldSkillPoints);
        }

        [TestMethod]
        public async Task AnAdventurerStartsWithTheConfiguredPack()
        {
            await CreateAsync(CharacterClassType.Adventurer);

            var weapon = _savedItems.Single(s => s.ItemVNum == Weapon);
            Assert.AreEqual((sbyte)2, weapon.Rare);
            Assert.AreEqual((byte)3, weapon.Upgrade);
            Assert.AreEqual((short)10, _savedItems.Single(s => s.ItemVNum == Seed).Amount);
            Assert.AreEqual(2, _savedItems.Count);

            Assert.AreEqual(NoscorePocketType.Equipment, _savedSlots.Single(s => s.ItemInstanceId == weapon.Id).Type);
            Assert.AreEqual(NoscorePocketType.Main, _savedSlots.Single(s => s.ItemInstanceId != weapon.Id).Type);
        }

        [TestMethod]
        public async Task AClassCreatedAtLevel56GetsTheLevel56Pack()
        {
            await CreateAsync(CharacterClassType.Swordsman);

            CollectionAssert.AreEqual(new[] { Costume }, _savedItems.Select(s => s.ItemVNum).ToArray());
        }

        [TestMethod]
        public async Task AStarterSpecialistCardComesAsThePackDescribesIt()
        {
            _configuration.Value.BasicEquipments[nameof(CharacterClassType.Swordsman)][StarterOrigin.Create56] =
            [
                new BasicEquipment { VNum = SpecialistCard, Amount = 1, Upgrade = 5, SpLevel = 21, IsLimited = true, NoscorePocketType = NoscorePocketType.Equipment }
            ];

            await CreateAsync(CharacterClassType.Swordsman);

            var card = _savedItems.OfType<SpecialistInstanceDto>().Single();
            Assert.AreEqual((byte)21, card.SpLevel);
            Assert.AreEqual((byte)5, card.Upgrade);
            Assert.IsTrue(card.IsLimited);
        }

        [TestMethod]
        public async Task AClassWithALaterStoryStartsAtItsPlaceWithItsReputationAndTheEarlierTimeSpacesCleared()
        {
            _configuration.Value.StartingStories = new Dictionary<string, Dictionary<StarterOrigin, StartingStory>>
            {
                [nameof(CharacterClassType.Swordsman)] = new() { [StarterOrigin.Create56] = new()
                {
                    Chapter = 12,
                    Place = new StartingPlace { MapId = 20, MinX = 7, MaxX = 7, MinY = 94, MaxY = 94 },
                    Reputation = 10000,
                    ClearsTimeSpacesBelowLevel = true
                } }
            };
            World.Inject(new List<ScriptedInstanceDto>
            {
                new() { ScriptedInstanceId = 1, TimeSpaceId = 45, LevelMinimum = 55, Type = ScriptedInstanceType.TimeSpace },
                new() { ScriptedInstanceId = 2, TimeSpaceId = 46, LevelMinimum = 56, Type = ScriptedInstanceType.TimeSpace },
                new() { ScriptedInstanceId = 3, LevelMinimum = 20, Type = ScriptedInstanceType.Raid }
            });
            var cleared = new List<CompletedTimeSpaceDto>();
            var completedTimeSpaces = DaoMock.Create<CompletedTimeSpaceDto, Guid>();
            completedTimeSpaces.Setup(s => s.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<CompletedTimeSpaceDto>>()))
                .Callback<IEnumerable<CompletedTimeSpaceDto>>(rows => cleared.AddRange(rows))
                .ReturnsAsync(true);
            World.Inject(completedTimeSpaces.Object);

            await CreateAsync(CharacterClassType.Swordsman);

            var character = (await World.CharacterDao.FirstOrDefaultAsync(c => c.Name == "Starter")).NotNull();
            Assert.AreEqual((20, 7, 94), (character.MapId, character.MapX, character.MapY));
            Assert.AreEqual(10000, character.Reput);
            CollectionAssert.AreEqual(new short[] { 45 }, cleared.Select(c => c.TimeSpaceId).ToArray());
        }

        [TestMethod]
        public async Task AClassCreatedWithEveryClassOpenGetsTheLevel81Pack()
        {
            await CreateAsync(CharacterClassType.Swordsman, allClassAvailable: true);

            CollectionAssert.AreEqual(new[] { Fairy }, _savedItems.Select(s => s.ItemVNum).ToArray());
            var character = (await World.CharacterDao.FirstOrDefaultAsync(c => c.Name == "Starter")).NotNull();
            Assert.AreEqual((81, 80), (character.Level, character.JobLevel));
        }

        [TestMethod]
        [DataRow(CharacterClassType.Adventurer, false, FactionType.Neutral, true)]
        [DataRow(CharacterClassType.Swordsman, false, FactionType.Angel, false)]
        [DataRow(CharacterClassType.Swordsman, true, FactionType.Angel, false)]
        public async Task ACharacterCreatedWithAClassStandsWithTheAngels(CharacterClassType @class, bool allClassAvailable,
            FactionType faction, bool quickGetUp)
        {
            await CreateAsync(@class, allClassAvailable);

            var character = (await World.CharacterDao.FirstOrDefaultAsync(c => c.Name == "Starter")).NotNull();
            Assert.AreEqual((faction, quickGetUp), (character.Faction, character.QuickGetUp));
        }

        [TestMethod]
        public async Task ABoundStarterItemBelongsToTheNewCharacter()
        {
            _configuration.Value.BasicEquipments[nameof(CharacterClassType.Swordsman)][StarterOrigin.Create81][0].IsBound = true;

            await CreateAsync(CharacterClassType.Swordsman, allClassAvailable: true);

            var character = (await World.CharacterDao.FirstOrDefaultAsync(c => c.Name == "Starter")).NotNull();
            Assert.AreEqual(character.CharacterId, _savedItems.Single().BoundCharacterId);
        }

        [TestMethod]
        [DataRow(false, Costume)]
        [DataRow(true, SpecialistCard)]
        public async Task AMartialArtistGetsTheOpenClassPackOnlyWithEveryClassOpen(bool allClassAvailable, short expected)
        {
            _configuration.Value.BasicEquipments[nameof(CharacterClassType.MartialArtist)] = new()
            {
                [StarterOrigin.Create56] = [new BasicEquipment { VNum = Costume, Amount = 1, NoscorePocketType = NoscorePocketType.Equipment }],
                [StarterOrigin.Create81] = [new BasicEquipment { VNum = SpecialistCard, Amount = 1, NoscorePocketType = NoscorePocketType.Equipment }]
            };

            await CreateAsync(CharacterClassType.MartialArtist, allClassAvailable);

            CollectionAssert.AreEqual(new[] { expected }, _savedItems.Select(s => s.ItemVNum).ToArray());
        }

        [TestMethod]
        [DataRow(true, 50000)]
        [DataRow(false, 0)]
        public async Task AStartWithAdditionalSpecialistPointsHasThem(bool allClassAvailable, int expected)
        {
            _configuration.Value.StartingStories = new Dictionary<string, Dictionary<StarterOrigin, StartingStory>>
            {
                [nameof(CharacterClassType.Swordsman)] = new()
                {
                    [StarterOrigin.Create56] = new() { Chapter = 12 },
                    [StarterOrigin.Create81] = new() { Chapter = 23, AdditionalSpecialistPoints = 50000 }
                }
            };

            await CreateAsync(CharacterClassType.Swordsman, allClassAvailable);

            var character = (await World.CharacterDao.FirstOrDefaultAsync(c => c.Name == "Starter")).NotNull();
            Assert.AreEqual((10000, expected), (character.SpPoint, character.SpAdditionPoint));
        }

        [TestMethod]
        public async Task AClassWithoutAPackStartsEmpty()
        {
            await CreateAsync(CharacterClassType.Archer);

            Assert.AreEqual(0, _savedItems.Count);
        }

        [TestMethod]
        public async Task ChangingClassAddsTheNewClassPack()
        {
            _session.Character.MapInstance = World.GetBaseMap(1);

            await World.Create<ClassChangeService>().ChangeClassAsync(_session, CharacterClassType.Swordsman);

            Assert.AreEqual(CharacterClassType.Swordsman, _session.Character.Class);
            Assert.IsTrue(_session.Character.Inventory.Values.Any(s => s.ItemInstance.ItemVNum == Fairy));
        }

        [TestMethod]
        public async Task WhatThePackSaysIsWornComesInWorn()
        {
            _configuration.Value.BasicEquipments[nameof(CharacterClassType.Swordsman)][StarterOrigin.CreateAndUpgrade][0].NoscorePocketType = NoscorePocketType.Wear;
            _session.Character.MapInstance = World.GetBaseMap(1);

            await World.Create<ClassChangeService>().ChangeClassAsync(_session, CharacterClassType.Swordsman);

            Assert.AreEqual(Fairy, _session.Character.Inventory.Values.Single(s => s.Type == NoscorePocketType.Wear).ItemInstance.ItemVNum);
            Assert.IsFalse(_session.LastPackets.OfType<IvnPacket>().Any());
            Assert.IsTrue(_session.LastPackets.OfType<EquipPacket>().Any());
        }

        [TestMethod]
        public async Task ChangingClassWithEquipmentWornAddsNothing()
        {
            _session.Character.MapInstance = World.GetBaseMap(1);
            var worn = World.InventoryService.AddItemToPocket(_session.Character,
                GameObject.Services.InventoryService.InventoryItemInstance.Create(World.GenerateItemProvider().Create(Weapon, 1), _session.Character.CharacterId),
                NoscorePocketType.Equipment).NotNull().First();
            Assert.IsNotNull(World.InventoryMoves.MoveInPocket(_session.Character, worn.Slot, worn.Type, NoscorePocketType.Wear, 0, false));

            await World.Create<ClassChangeService>().ChangeClassAsync(_session, CharacterClassType.Swordsman);

            Assert.AreNotEqual(CharacterClassType.Swordsman, _session.Character.Class);
            Assert.IsFalse(_session.Character.Inventory.Values.Any(s => s.ItemInstance.ItemVNum == Fairy));
        }
    }
}
