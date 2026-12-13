//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.StaticEntities;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Tests.Shared;
using SpecLight;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Services.ActProgressService
{
    [TestClass]
    public class ActProgressServiceTests
    {
        private readonly List<ActPartDto> _chapters =
        [
            new() { ActPartId = 1, ActId = 1, ActPartNumber = 1, MaxTs = 10, FirstTimeSpaceId = 0, TimeSpaceCount = 10 },
            new() { ActPartId = 2, ActId = 1, ActPartNumber = 2, MaxTs = 6, FirstTimeSpaceId = 10, TimeSpaceCount = 6 },
            new() { ActPartId = 7, ActId = 2, ActPartNumber = 1, MaxTs = 3 },
            new() { ActPartId = 13, ActId = 3, ActPartNumber = 1, MaxTs = 2, FirstTimeSpaceId = 64, TimeSpaceCount = 2 },
        ];

        private HashSet<short> _cleared = [];
        private RsfiPacket? _shown;

        [TestMethod]
        public async Task ANewCharacterStandsAtTheFirstChapter()
        {
            await new Spec("A character that cleared no time-space is at act 1 chapter 1, with none of its 9 cleared")
                .When(TheProgressIsShown)
                .Then(TheProgressShouldBe_, "1 1 0 9")
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ClearsCountInAnyOrder()
        {
            await new Spec("Time-spaces 0 to 5, 7 and 8 cleared, 6 left out, count 8 in the first chapter")
                .Given(TheCharacterCleared_, "0 1 2 3 4 5 7 8")
                .When(TheProgressIsShown)
                .Then(TheProgressShouldBe_, "1 1 8 9")
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheClosingTimeSpaceMovesToTheNextChapter()
        {
            await new Spec("Clearing time-space 9 after the other nine of chapter 1 moves to chapter 2 with none cleared")
                .Given(TheCharacterCleared_, "0 1 2 3 4 5 6 7 8 9")
                .When(TheProgressIsShown)
                .Then(TheProgressShouldBe_, "1 2 0 5")
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ClearsOutsideTheChapterDoNotCount()
        {
            await new Spec("Time-spaces of no chapter, or of a later one, add nothing to the chapter reached")
                .Given(TheCharacterCleared_, "518 624 64 12")
                .When(TheProgressIsShown)
                .Then(TheProgressShouldBe_, "1 1 0 9")
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AChapterWithUnknownTimeSpacesHoldsTheProgress()
        {
            await new Spec("Past the chapters whose time-spaces are known, the character waits in the next chapter with none cleared")
                .Given(TheCharacterCleared_, "0 1 2 3 4 5 6 7 8 9 10 11 12 13 14 15 64 65")
                .When(TheProgressIsShown)
                .Then(TheProgressShouldBe_, "2 1 0 2")
                .ExecuteAsync();
        }

        private void TheCharacterCleared_(string ids) => _cleared = [.. ids.Split(' ').Select(short.Parse)];

        private void TheProgressIsShown() =>
            _shown = new GameObject.Services.ActProgressService.ActProgressService(_chapters).GenerateRsfi(_cleared);

        private void TheProgressShouldBe_(string expected)
        {
            var values = expected.Split(' ').Select(byte.Parse).ToArray();
            PacketAssert.AreEqual(new RsfiPacket
            {
                Act = values[0], ActPart = values[1], Unknown1 = values[2], Unknown2 = values[3], Ts = values[2], TsMax = values[3]
            }, _shown);
        }
    }
}
