//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Dto;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Tests.Shared;
using SpecLight;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Ecs.Extensions
{
    [TestClass]
    public class FishExtensionsTests
    {
        private static readonly string EmptyLog =
            string.Join(' ', Enumerable.Range(0, 100).Select(index => $"{index}.0.0"));

        private TestWorld World;
        private ClientSession Session;
        private FishPacket FishLog;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            Session.Character.Titles = new List<TitleDto>();
        }

        [TestMethod]
        public async Task AFreshCharacterGetsAnEmptyFishLog()
        {
            await new Spec("A character without titles gets the 100 empty fish log rows")
                .When(WritingTheFishLog)
                .Then(TheFishLogShouldEndWith_, "2 -1.0.0")
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheFishLogEndsWithTheShownTitleAndTheTitleInEffect()
        {
            await new Spec("The fish log ends with the shown title then the title in effect, as titinfo has them")
                .Given(TheCharacterShowsTitle_AndUsesTheEffectOf_, (short)9373, (short)9356)
                .When(WritingTheFishLog)
                .Then(TheFishLogShouldEndWith_, "2 -1.9373.9356")
                .ExecuteAsync();
        }

        private void TheCharacterShowsTitle_AndUsesTheEffectOf_(short shown, short inEffect) =>
            Session.Character.Titles = new List<TitleDto>
            {
                new TitleDto { TitleType = shown, Visible = true, Active = false },
                new TitleDto { TitleType = inEffect, Visible = false, Active = true }
            };

        private void WritingTheFishLog() => FishLog = Session.Character.GenerateFishLog();

        private void TheFishLogShouldEndWith_(string tail) =>
            PacketAssert.AreEqual(new FishPacket { Type = 0, Body = $"{EmptyLog} {tail}" }, FishLog);
    }
}
