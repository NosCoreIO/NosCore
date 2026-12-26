//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Algorithm.FamilyExperienceService;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Family;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.FamilyService;
using NosCore.Packets.ServerPackets.Families;
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using System;
using System.Linq;
using NosCore.Algorithm.FamilyUpgradeService;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NodaTime;
using System.Collections.Generic;
using System.Threading.Tasks;
using Family = NosCore.GameObject.Services.FamilyService.Family;
using Game18NConstString = NosCore.Packets.Enumerations.Game18NConstString;
using GenderType = NosCore.Packets.Enumerations.GenderType;

namespace NosCore.GameObject.Tests.Services.FamilyService
{
    [TestClass]
    public class FamilyPacketTests
    {
        private TestWorld World;
        private ClientSession _session;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
        }

        private static Family Lanterns(long characterId, FamilyAuthority authority = FamilyAuthority.Member)
        {
            var family = new Family
            {
                FamilyId = 4021,
                Name = "-Lanterns-",
                FamilyLevel = 7,
                FamilyExperience = 120000,
                MaxSize = 70,
                FamilyHeadGender = GenderType.Male,
                ManagerCanInvite = true,
                ManagerCanNotice = true,
                ManagerCanShout = true,
                ManagerCanGetHistory = true,
                MemberCanGetHistory = true,
                FamilyMessage = "meet at the fountain",
                HeadCharacterName = "Marrow"
            };
            family.Members = new List<FamilyCharacterDto>
            {
                new()
                {
                    FamilyCharacterId = 1,
                    FamilyId = family.FamilyId,
                    CharacterId = characterId,
                    Authority = authority
                }
            };
            return family;
        }

        [TestMethod]
        public void TheTagCarriesTheFamilyIdTheRankAndTheBareName()
        {
            _session.Character.Family = Lanterns(_session.Character.CharacterId);

            var packet = _session.Character.GenerateGidx();

            Assert.AreEqual(4021, packet.FamilyId);
            Assert.AreEqual(Game18NConstString.Member, packet.FamilyRank);
            Assert.AreEqual("-Lanterns-", packet.FamilyName);
            Assert.AreEqual(7, packet.FamilyLevel);
        }

        [TestMethod]
        [DataRow(FamilyAuthority.Head, Game18NConstString.Familyhead)]
        [DataRow(FamilyAuthority.Assistant, Game18NConstString.Familydeputy)]
        [DataRow(FamilyAuthority.Manager, Game18NConstString.Familykeeper)]
        [DataRow(FamilyAuthority.Member, Game18NConstString.Member)]
        public void EachAuthorityIsShownWithTheClientsOwnRankText(FamilyAuthority authority, Game18NConstString rank)
        {
            _session.Character.Family = Lanterns(_session.Character.CharacterId, authority);

            Assert.AreEqual(rank, _session.Character.GenerateGidx().FamilyRank);
            Assert.AreEqual(rank, _session.Character.GenerateIn().InCharacterSubPacket.NotNull().FamilySubPacket.NotNull().FamilyRank);
            Assert.AreEqual(rank, _session.Character.GenerateCInfo().FamilyRank);
        }

        [TestMethod]
        public void OtherPlayersSeeTheFamilyInTheMapEntry()
        {
            _session.Character.Family = Lanterns(_session.Character.CharacterId);

            var sub = _session.Character.GenerateIn().InCharacterSubPacket.NotNull();

            PacketAssert.AreEqual(new FamilySubPacket { FamilyId = 4021, FamilyRank = Game18NConstString.Member },
                sub.FamilySubPacket.NotNull());
            Assert.AreEqual("-Lanterns-", sub.FamilyName);
        }

        [TestMethod]
        public void AMapEntryWithoutAFamilyHasNoFamilyField()
        {
            _session.Character.Family = null;

            var sub = _session.Character.GenerateIn().InCharacterSubPacket.NotNull();

            Assert.IsNull(sub.FamilySubPacket, "the serializer writes an absent family as -1");
            Assert.IsNull(sub.FamilyName, "the serializer writes a null string as -");
        }

        [TestMethod]
        public void TheOwnCharacterInfoCarriesTheFamily()
        {
            _session.Character.Family = Lanterns(_session.Character.CharacterId, FamilyAuthority.Head);

            var packet = _session.Character.GenerateCInfo();

            Assert.AreEqual((4021, Game18NConstString.Familyhead, "-Lanterns-"),
                (packet.FamilyId, packet.FamilyRank, packet.FamilyName));
        }

        [TestMethod]
        public void TheOwnCharacterInfoWithoutAFamilyHasNoRank()
        {
            _session.Character.Family = null;

            var packet = _session.Character.GenerateCInfo();

            Assert.AreEqual(((long?)null, (Game18NConstString?)null, (string?)null),
                (packet.FamilyId, packet.FamilyRank, packet.FamilyName));
        }

        [TestMethod]
        public void ACharacterWithNoFamilyIsStillToldSo()
        {
            // Silence would leave the last tag on screen.
            _session.Character.Family = null;

            var packet = _session.Character.GenerateGidx();

            Assert.IsNull(packet.FamilyId);
            Assert.IsNull(packet.FamilyName, "the serializer writes a null string as -");
            Assert.AreEqual(0, packet.FamilyLevel);
        }

