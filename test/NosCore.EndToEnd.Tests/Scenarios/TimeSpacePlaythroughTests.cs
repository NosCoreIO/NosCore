//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Database.Entities;
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.TimeSpaces;
using NosCore.Shared.Enumerations;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    [TestClass]
    public class TimeSpacePlaythroughTests
    {
        private const int OwnClock = 1;
        private const int LoserModeFailures = 2;

        // Too many rooms to clear on the normal clock without knowing the way, so the runner earns loser mode first.
        private static readonly string[] LoserModeRuns =
        [
            "timespace-20", "timespace-28", "timespace-30", "timespace-34", "timespace-37", "timespace-47",
            "timespace-52", "timespace-519", "timespace-520", "timespace-628"
        ];

        [TestMethod]
        public async Task TimeSpace0CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-00");

        [TestMethod]
        public async Task TimeSpace1CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-01");

        [TestMethod]
        public async Task TimeSpace2CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-02");

        [TestMethod]
        public async Task TimeSpace3CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-03");

        [TestMethod]
        public async Task TimeSpace4CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-04");

        [TestMethod]
        public async Task TimeSpace5CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-05");

        [TestMethod]
        public async Task TimeSpace6CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-06");

        [TestMethod]
        public async Task TimeSpace7CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-07");

        [TestMethod]
        public async Task TimeSpace8CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-08");

        [TestMethod]
        public async Task TimeSpace9CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-09");

        [TestMethod]
        public async Task TimeSpace10CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-10");

        [TestMethod]
        public async Task TimeSpace11CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-11");

        [TestMethod]
        public async Task TimeSpace12CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-12");

        [TestMethod]
        public async Task TimeSpace13CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-13");

        [TestMethod]
        public async Task TimeSpace14CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-14");

        [TestMethod]
        public async Task TimeSpace15CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-15");

        [TestMethod]
        public async Task TimeSpace16CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-16");

        [TestMethod]
        public async Task TimeSpace17CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-17");

        [TestMethod]
        public async Task TimeSpace18CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-18");

        [TestMethod]
        public async Task TimeSpace19CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-19");

        [TestMethod]
        public async Task TimeSpace20CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-20");

        [TestMethod]
        public async Task TimeSpace21CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-21");

        [TestMethod]
        public async Task TimeSpace22CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-22");

        [TestMethod]
        public async Task TimeSpace23CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-23");

        [TestMethod]
        public async Task TimeSpace24CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-24");

        [TestMethod]
        public async Task TimeSpace25CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-25");

        [TestMethod]
        public async Task TimeSpace26CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-26");

        [TestMethod]
        public async Task TimeSpace27CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-27");

        [TestMethod]
        public async Task TimeSpace28CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-28");

        [TestMethod]
        public async Task TimeSpace29CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-29");

        [TestMethod]
        public async Task TimeSpace30CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-30");

        [TestMethod]
        public async Task TimeSpace31CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-31");

        [TestMethod]
        public async Task TimeSpace32CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-32");

        [TestMethod]
        public async Task TimeSpace33CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-33");

        [TestMethod]
        public async Task TimeSpace34CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-34");

        [TestMethod]
        public async Task TimeSpace35CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-35");

        [TestMethod]
        public async Task TimeSpace36CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-36");

        [TestMethod]
        public async Task TimeSpace37CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-37");

        [TestMethod]
        public async Task TimeSpace38CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-38");

        // Time-space 39 has no test: a blind run through its 39 rooms outlasts even the loser-mode clock.

        [TestMethod]
        public async Task TimeSpace40CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-40");

        [TestMethod]
        public async Task TimeSpace41CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-41");

        [TestMethod]
        public async Task TimeSpace42CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-42");

        [TestMethod]
        public async Task TimeSpace43CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-43");

        [TestMethod]
        public async Task TimeSpace44CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-44");

        [TestMethod]
        public async Task TimeSpace45CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-45");

        [TestMethod]
        public async Task TimeSpace46CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-46");

        [TestMethod]
        public async Task TimeSpace47CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-47");

        [TestMethod]
        public async Task TimeSpace48CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-48");

        [TestMethod]
        public async Task TimeSpace50CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-50");

        [TestMethod]
        public async Task TimeSpace51CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-51");

        [TestMethod]
        public async Task TimeSpace52CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-52");

        [TestMethod]
        public async Task TimeSpace53CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-53");

        [TestMethod]
        public async Task TimeSpace54CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-54");

        [TestMethod]
        public async Task TimeSpace56CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-56");

        [TestMethod]
        public async Task TimeSpace57CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-57");

        [TestMethod]
        public async Task TimeSpace58CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-58");

        [TestMethod]
        public async Task TimeSpace59CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-59");

        [TestMethod]
        public async Task TimeSpace60CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-60");

        [TestMethod]
        public async Task TimeSpace61CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-61");

        [TestMethod]
        public async Task TimeSpace62CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-62");

        [TestMethod]
        public async Task TimeSpace63CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-63");

        [TestMethod]
        public async Task TimeSpace68CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-68");

        [TestMethod]
        public async Task TimeSpace69CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-69");

        [TestMethod]
        public async Task TimeSpace70CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-70");

        [TestMethod]
        public async Task TimeSpace71CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-71");

        [TestMethod]
        public async Task TimeSpace72CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-72");

        [TestMethod]
        public async Task TimeSpace73CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-73");

        [TestMethod]
        public async Task TimeSpace74CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-74");

        [TestMethod]
        public async Task TimeSpace75CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-75");

        [TestMethod]
        public async Task TimeSpace76CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-76");

        [TestMethod]
        public async Task TimeSpace77CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-77");

        [TestMethod]
        public async Task TimeSpace78CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-78");

        [TestMethod]
        public async Task TimeSpace80CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-80");

        [TestMethod]
        public async Task TimeSpace404CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-404");

        [TestMethod]
        public async Task TimeSpace405CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-405");

        [TestMethod]
        public async Task TimeSpace406CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-406");

        [TestMethod]
        public async Task TimeSpace407CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-407");

        [TestMethod]
        public async Task TimeSpace518CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-518");

        [TestMethod]
        public async Task TimeSpace519CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-519");

        [TestMethod]
        public async Task TimeSpace520CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-520");

        [TestMethod]
        public async Task TimeSpace521CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-521");

        [TestMethod]
        public async Task TimeSpace624CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-624");

        [TestMethod]
        public async Task TimeSpace625CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-625");

        [TestMethod]
        public async Task TimeSpace626CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-626");

        [TestMethod]
        public async Task TimeSpace628CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-628");

        [TestMethod]
        public async Task TimeSpace629CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-629");

        [TestMethod]
        public async Task TimeSpace630CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-630");

        [TestMethod]
        public async Task TimeSpace631CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-631");

        private static async Task PlayToMissionClearAsync(string script)
        {
            var stoneX = PlayedTimeSpaces.StoneX(script);
            var player = await Harness.AddPlayerAsync("Runner", PlayedTimeSpaces.Hall, stoneX, PlayedTimeSpaces.StoneY + 1,
                character =>
                {
                    character.Level = 99;
                    character.Hp = 999999;
                    character.Mp = 99999;
                }, AuthorityType.GameMaster);
            var loserMode = LoserModeRuns.Contains(script);
            var attempts = loserMode ? LoserModeFailures + 1 : 1;
            short slot = 0;
            foreach (var (vnum, amount) in PlayedTimeSpaces.Requirements(script))
            {
                await Harness.GiveAsync(player, vnum, (short)(amount * attempts), slot++);
            }

            await using (var context = Harness.Database.CreateContext())
            {
                foreach (var cleared in PlayedTimeSpaces.RequiredClears(script))
                {
                    context.Add(new CompletedTimeSpace { Id = Guid.NewGuid(), CharacterId = player.CharacterId, TimeSpaceId = cleared });
                }

                await context.SaveChangesAsync();
            }

            await using var runner = Harness.Client(player, channel: OwnClock);
            await runner.EnterWorldAsync(player.Slot);
            var wanted = Regex.Matches(PlayedTimeSpaces.Source(script), @"Item\((\d+)\)")
                .Select(m => short.Parse(m.Groups[1].Value)).ToHashSet();
            var play = new TimeSpacePlayer(runner, OwnClock);

            if (loserMode)
            {
                for (var failure = 0; failure < LoserModeFailures; failure++)
                {
                    await play.LetTimeOutAsync(stoneX, PlayedTimeSpaces.StoneY);
                }
            }

            var end = await play.PlayAsync(stoneX, PlayedTimeSpaces.StoneY, wanted, TimeSpan.FromMinutes(loserMode ? 10 : 5), loserMode);

            Assert.AreEqual(EndStateType.Success, (end as ScorePacket)?.EndState ?? (end as ScoreFailedPacket)?.EndState,
                $"{script} ended in {play.Describe()}");
        }
    }
}
