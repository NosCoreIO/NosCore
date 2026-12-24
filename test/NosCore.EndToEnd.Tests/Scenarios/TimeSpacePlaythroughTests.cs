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
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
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
        public async Task TimeSpace37CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-37");

        [TestMethod]
        public async Task TimeSpace48CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-48");

        [TestMethod]
        public async Task TimeSpace50CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-50");

        [TestMethod]
        public async Task TimeSpace51CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-51");

        [TestMethod]
        public async Task TimeSpace59CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-59");

        [TestMethod]
        public async Task TimeSpace61CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-61");

        [TestMethod]
        public async Task TimeSpace80CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-80");

        [TestMethod]
        public async Task TimeSpace81CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-81");

        [TestMethod]
        public async Task TimeSpace629CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-629");

        [TestMethod]
        public async Task TimeSpace630CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-630");

        [TestMethod]
        public async Task TimeSpace631CanBePlayedToMissionClear() => await PlayToMissionClearAsync("timespace-631");

        internal static async Task PlayToMissionClearAsync(string script)
        {
            var stoneX = PlayedTimeSpaces.StoneX(script);
            var player = await Harness.AddPlayerAsync("Runner", PlayedTimeSpaces.Hall, stoneX, PlayedTimeSpaces.StoneY + 1,
                character =>
                {
                    character.Level = 99;
                    character.Hp = 999999;
                    character.Mp = 99999;
                }, AuthorityType.GameMaster);
            // A monster given a level by its script has that level's HP and defence.
            await Harness.GiveAsync(player, new WearableInstance
            {
                ItemVNum = WorldData.Blade, Amount = 1, DamageMinimum = 30000, DamageMaximum = 30000, HitRate = 30000
            }, NoscorePocketType.Wear, (short)EquipmentType.MainWeapon);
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