        [TestMethod]
        public void TheWindowCarriesTheFamilyAndItsHead()
        {
            _session.Character.Family = Lanterns(_session.Character.CharacterId);

            var packet = _session.Character.GenerateGInfo(new FamilyExperienceService()).NotNull();

            Assert.AreEqual("-Lanterns-", packet.FamilyName);
            Assert.AreEqual("Marrow", packet.CharacterName);
            Assert.AreEqual(GenderType.Male, packet.FamilyHeadGenderType);
            Assert.AreEqual(7, packet.FamilyLevel);
            Assert.AreEqual(120000, packet.FamilyXp);
            Assert.AreEqual(70, packet.MembersCapacity);
            Assert.IsTrue(packet.FamilyManagerCanInvit);
            Assert.AreEqual("meet at the fountain", packet.FamilyMessage);
        }

        [TestMethod]
        public void NoFamilyMeansNoWindow()
        {
            _session.Character.Family = null;

            Assert.IsNull(_session.Character.GenerateGInfo(new FamilyExperienceService()));
        }

        [TestMethod]
        public void NoFamilyLeavesEveryFamilyFieldEmpty()
        {
            _session.Character.Family = null;

            PacketAssert.AreEqual(new GidxPacket
            {
                VisualType = VisualType.Player,
                VisualId = _session.Character.VisualId,
                FamilyId = null,
                FamilyRank = null,
                FamilyName = null,
                FamilyLevel = 0,
                FamilyIcons = [],
            }, _session.Character.GenerateGidx());
        }

        [TestMethod]
        [DataRow(FamilyLogType.MissionCompleted, Packets.Enumerations.FamilyLogType.MissionCompleted)]
        [DataRow(FamilyLogType.ChampionLevelUp, Packets.Enumerations.FamilyLogType.ChampionLevelUp)]
        [DataRow(FamilyLogType.DailyMessage, Packets.Enumerations.FamilyLogType.DailyMessage)]
        public void AHistoryEntryGoesOutWithTheTypeTheClientKnows(FamilyLogType stored, Packets.Enumerations.FamilyLogType sent)
        {
            var now = World.Clock.GetCurrentInstant();

            Assert.AreEqual(sent, new[] { new FamilyLogDto { FamilyLogType = stored, Timestamp = now } }.GenerateGhis(now).Entries.NotNull().Single().NotNull().Type);
        }

        [TestMethod]
        public void AFamilyGoesOutWithItsIdNameAndLevel()
        {
            _session.Character.Family = Lanterns(_session.Character.CharacterId);

            PacketAssert.AreEqual(new GidxPacket
            {
                VisualType = VisualType.Player,
                VisualId = _session.Character.VisualId,
                FamilyId = 4021,
                FamilyRank = Game18NConstString.Member,
                FamilyName = "-Lanterns-",
                FamilyLevel = 7,
                FamilyIcons = [0, 0, 0],
            }, _session.Character.GenerateGidx());
        }

        [TestMethod]
        public void TheProfileCardNamesTheFamilyAndTheRank()
        {
            _session.Character.Family = Lanterns(_session.Character.CharacterId, FamilyAuthority.Manager);

            var card = _session.Character.GenerateReqInfo();

            Assert.AreEqual((4021L, Game18NConstString.Familykeeper, "-Lanterns-"), (card.FamilyId, card.FamilyRank, card.FamilyName));
        }

        [TestMethod]
        public void TheRewardsTabListsTheBestUpgradesTheBonusesAndTheBoostersHours()
        {
            var family = Lanterns(_session.Character.CharacterId);
            family.AttackAndDefenceBoost = 2;
            family.Quests =
            [
                new FamilyQuestStatus(new FamilyQuestDto { QuestId = 9116, Bonus = FamilyBonus.Dodge, BonusItemVNum = 13300 },
                    new FamilyQuestProgressDto { CompletedAt = World.Clock.GetCurrentInstant() }),
                new FamilyQuestStatus(new FamilyQuestDto { QuestId = 9117, Bonus = FamilyBonus.HitRate, BonusItemVNum = 13301 },
                    new FamilyQuestProgressDto())
            ];
            family.LoadRewards(Enumerable.Range(0, 3).Select(level => new FamilyUpgradeDto
            {
                ItemVNum = (short)(9679 + level), UpgradeType = FamilyUpgradeType.AttackAndDefence, UpgradeLevel = (byte)level
            }), new FamilyUpgradeService());
            _session.Character.Family = family;
            _session.Character.StaticBonusList.Add(new StaticBonusDto
            {
                StaticBonusType = StaticBonusType.FamilyExperienceBooster, DateEnd = World.Clock.GetCurrentInstant() + Duration.FromHours(30)
            });

            PacketAssert.AreEqual(new FmpPacket
            {
                Entries =
                [
                    new FmpSubPacket { ItemVNum = 9680 },
                    new FmpSubPacket { ItemVNum = 13300 },
                    new FmpSubPacket { ItemVNum = 9757, Value = 30 }
                ]
            }, _session.Character.GenerateFmp(World.Clock.GetCurrentInstant()));
        }

        [TestMethod]
        public void ACharacterWithoutAFamilyHasNoRewardsTab() =>
            Assert.IsNull(_session.Character.GenerateFmp(World.Clock.GetCurrentInstant()));
    }
}
