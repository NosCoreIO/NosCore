//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Services.NpcDialogService;
using NosCore.GameObject.Services.QuestService;
using NosCore.Packets.Enumerations;
using System;
using System.Collections.Generic;
using System.Linq;

namespace NosCore.GameObject.Tests.Services.QuestService
{
    [TestClass]
    public class QuestWindowTests
    {
        [TestMethod]
        public void AMainQuestShowsTheFirstQuestOfItsLine() =>
            Assert.AreEqual((short)2100, QuestOf(2123, line: 2100, secondary: false).GenerateQuestSubPacket(false).QuestLineId);

        [TestMethod]
        public void TheObjectivesComeInTheOrderOfTheQuestData()
        {
            var catalog = new QuestCatalog([], [Hunted(1, position: 2), Hunted(98, position: 0), Hunted(11, position: 1)], new NpcTalkButtonCatalog([]));

            CollectionAssert.AreEqual(new[] { 98, 11, 1 }, catalog.GetObjectives(1608).Select(o => o.FirstData).ToArray());

            static QuestObjectiveDto Hunted(int monster, byte position) =>
                new() { QuestObjectiveId = Guid.NewGuid(), QuestId = 1608, FirstData = monster, Position = position };
        }

        [TestMethod]
        public void ASecondaryQuestShowsNoLine() =>
            Assert.AreEqual((short)0, QuestOf(5386, line: 5380, secondary: true).GenerateQuestSubPacket(false).QuestLineId);

        [TestMethod]
        public void AWaitingSoundFlowerKeepsItsSlot()
        {
            Assert.AreEqual((byte)1, CharacterQuest.FreeSlot([], secondary: false, offered: [0]));
            Assert.IsFalse(CharacterQuest.HasFreeSlot([], secondary: false, offered: [0, 1, 2, 3, 4]));
        }

        [TestMethod]
        public void MainAndSecondaryQuestsGetTheirOwnSlots()
        {
            var main = QuestOf(2102, line: 2100, secondary: false);
            main.Slot = CharacterQuest.FreeSlot([], secondary: false);
            var secondary = QuestOf(5006, line: 5006, secondary: true);
            secondary.Slot = CharacterQuest.FreeSlot([main], secondary: true);
            var another = QuestOf(5050, line: 5050, secondary: true);
            another.Slot = CharacterQuest.FreeSlot([main, secondary], secondary: true);

            CollectionAssert.AreEqual(new byte[] { 0, 6, 7 }, new[] { main.Slot, secondary.Slot, another.Slot });
            Assert.AreEqual((byte)6, secondary.GenerateQuestSubPacket(false).QuestSlot);
        }

        [TestMethod]
        public void ADoneQuestFreesItsSlot()
        {
            var done = QuestOf(5006, line: 5006, secondary: true);
            done.Slot = 6;
            done.CompletedOn = NodaTime.Instant.FromUnixTimeSeconds(0);

            Assert.AreEqual((byte)6, CharacterQuest.FreeSlot([done], secondary: true));
        }

        [TestMethod]
        public void ASecondaryQuestTakesAMainSlotWhenTheSecondaryOnesAreFull()
        {
            var full = new List<CharacterQuest>();
            for (byte slot = 6; slot < 10; slot++)
            {
                var quest = QuestOf((short)(5000 + slot), line: 5000, secondary: true);
                quest.Slot = slot;
                full.Add(quest);
            }

            Assert.AreEqual((byte)0, CharacterQuest.FreeSlot(full, secondary: true));
        }

        [TestMethod]
        public void AQuestThatFollowsAnotherKeepsItsSlot()
        {
            var open = QuestOf(6136, line: 6136, secondary: true);
            open.Slot = 6;

            Assert.AreEqual((byte)7, CharacterQuest.FreeSlot([open], secondary: true, previous: 7));
        }

        [TestMethod]
        public void ASecondaryQuestThatFollowsOneDoneBeforeTheLastLoginStaysAmongTheSecondaryOnes() =>
            Assert.AreEqual((byte)6, CharacterQuest.FreeSlot([], secondary: true, previous: 0));

        [TestMethod]
        public void AQuestThatFollowsAnotherTakesTheFirstFreeSlotWhenThatSlotIsTaken()
        {
            var open = QuestOf(6136, line: 6136, secondary: true);
            open.Slot = 7;

            Assert.AreEqual((byte)6, CharacterQuest.FreeSlot([open], secondary: true, previous: 7));
        }

