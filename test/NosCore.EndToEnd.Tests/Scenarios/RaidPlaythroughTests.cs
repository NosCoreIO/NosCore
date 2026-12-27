//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Interaction;
using NosCore.Database.Entities;
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Packets.ClientPackets.Event;
using NosCore.Packets.ClientPackets.Inventory;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Event;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    [TestClass]
    public class RaidPlaythroughTests
    {
        private const int OwnClock = 1;
        // Above every raid's range, which only costs the win its box: the team outlasts the blows of whatever it fails to fell.
        private const byte TopLevel = 99;
        private const short LeaderDamage = 2000;

        [TestMethod]
        public async Task MotherCubyCanBePlayedToTheBoss() => await PlayToTheBossAsync("raid-mother-cuby");

        [TestMethod]
        public async Task GinsengCanBePlayedToTheBoss() => await PlayToTheBossAsync("raid-ginseng");

        [TestMethod]
        public async Task CastraCanBePlayedToTheBoss() => await PlayToTheBossAsync("raid-castra");

        [TestMethod]
        public async Task ChickenKingCanBePlayedToTheBoss() => await PlayToTheBossAsync("raid-chicken-king");

        [TestMethod]
        public async Task GlacerusCanBePlayedToTheBoss() => await PlayToTheBossAsync("raid-glacerus");

        [TestMethod]
        public async Task GrenigasCanBePlayedToTheBoss() => await PlayToTheBossAsync("raid-grenigas");

        [TestMethod]
        public async Task WitchLaurenaCanBePlayedToTheBoss() => await PlayToTheBossAsync("raid-witch-laurena");

        [TestMethod]
        public async Task ZenasCanBePlayedToTheBoss() => await PlayToTheBossAsync("raid-zenas");

        [TestMethod]
        public async Task EreniaCanBePlayedToTheBoss() => await PlayToTheBossAsync("raid-erenia");

        [TestMethod]
        public async Task LordDracoCanBePlayedToTheBoss() => await PlayToTheBossAsync("raid-draco", TheWinStillCountsAfterSigningInAgainAsync);

        [TestMethod]
        public async Task RobberGangCanBePlayedToTheBoss() => await PlayToTheBossAsync("raid-robber-gang");

        private static Func<MsgiPacket, bool> Told(Game18NConstString message) => p => p.Message == message;

        private static async Task OpenTeamAsync(TestClient leader)
        {
            var opened = leader.Mark();
            await leader.SendAsync(new UseItemPacket
            {
                VisualType = VisualType.Player, VisualId = leader.CharacterId, Type = PocketType.Main, Slot = 0, Mode = 0, Parameter = 0
            });
            await leader.ExpectSinceAsync(opened, Told(Game18NConstString.YouAreRaidLeader), "the leader told they lead the team");
        }

        private static async Task<int> JoinTeamAsync(TestClient leader, TestClient member)
        {
            var invited = member.Mark();
            await leader.SendAsync(new RdPacket { Type = RdPacketType.Join, CharacterId = member.CharacterId });
            var invitation = await member.ExpectSinceAsync<Qnai2Packet>(invited, p => p.Question == Game18NConstString.AskJoinToTeam,
                "the invitation");
            var joined = member.Mark();
            await member.SendAsync(invitation.YesPacket ?? throw new AssertFailedException("the invitation carries no answer"));
            await member.ExpectSinceAsync<Sayi2Packet>(joined, p => p.Message == Game18NConstString.JoinedToTeam, "the member told they joined");
            return joined;
        }

        // Joining a team is what tells a player the wins they have left.
        private static async Task TheWinStillCountsAfterSigningInAgainAsync(List<(Player Player, TestClient Client)> team)
        {
            var (first, second) = (team[0], team[1]);
            team.RemoveRange(0, 2);
            await first.Client.DisposeAsync();
            await second.Client.DisposeAsync();
            await using var leader = await Harness.ComeBackAsync(first.Player, OwnClock);
            await using var member = await Harness.ComeBackAsync(second.Player, OwnClock);
            await OpenTeamAsync(leader);

            var joined = await JoinTeamAsync(leader, member);

            var told = await member.ExpectSinceAsync<SayiPacket>(joined, p => p.Message == Game18NConstString.DailyEntriesLimitInfo, "the wins left");
            Assert.AreEqual((long)WorldData.DracoWinsPerDay - 1, told.Game18NArguments[1]);
        }

        private static async Task PlayToTheBossAsync(string script,
            Func<List<(Player Player, TestClient Client)>, Task>? afterwards = null)
        {
            ScriptedInstance gate;
            await using (var context = Harness.Database.CreateContext())
            {
                gate = await context.Set<ScriptedInstance>().AsNoTracking()
                    .FirstAsync(s => s.Type == ScriptedInstanceType.Raid && s.Script == script);
            }

            var team = new List<(Player Player, TestClient Client)>();
            try
            {
                for (var i = 0; i < PlayedRaids.TeamSize(script); i++)
                {
                    var player = await Harness.AddPlayerAsync(i == 0 ? "Raider" : "Mate", gate.MapId, (short)(gate.PositionX + i % 3 - 1),
                        (short)(gate.PositionY + 1 + i / 3), character =>
                        {
                            character.Level = TopLevel;
                            character.Hp = 999999;
                            character.Mp = 99999;
                        }, i == 0 ? AuthorityType.GameMaster : AuthorityType.User);
                    if (i == 0)
                    {
                        await Harness.GiveAsync(player, PlayedRaids.Seal(script), 2, pocket: NoscorePocketType.Main);
                        // One player clears what a whole team would, within the raid's own clock.
                        await Harness.GiveAsync(player, new WearableInstance
                        {
                            ItemVNum = WorldData.Blade, Amount = 1, DamageMinimum = LeaderDamage, DamageMaximum = LeaderDamage
                        }, NoscorePocketType.Wear, (short)EquipmentType.MainWeapon);
                    }

                    if (PlayedRaids.WornAmulet(script) is { } amulet)
                    {
                        await Harness.GiveAsync(player, new WearableInstance { ItemVNum = amulet, Amount = 1 },
                            NoscorePocketType.Wear, (short)EquipmentType.Amulet);
                    }

                    var client = Harness.Client(player, channel: OwnClock);
                    team.Add((player, client));
                    await client.EnterWorldAsync(player.Slot);
                }

                var leader = team[0].Client;
                await OpenTeamAsync(leader);
                foreach (var (_, member) in team.Skip(1))
                {
                    await JoinTeamAsync(leader, member);
                }

                var play = new TimeSpacePlayer(leader, OwnClock, raid: true, boss: PlayedRaids.Boss(script));
                var end = await play.PlayAsync(new MkRaidPacket(), new HashSet<short>(), TimeSpan.FromMinutes(10));

                Assert.AreEqual(RaidBannerType.BossDefeated, (end as RaidbfPacket)?.Type, $"{script} ended in {play.Describe()}");
                foreach (var (_, raider) in team)
                {
                    await raider.ExpectSinceAsync<FdPacket>(0, fame => fame.Reput > 0, "the reputation the raid pays");
                }

                if (afterwards != null)
                {
                    await afterwards(team);
                }
            }
            finally
            {
                foreach (var (_, raider) in team)
                {
                    await raider.DisposeAsync();
                }
            }
        }
    }
}
