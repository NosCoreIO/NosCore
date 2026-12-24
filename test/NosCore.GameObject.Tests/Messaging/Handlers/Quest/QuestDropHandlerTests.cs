//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Arch.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Group;
using NosCore.Data.Enumerations.Interaction;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.Quest;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.GroupService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.MateService;
using NosCore.GameObject.Services.QuestService;
using NosCore.Packets.Enumerations;
using NosCore.Tests.Shared;
using QuestModel = NosCore.GameObject.Services.QuestService.Quest;

namespace NosCore.GameObject.Tests.Messaging.Handlers.Quest
{
    [TestClass]
    public class QuestDropHandlerTests
    {
        private TestWorld World;
        private ClientSession _first;
        private ClientSession _second;
        private MapInstance _map;
        private MonsterComponentBundle _monster;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _first = await World.CreateSessionAsync();
            _second = await World.CreateSessionAsync();
            _map = World.GetBaseMap(0);
            World.UseReal<IQuestDropService, QuestDropService>();
            var template = new NpcMonsterDto { NpcMonsterVNum = 1, Level = 10, MaxHp = 100, MaxMp = 50 };
            _map.LoadMonsters(
                new List<MapMonsterDto> { new() { MapMonsterId = 200, MapId = 0, MapX = 5, MapY = 4, VNum = 1 } },
                new NosCore.GameObject.Services.BattleService.NpcMonsterCatalog(new List<NpcMonsterDto> { template }));
            _monster = _map.EnumerateMonsters().Single();
        }

        private Task KillAsync(Dictionary<Entity, int> hits) =>
            World.Create<QuestDropHandler>().Handle(new EntityDiedEvent(_monster, _first.Character, hits));

        [TestMethod]
        public async Task AQuestItemDropsOnlyForTheAttackerCollectingIt()
        {
            _first.Character.Quests.TryAdd(System.Guid.NewGuid(), new CharacterQuest
            {
                QuestId = 1600,
                Quest = new QuestModel
                {
                    QuestId = 1600, QuestType = QuestType.Collect,
                    QuestObjectives = [new QuestObjectiveDto { QuestObjectiveId = System.Guid.NewGuid(), QuestId = 1600, FirstData = 1, SecondData = 1013, ThirdData = 1, FourthData = 1000 }],
                },
            });

            await KillAsync(new Dictionary<Entity, int> { [_first.Character.Entity] = 1, [_second.Character.Entity] = 1 });

            var drop = _map.GetMapItemBundles().Single(i => i.VNum == 1013);
            Assert.AreEqual(_first.Character.CharacterId, drop.OwnerId);
            Assert.IsTrue(drop.GenerateDrop().IsQuest);
        }

        [TestMethod]
        public async Task ARaidQuestItemDropsForAPartyMemberWhoDidNotHit()
        {
            var party = new Group(GroupType.Group, World.SessionGroupFactory);
            _first.Character.JoinGroup(party);
            _second.Character.JoinGroup(party);
            _second.Character.Quests.TryAdd(System.Guid.NewGuid(), new CharacterQuest
            {
                QuestId = 2001,
                Quest = new QuestModel
                {
                    QuestId = 2001, QuestType = QuestType.CollectInRaid,
                    QuestObjectives = [new QuestObjectiveDto { QuestObjectiveId = System.Guid.NewGuid(), QuestId = 2001, FirstData = 1, SecondData = 1013, ThirdData = 50, FourthData = 50 }],
                },
            });

            await KillAsync(new Dictionary<Entity, int> { [_first.Character.Entity] = 100 });

            var drop = _map.GetMapItemBundles().Single(i => i.VNum == 1013);
            Assert.AreEqual(_second.Character.CharacterId, drop.OwnerId);
        }

        [TestMethod]
        [DataRow(false, DisplayName = "The pet's owner collects")]
        [DataRow(true, DisplayName = "A member of the owner's party collects")]
        public async Task AKillOnlyAPetFoughtDropsTheQuestItem(bool partyMemberCollects)
        {
            var collector = partyMemberCollects ? _second : _first;
            if (partyMemberCollects)
            {
                var party = new Group(GroupType.Group, World.SessionGroupFactory);
                _first.Character.JoinGroup(party);
                _second.Character.JoinGroup(party);
            }

            collector.Character.Quests.TryAdd(System.Guid.NewGuid(), new CharacterQuest
            {
                QuestId = 1600,
                Quest = new QuestModel
                {
                    QuestId = 1600, QuestType = QuestType.Collect,
                    QuestObjectives = [new QuestObjectiveDto { QuestObjectiveId = System.Guid.NewGuid(), QuestId = 1600, FirstData = 1, SecondData = 1013, ThirdData = 1, FourthData = 1000 }],
                },
            });
            var pet = TestMates.Pet(_first.Character.CharacterId);
            _first.Character.Mates[pet.MateTransportId] = pet;
            await pet.SpawnAsync(_first.Character, _map, 6, 5, World.Create<PartnerSkillCatalog>());

            await KillAsync(new Dictionary<Entity, int> { [pet.Entity.NotNull().Entity] = 100 });

            var drop = _map.GetMapItemBundles().Single(i => i.VNum == 1013);
            Assert.AreEqual(collector.Character.CharacterId, drop.OwnerId);
        }
    }
}