        [TestMethod]
        public void NoOtherQuestTakesTheStorySlot()
        {
            var full = new List<CharacterQuest>();
            foreach (var slot in new byte[] { 0, 1, 2, 3, 4, 6, 7, 8, 9 })
            {
                var quest = QuestOf((short)(5000 + slot), line: 5000, secondary: slot > 5);
                quest.Slot = slot;
                full.Add(quest);
            }

            Assert.AreNotEqual(CharacterQuest.StorySlot, CharacterQuest.FreeSlot(full, secondary: true));
            Assert.AreNotEqual(CharacterQuest.StorySlot, CharacterQuest.FreeSlot([], secondary: false, previous: CharacterQuest.StorySlot));
        }

        [TestMethod]
        public void AMainQuestThatFollowsAnotherTakesTheFirstFreeMainSlot()
        {
            var other = QuestOf(5914, line: 5914, secondary: false);
            other.Slot = 4;

            Assert.AreEqual((byte)0, CharacterQuest.FreeSlot([other], secondary: false, previous: 1));
        }

        [TestMethod]
        public void ATimeSpaceQuestCountsTheTimeSpaceToClear()
        {
            var quest = QuestOf(2105, line: 2100, secondary: false, QuestType.TimesSpace, new QuestObjectiveDto
            {
                QuestObjectiveId = Guid.NewGuid(), QuestId = 2105, FirstData = 404, SecondData = 1, ThirdData = 1
            });

            var window = quest.GenerateQuestSubPacket(false);

            Assert.AreEqual(((short)0, (short)1, false), (window.Objective1Current, window.Objective1Required, window.ObjectivesCompleted));
        }

        [TestMethod]
        public void AClearedTimeSpaceQuestReadsOneOfOne()
        {
            var objective = new QuestObjectiveDto { QuestObjectiveId = Guid.NewGuid(), QuestId = 2105, FirstData = 404, SecondData = 1, ThirdData = 1 };
            var quest = QuestOf(2105, line: 2100, secondary: false, QuestType.TimesSpace, objective);
            quest.ObjectiveProgress[objective.QuestObjectiveId] = 1;

            var window = quest.GenerateQuestSubPacket(false);

            Assert.AreEqual(((short)1, (short)1, true), (window.Objective1Current, window.Objective1Required, window.ObjectivesCompleted));
        }

        [TestMethod]
        public void ATimeSpaceQuestWithoutACountNeedsOneClear()
        {
            var quest = QuestOf(2105, line: 2100, secondary: false, QuestType.TimesSpace, new QuestObjectiveDto
            {
                QuestObjectiveId = Guid.NewGuid(), QuestId = 2105, FirstData = 404
            });

            var window = quest.GenerateQuestSubPacket(false);

            Assert.AreEqual(((short)0, (short)1, false), (window.Objective1Current, window.Objective1Required, window.ObjectivesCompleted));
        }

        [TestMethod]
        public void AGoldPaymentQuestShowsNoAmount()
        {
            var quest = QuestOf(2123, line: 2100, secondary: false, QuestType.TransmitGold, new QuestObjectiveDto
            {
                QuestObjectiveId = Guid.NewGuid(), QuestId = 2123, FirstData = 461, SecondData = 75
            });

            var window = quest.GenerateQuestSubPacket(false);

            Assert.AreEqual(((short)0, (short)0), (window.Objective1Current, window.Objective1Required));
        }

        private static CharacterQuest QuestOf(short id, short line, bool secondary, QuestType type,
            params QuestObjectiveDto[] objectives) => new()
        {
            QuestId = id,
            Quest = new Quest
            {
                QuestId = id,
                QuestLineId = line,
                IsSecondary = secondary,
                QuestType = type,
                QuestObjectives = objectives.ToList(),
            },
        };

        private static CharacterQuest QuestOf(short id, short line, bool secondary) => new()
        {
            QuestId = id,
            Quest = new Quest
            {
                QuestId = id,
                QuestLineId = line,
                IsSecondary = secondary,
                QuestType = QuestType.Hunt,
                QuestObjectives = new List<QuestObjectiveDto>(),
            },
        };
    }
}
