//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.QuestService;
using NosCore.GameObject.Services.QuestService.Handlers;
using NosCore.Packets.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.QuestService
{
    [TestClass]
    public class CatchBiggestFishQuestTests
    {
        private const short WantedFish = 10401;
        private const short OtherFish = 10402;
        private const short WantedSize = 20;

        private TestWorld World;
        private ClientSession Session;
        private CharacterQuest Quest;
        private bool Completes;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
        }

        [TestMethod]
        [DataRow(WantedFish, WantedSize, 1, true)]
        [DataRow(WantedFish, (short)38, 1, true)]
        [DataRow(WantedFish, (short)19, 1, false)]
        [DataRow(OtherFish, WantedSize, 1, false)]
        [DataRow(WantedFish, WantedSize, 2, false)]
        public async Task OnlyTheFishOfAtLeastTheSizeCounts(short fish, short size, int wanted, bool completes)
        {
            await new Spec("A biggest fish quest wants its own fish, of at least its size")
                .Given(AQuestFor_Fish, wanted)
                .WhenAsync(Catching_Of_Cm, fish, size)
                .Then(TheQuestIsComplete_, completes)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheLastFishCompletesTheQuest()
        {
            await new Spec("Every fish it asks for has to be caught")
                .Given(AQuestFor_Fish, 2)
                .AndAsync(Catching_Of_Cm, WantedFish, WantedSize)
                .WhenAsync(Catching_Of_Cm, WantedFish, WantedSize)
                .Then(TheQuestIsComplete_, true)
                .ExecuteAsync();
        }

        private void AQuestFor_Fish(int amount) => Quest = new CharacterQuest
        {
            Quest = new Quest
            {
                QuestType = QuestType.CatchBiggestFish,
                QuestObjectives =
                    [new QuestObjectiveDto { QuestObjectiveId = Guid.NewGuid(), FirstData = WantedSize, SecondData = WantedFish, ThirdData = amount }],
            },
        };

        private async Task Catching_Of_Cm(short fish, short size) =>
            Completes = await World.Create<CatchBiggestFishQuestHandler>().OnFishCaughtAsync(Session.Character, fish, size, Quest);

        private void TheQuestIsComplete_(bool expected) => Assert.AreEqual(expected, Completes);
    }
}
