//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Globalization;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.Shared.Enumerations;
using System.Linq;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    [TestClass]
    public class DignityTests
    {
        private static Func<InPacket, bool> PreyOnTheMap =>
            packet => packet.VisualType == VisualType.Monster && packet.VNum == WorldData.PreyVNum.ToString(CultureInfo.InvariantCulture)
                && packet.VisualId == WorldData.Prey;

        [TestMethod]
        public async Task CompletingAQuestRestoresDignityToTheMaximumWithoutAnnouncingIt()
        {
            var player = await Harness.AddPlayerAsync("Alice", WorldData.Meadow, 30, 71, c =>
            {
                c.Level = 25;
                c.Dignity = 80;
            });
            await Harness.GiveQuestAsync(player, WorldData.PreyQuest);
            await using var alice = Harness.Client(player);
            await alice.EnterWorldAsync(player.Slot);

            await alice.ExpectSinceAsync(0, PreyOnTheMap, "the prey on the map");
            var (_, cast) = await Steps.KillAsync(alice, WorldData.Prey);

            await alice.ExpectSinceAsync<FdPacket>(cast, p => p.Dignity == 100, "dignity back at the maximum", TimeSpan.FromSeconds(10));
            Assert.IsTrue(await alice.NoneSinceAsync<SayiPacket>(cast, p => p.Message == Game18NConstString.DignityIncreased, TimeSpan.FromSeconds(1)));
        }

        [TestMethod]
        public async Task EverySecondKillAboveTheCharactersLevelRaisesTheDignityAndBystandersSeeItsIconChange()
        {
            var player = await Harness.AddPlayerAsync("Alice", WorldData.Meadow, 70, 32, c =>
            {
                c.Level = 25;
                c.Dignity = -100;
            });
            await using var bob = await Harness.EnterAsync("Bob", WorldData.Meadow, 72, 32);
            await using var alice = Harness.Client(player);
            await alice.EnterWorldAsync(player.Slot);
            await alice.ExpectSinceAsync<InPacket>(0, p => p.VisualType == VisualType.Monster && p.VisualId == WorldData.SecondElder,
                "the elders on the map");
            var seen = bob.Mark();

            var (_, cast) = await Steps.KillAsync(alice, WorldData.FirstElder);

            Assert.IsTrue(await bob.NoneSinceAsync<InPacket>(seen, p => p.VisualType == VisualType.Player && p.VisualId == alice.CharacterId,
                TimeSpan.FromSeconds(1)), "half a point moves nothing");
            await alice.ExpectSinceAsync<SkillResetPacket>(cast, p => p.CastId == 0, "the skill ready again");
            seen = bob.Mark();

            await Steps.KillAsync(alice, WorldData.SecondElder);

            await bob.ExpectSinceAsync<InPacket>(seen, p => p.VisualType == VisualType.Player && p.VisualId == alice.CharacterId,
                "Alice out of the low dignity band");
        }

        [TestMethod]
        public async Task AModeratorsNewIconKeepsTheSupportTagForBystanders()
        {
            var player = await Harness.AddPlayerAsync("Mod", WorldData.Meadow, 95, 32, c =>
            {
                c.Level = 25;
                c.Dignity = -100;
            }, AuthorityType.Moderator);
            await using var bob = await Harness.EnterAsync("Bob", WorldData.Meadow, 97, 32);
            await using var moderator = Harness.Client(player);
            await moderator.EnterWorldAsync(player.Slot);
            await moderator.ExpectSinceAsync<InPacket>(0, p => p.VisualType == VisualType.Monster && p.VisualId == WorldData.FourthElder,
                "the elders on the map");
            var (_, firstCast) = await Steps.KillAsync(moderator, WorldData.ThirdElder);
            await moderator.ExpectSinceAsync<SkillResetPacket>(firstCast, p => p.CastId == 0, "the skill ready again");
            var seen = bob.Mark();

            await Steps.KillAsync(moderator, WorldData.FourthElder);

            var refreshed = await bob.ExpectSinceAsync<InPacket>(seen, p => p.VisualType == VisualType.Player && p.VisualId == moderator.CharacterId,
                "the moderator out of the low dignity band");
            Assert.AreEqual($"[Support]{player.Name}", refreshed.Name);
        }
    }
}
