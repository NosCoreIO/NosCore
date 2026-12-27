//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Packets.ClientPackets.Chat;
using NosCore.Packets.ClientPackets.Npcs;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.CharacterSelectionScreen;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Login;
using NosCore.Packets.ServerPackets.MiniMap;
using NosCore.Packets.ServerPackets.Npcs;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.Shared.Enumerations;
using NosCore.Data.CommandPackets;
using NosCore.Tests.Shared;
using NosCore.Packets.ClientPackets.Battle;
using NosCore.Packets.ServerPackets.Battle;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    // Glacernon runs on a world of its own: the Act 4 channel. It is not in the channel list, a
    // character left in Glacernon is handed on to it, and the ship from town sails there.
    [TestClass]
    public class Act4Tests
    {
        private const int First = 0;
        private const int Second = 1;
        private const int Act4ChannelNumber = 51;
        private const long Fare = 50000;
        private const short CitadelX = 12;
        private const short CitadelY = 38;

        // Boarding opens 25 minutes before each sailing on the hour and half past.
        private static readonly TimeSpan BoardingOpensAfterTheHalfHour = TimeSpan.FromMinutes(5);
        private static readonly TimeSpan BoardingToSailing = TimeSpan.FromMinutes(25);

        private static readonly RequestNpcPacket TalkToTheShipmaster = new() { Type = VisualType.Npc, TargetId = WorldData.Shipmaster };

        private static readonly NrunPacket BoardTheShip = new()
        {
            Runner = NrunRunnerType.GoToShipGlacernon, Type = 0, VisualType = VisualType.Npc, VisualId = WorldData.Shipmaster
        };

        [TestMethod]
        public async Task ACharacterLeftInGlacernonIsHandedOnToTheAct4Channel()
        {
            var player = await InGlacernonAsync("Alice");
            await using var client = Harness.Client(player);

            await client.StartGameAsync(player.Slot);

            var handover = await client.ExpectAsync<MzPacket>();
            Assert.AreEqual(Harness.Stack.Act4Port, handover.Port);
            PacketAssert.AreEqual(new ItPacket { Mode = ItModeType.ToAct4 }, await client.ExpectAsync<ItPacket>());
            var arrival = await client.FollowAsync(handover);
            Assert.IsTrue(arrival.OfType<CMapPacket>().Any(map => map.Id == WorldData.AngelCitadel), "the character is in its citadel");
        }

        [TestMethod]
        public async Task AGameMasterCannotChangeToAnOrdinaryChannelFromGlacernon()
        {
            var player = await Harness.AddPlayerAsync("Alice", WorldData.AngelCitadel, CitadelX, CitadelY,
                c => c.Faction = FactionType.Angel, AuthorityType.GameMaster);
            await using var client = Harness.Client(player);
            await client.StartGameAsync(player.Slot);
            await client.FollowAsync(await client.ExpectAsync<MzPacket>());
            var asked = client.Mark();

            await client.SendAsync(new ChangeChannelPacket { ChannelNumber = 1 });

            await client.ExpectSinceAsync<InfoiPacket>(asked, p => p.Message == Game18NConstString.OnlyGlacernon1, "the refusal");
            await client.HandledAsync();
            Assert.IsFalse(client.Since<MzPacket>(asked).Any(), "the character stays in Glacernon");
        }

        [TestMethod]
        public async Task ACharacterThatLeftGlacernonDeadComesBackInItsCitadel()
        {
            var player = await Harness.AddPlayerAsync("Alice", WorldData.Battlefield, 30, 30, c =>
            {
                c.Faction = FactionType.Angel;
                c.Hp = 0;
            });
            await using var client = Harness.Client(player);

            await client.StartGameAsync(player.Slot);

            var handover = await client.ExpectAsync<MzPacket>();
            Assert.AreEqual(Harness.Stack.Act4Port, handover.Port, "the character goes back to Glacernon");
            var arrival = await client.FollowAsync(handover);
            var at = arrival.OfType<AtPacket>().Single();
            Assert.AreEqual(WorldData.AngelCitadel, at.MapId, "the character stands in its citadel");
            Assert.IsTrue(Math.Abs(at.PositionX - WorldData.CitadelReviveX) <= 5 && Math.Abs(at.PositionY - WorldData.CitadelReviveY) <= 5,
                "the character stands where its side revives");
            Assert.AreEqual(1, (await Harness.StoredAsync(player.CharacterId)).Hp, "the character is back on its feet, barely alive");
        }

        [TestMethod]
        public async Task SomeoneBackFromGlacernonReturnsToTheChannelTheyLeft()
        {
            await using var other = Harness.Client(await Harness.AddPlayerAsync("Bob"));
            var listed = (await other.LoginAsync()).Channels;
            var player = await Harness.AddPlayerAsync("Alice", configure: c => c.Faction = FactionType.Angel, authority: AuthorityType.GameMaster);
            await using var client = await Harness.EnterAsync(player, Second);
            await client.SendAsync(new TeleportPacket { TeleportArgument = WorldData.AngelCitadel.ToString(), MapX = CitadelX, MapY = CitadelY });
            var left = await client.ExpectAsync<MzPacket>();
            Assert.AreEqual(Harness.Stack.Act4Port, left.Port);
            await client.FollowAsync(left);

            var returning = client.Mark();
            await client.SendAsync(new TeleportPacket { TeleportArgument = WorldData.Town.ToString(), MapX = 80, MapY = 116 });

            var back = await client.ExpectSinceAsync<MzPacket>(returning);
            Assert.AreEqual(listed[Second].Port, back.Port);
            await client.FollowAsync(back);
        }

        [TestMethod]
        public async Task AHandOverIsOnlyPickedUpByTheClientHandedOver()
        {
            var player = await InGlacernonAsync("Alice");
            await using var client = Harness.Client(player);
            await using var other = Harness.Client(await Harness.AddPlayerAsync("Mallory"));
            await other.ConnectAsync();
            await client.StartGameAsync(player.Slot);
            var handover = await client.ExpectAsync<MzPacket>();

            var claimed = await other.ClaimAsync(handover, player.Account);

            await other.ExpectSinceAsync<InfoiPacket>(claimed, p => p.Message == Game18NConstString.PleaseLogAgain,
                "another session is turned away");
            Assert.IsTrue(await other.NoneSinceAsync<OkPacket>(claimed, null, TimeSpan.Zero));
            var arrival = await client.FollowAsync(handover);
            Assert.IsTrue(arrival.OfType<CMapPacket>().Any(map => map.Id == WorldData.AngelCitadel), "the character still arrives");
        }

        [TestMethod]
        public async Task AWhisperReachesAPlayerWhoHasJustMovedToGlacernon()
        {
            await using var bob = await Harness.EnterAsync("Bob", channel: First);
            var alicePlayer = await InGlacernonAsync("Alice");
            await using var alice = Harness.Client(alicePlayer, channel: First);
            await alice.StartGameAsync(alicePlayer.Slot);
            await alice.FollowAsync(await alice.ExpectAsync<MzPacket>());

            await bob.SendAsync(new WhisperPacket { Message = $"{alicePlayer.Name} safe travels" });

            var heard = await alice.ExpectAsync<SpeakPacket>(p => p.VisualId == bob.CharacterId);
            StringAssert.Contains(heard.Message, "safe travels");
        }

        [TestMethod]
        public async Task AWhisperFromGlacernonNamesTheAct4Channel()
        {
            var alicePlayer = await InGlacernonAsync("Alice");
            await using var alice = Harness.Client(alicePlayer);
            await alice.StartGameAsync(alicePlayer.Slot);
            await alice.FollowAsync(await alice.ExpectAsync<MzPacket>());
            var bobPlayer = await Harness.AddPlayerAsync("Bob");
            await using var bob = Harness.Client(bobPlayer, channel: First);
            await bob.EnterWorldAsync(bobPlayer.Slot);

            await alice.SendAsync(new WhisperPacket { Message = $"{bobPlayer.Name} greetings from the citadel" });

            var heard = await bob.ExpectAsync<SpeakPacket>(p => p.VisualId == alice.CharacterId);
            StringAssert.Contains(heard.Message, "greetings from the citadel");
            StringAssert.EndsWith(heard.Message, $": {Act4ChannelNumber}>");
        }

        [TestMethod]
        public async Task TheShipTakesAPassengerToGlacernonForTheFare()
        {
            var player = await Harness.AddPlayerAsync("Alice", x: WorldData.ShipmasterX - 1, y: WorldData.ShipmasterY,
                configure: c =>
                {
                    c.Faction = FactionType.Angel;
                    c.Gold = Fare + 10000;
                });
            await using var client = Harness.Client(player, channel: Second);
            await client.EnterWorldAsync(player.Slot);

            await WhenBoardingOpensAsync(() => BoardAsync(client));
            await Harness.Stack.AdvanceClockAsync(Second, BoardingToSailing);

            var sailed = await client.ExpectAsync<MzPacket>(timeout: TimeSpan.FromSeconds(20));
            Assert.AreEqual(Harness.Stack.Act4Port, sailed.Port);
            PacketAssert.AreEqual(new ItPacket { Mode = ItModeType.ShipToAct4 }, await client.ExpectAsync<ItPacket>());
            var arrival = await client.FollowAsync(sailed);
            Assert.IsTrue(arrival.OfType<CMapPacket>().Any(map => map.Id == WorldData.AngelCitadel), "the ship lands at the angels' citadel");
            Assert.AreEqual(10000, (await Harness.StoredAsync(player.CharacterId)).Gold, "the fare is taken as the ship sails");
        }

        [TestMethod]
        public async Task TheCaptainAboardLetsAPassengerOffTheShip()
        {
            var player = await Harness.AddPlayerAsync("Alice", x: WorldData.ShipmasterX - 1, y: WorldData.ShipmasterY,
                configure: c =>
                {
                    c.Faction = FactionType.Angel;
                    c.Gold = Fare;
                });
            await using var client = Harness.Client(player, channel: Second);
            await client.EnterWorldAsync(player.Slot);
            await WhenBoardingOpensAsync(() => BoardAsync(client));
            var captain = await client.ExpectAsync<InPacket>(p => p.VisualType == VisualType.Npc && p.VNum == $"{WorldData.CaptainVNum}");
            // Boarding lands on a random cell of the deck, which can be too far to talk from.
            var aboard = client.Received.OfType<AtPacket>().Last();
            await client.WalkAsync((short)((aboard.PositionX + captain.PositionX) / 2), (short)((aboard.PositionY + captain.PositionY) / 2));
            await client.SendAsync(new RequestNpcPacket { Type = VisualType.Npc, TargetId = captain.VisualId });
            await client.ExpectAsync<NpcReqPacket>(p => p.TargetId == captain.VisualId);
            var asked = client.Mark();

            await client.SendAsync(new NrunPacket
            {
                Runner = NrunRunnerType.CancelShipTravelGlacernon, Type = 0, VisualType = VisualType.Npc, VisualId = captain.VisualId
            });

            await client.ExpectSinceAsync<CMapPacket>(asked, p => p is { IsEntering: true, Id: WorldData.Town }, "the harbour again");
            Assert.AreEqual(Fare, (await Harness.StoredAsync(player.CharacterId)).Gold, "nothing is paid");
        }

        [TestMethod]
        public async Task TheShipmasterTurnsAwaySomeoneWithoutAFaction()
        {
            var player = await Harness.AddPlayerAsync("Nobody", x: WorldData.ShipmasterX - 1, y: WorldData.ShipmasterY,
                configure: c => c.Gold = Fare);
            await using var client = Harness.Client(player, channel: First);
            await client.EnterWorldAsync(player.Slot);
            await client.SendAsync(TalkToTheShipmaster);
            await client.ExpectAsync<NpcReqPacket>(p => p.TargetId == WorldData.Shipmaster);
            var asked = client.Mark();

            await client.SendAsync(BoardTheShip);

            PacketAssert.AreEqual(new MsgiPacket { Type = MessageType.Default, Message = Game18NConstString.FactionRequired },
                await client.ExpectSinceAsync<MsgiPacket>(asked, p => p.Message == Game18NConstString.FactionRequired, "the refusal"));
            Assert.IsTrue(await client.NoneSinceAsync<CMapPacket>(asked, p => p.Id == WorldData.ShipDeck, TimeSpan.FromSeconds(1)),
                "the character stays ashore");
        }

        [TestMethod]
        public async Task TheShipmasterTurnsAwaySomeoneShortOfTheFare()
        {
            var player = await Harness.AddPlayerAsync("Broke", x: WorldData.ShipmasterX - 1, y: WorldData.ShipmasterY,
                configure: c =>
                {
                    c.Faction = FactionType.Demon;
                    c.Gold = Fare - 1;
                });
            await using var client = Harness.Client(player, channel: Second);
            await client.EnterWorldAsync(player.Slot);
            var asked = 0;

            await WhenBoardingOpensAsync(async () =>
            {
                await client.SendAsync(TalkToTheShipmaster);
                await client.ExpectAsync<NpcReqPacket>(p => p.TargetId == WorldData.Shipmaster);
                asked = client.Mark();
                await client.SendAsync(BoardTheShip);
                return await client.WaitAsync<SayiPacket>(p => p.Message == Game18NConstString.NotEnoughGold, TimeSpan.FromSeconds(2)) != null;
            });

            Assert.IsTrue(await client.NoneSinceAsync<CMapPacket>(asked, p => p.Id == WorldData.ShipDeck, TimeSpan.FromSeconds(1)),
                "the character stays ashore");
        }

        private static Task<Player> InGlacernonAsync(string name) =>
            Harness.AddPlayerAsync(name, WorldData.AngelCitadel, CitadelX, CitadelY, c => c.Faction = FactionType.Angel);

        // Takes the second channel's clock to just after boarding next opens. The schedule starts
        // one event at a time and skips a start the clock has already passed, so the jump stops
        // short first and lets every event it carried past start, and a boarding window already
        // open close, before the last step.
        private static async Task BoardingOpensAsync()
        {
            var now = await Harness.Stack.AdvanceClockAsync(Second, TimeSpan.Zero);
            var local = TimeZoneInfo.ConvertTime(now, TimeZoneInfo.Local);
            var opens = new DateTimeOffset(local.Year, local.Month, local.Day, local.Hour, 0, 0, local.Offset) + BoardingOpensAfterTheHalfHour;
            while (opens <= local)
            {
                opens += TimeSpan.FromMinutes(30);
            }

            // The server ignores a jump backwards, so with boarding opening in under 30 s the first jump stays put.
            var firstJump = opens - local - TimeSpan.FromSeconds(30);
            var stopped = await Harness.Stack.AdvanceClockAsync(Second, firstJump > TimeSpan.Zero ? firstJump : TimeSpan.Zero);
            await Task.Delay(TimeSpan.FromSeconds(4));
            await Harness.Stack.AdvanceClockAsync(Second, opens - stopped + TimeSpan.FromSeconds(5));
        }

        // The schedule opens boarding on the channel's own timer, so the first request may still
        // find the ship away. The first boarding of a run also builds the deck, which can take a
        // busy server a few seconds, so each request waits for the deck or the refusal.
        private static async Task<bool> BoardAsync(TestClient client)
        {
            await client.SendAsync(TalkToTheShipmaster);
            await client.ExpectAsync<NpcReqPacket>(p => p.TargetId == WorldData.Shipmaster);
            await client.SendAsync(BoardTheShip);
            var answer = await client.WaitAsync<IPacket>(p => p is CMapPacket { Id: WorldData.ShipDeck }
                or MsgiPacket { Message: Game18NConstString.ShipHasNotReturnedYet }, TimeSpan.FromSeconds(30));
            Assert.IsNotNull(answer, "the shipmaster neither boards nor turns away the passenger");
            if (answer is not CMapPacket)
            {
                return false;
            }

            // The deck is shown before the passenger counts as aboard, and a clock jump in between closes the empty ship.
            await client.HandledAsync();
            return true;
        }

        // A schedule still busy with an earlier slot when the clock jumps skips the boarding slot,
        // so a slot that never opens is followed by the next one.
        private static async Task WhenBoardingOpensAsync(Func<Task<bool>> tryBoarding)
        {
            for (var slot = 0; slot < 3; slot++)
            {
                await BoardingOpensAsync();
                var waited = Stopwatch.StartNew();
                while (waited.Elapsed < TimeSpan.FromSeconds(10))
                {
                    if (await tryBoarding())
                    {
                        return;
                    }

                    // Asking without a pause sends enough packets to be disconnected for flooding.
                    await Task.Delay(100);
                }
            }

            Assert.Fail("Boarding did not open on the second channel.");
        }

        [TestMethod]
        public async Task AGuardianLeavesItsOwnSideAloneAndFightsTheOther()
        {
            var alicePlayer = await Harness.AddPlayerAsync("Alice", WorldData.AngelCitadel, 30, 22, c => c.Faction = FactionType.Angel);
            var bobPlayer = await Harness.AddPlayerAsync("Bob", WorldData.AngelCitadel, 30, 48, c => c.Faction = FactionType.Angel);
            await using var alice = Harness.Client(alicePlayer);
            await using var bob = Harness.Client(bobPlayer);
            await alice.StartGameAsync(alicePlayer.Slot);
            await alice.FollowAsync(await alice.ExpectAsync<MzPacket>());
            await bob.StartGameAsync(bobPlayer.Slot);
            await bob.FollowAsync(await bob.ExpectAsync<MzPacket>());

            for (var second = 0; second < 10; second++)
            {
                await Harness.Stack.AdvanceAct4ClockAsync(TimeSpan.FromSeconds(1));
                await Task.Delay(TimeSpan.FromMilliseconds(250));
            }

            await bob.ExpectSinceAsync<SuPacket>(0, p => p.VisualType == VisualType.Monster && p.VisualId == WorldData.DemonGuardian
                && p.TargetId == bob.CharacterId, "the demons' guardian hitting an angel");
            Assert.IsFalse(alice.Received.OfType<SuPacket>().Any(p => p.VisualType == VisualType.Monster && p.VisualId == WorldData.AngelGuardian),
                "the angels' guardian hits no one of its side");
        }

        [TestMethod]
        public async Task NothingCanBeCapturedInGlacernon()
        {
            var player = await Harness.AddPlayerAsync("Alice", WorldData.AngelCitadel, 43, 20, c =>
            {
                c.Faction = FactionType.Angel;
                c.Level = 20;
            });
            await Harness.TeachAsync(player, WorldData.CaptureSkill);
            await using var alice = Harness.Client(player);
            await alice.StartGameAsync(player.Slot);
            await alice.FollowAsync(await alice.ExpectAsync<MzPacket>());

            var cast = alice.Mark();
            await alice.SendAsync(new UseSkillPacket
            {
                CastId = WorldData.CaptureSkillCastId, TargetVisualType = VisualType.Monster, TargetId = WorldData.CitadelCritter
            });

            PacketAssert.AreEqual(new MsgiPacket { Type = MessageType.Default, Message = Game18NConstString.CanNotCaptureHere },
                await alice.ExpectSinceAsync<MsgiPacket>(cast, p => p.Message == Game18NConstString.CanNotCaptureHere, "the refusal"));
        }
    }
}
