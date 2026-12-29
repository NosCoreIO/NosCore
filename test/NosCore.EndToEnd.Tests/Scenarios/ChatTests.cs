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
using NodaTime;
using NosCore.Data.CommandPackets;
using NosCore.Data.Enumerations.Character;
using NosCore.Data.Enumerations.Interaction;
using NosCore.Database.Entities;
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Packets.ClientPackets.Chat;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.CharacterSelectionScreen;
using NosCore.Packets.ServerPackets.MiniMap;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    [TestClass]
    public class ChatTests
    {
        [TestMethod]
        public async Task AWhisperReachesThePlayerItNames()
        {
            var bobPlayer = await Harness.AddPlayerAsync("Bob", WorldData.Meadow, 20, 20);
            await using var bob = Harness.Client(bobPlayer);
            await bob.EnterWorldAsync(bobPlayer.Slot);
            await using var alice = await Harness.EnterAsync("Alice");

            await alice.SendAsync(new WhisperPacket { Message = $"{bobPlayer.Name} see you at the portal" });

            var heard = await bob.ExpectAsync<SpeakPacket>();
            Assert.AreEqual((VisualType.Player, alice.CharacterId), (heard.VisualType, heard.VisualId));
            StringAssert.Contains(heard.Message, "see you at the portal");
        }

        [TestMethod]
        public async Task AWhisperReachesSomeoneWhoHasJustArrived()
        {
            await using var alice = await Harness.EnterAsync("Alice");
            var bobPlayer = await Harness.AddPlayerAsync("Bob", WorldData.Meadow, 20, 20);
            await using var bob = Harness.Client(bobPlayer);

            // The first whisper makes the channel read who is online; Bob arrives after that.
            await alice.SendAsync(new WhisperPacket { Message = $"{bobPlayer.Name} are you there yet" });
            await alice.ExpectAsync<Infoi2Packet>();
            await bob.EnterWorldAsync(bobPlayer.Slot);
            await alice.SendAsync(new WhisperPacket { Message = $"{bobPlayer.Name} there you are" });

            var heard = await bob.ExpectAsync<SpeakPacket>();
            StringAssert.Contains(heard.Message, "there you are");
        }

        [TestMethod]
        public async Task WhispersArriveInTheOrderTheyWereWritten()
        {
            const int lines = 40;
            var bobPlayer = await Harness.AddPlayerAsync("Bob");
            await using var bob = await Harness.EnterAsync(bobPlayer);
            var writers = new List<TestClient>();
            try
            {
                for (var i = 0; i < 4; i++)
                {
                    writers.Add(await Harness.EnterAsync("Alice"));
                }

                var start = bob.Mark();
                await Task.WhenAll(writers.Select(async writer =>
                {
                    for (var line = 0; line < lines; line++)
                    {
                        await writer.SendAsync(new WhisperPacket { Message = $"{bobPlayer.Name} {line:00}" });
                    }

                    await writer.HandledAsync();
                }));

                foreach (var writer in writers)
                {
                    await bob.ExpectSinceAsync<SpeakPacket>(start, p => p.VisualId == writer.CharacterId && p.Message == $"{lines - 1:00}",
                        "the last whisper");
                    CollectionAssert.AreEqual(Enumerable.Range(0, lines).Select(line => $"{line:00}").ToList(),
                        bob.Since(start).OfType<SpeakPacket>().Where(p => p.VisualId == writer.CharacterId).Select(p => p.Message).ToList());
                }
            }
            finally
            {
                foreach (var writer in writers)
                {
                    await writer.DisposeAsync();
                }
            }
        }

        [TestMethod]
        public async Task AWhisperToSomeoneStillLoadingWaitsForTheirMap()
        {
            var bobPlayer = await Harness.AddPlayerAsync("Bob", WorldData.Meadow, 20, 20);
            await using var alice = await Harness.EnterAsync("Alice");
            await using var bob = await Harness.ComeBackLoadingAsync(bobPlayer);
            var loading = bob.Mark();
            await alice.SendAsync(new WhisperPacket { Message = $"{bobPlayer.Name} see you at the portal" });
            Assert.IsTrue(await bob.NoneSinceAsync<SpeakPacket>(loading, null, TimeSpan.FromSeconds(1)), "nothing is heard before the map");

            await bob.FinishLoadingAsync();
            await bob.ExpectSinceAsync<SpeakPacket>(loading, p => p.Message?.Contains("see you at the portal") == true, "the whisper");

            var heard = bob.Since(loading).ToList();
            Assert.IsLessThan(heard.FindIndex(p => p is SpeakPacket), heard.FindIndex(p => p is AtPacket), "the whisper follows the map");
        }

        [TestMethod]
        public async Task AShoutDoesNotReachTheCharacterScreen()
        {
            var master = await Harness.AddPlayerAsync("Gm", authority: AuthorityType.GameMaster);
            await using var gm = await Harness.EnterAsync(master);
            await using var alice = await Harness.EnterAsync("Alice");
            await using var bob = Harness.Client(await Harness.AddPlayerAsync("Bob"));
            await bob.ConnectAsync();
            var (hers, his) = (alice.Mark(), bob.Mark());

            await gm.SendAsync(new ShoutPacket { Message = "Good evening" });

            await alice.ExpectSinceAsync<Sayi2Packet>(hers, p => p.Game18NArguments.Contains("Good evening"), "the shout");
            Assert.IsTrue(await bob.NoneSinceAsync<IPacket>(his, null, TimeSpan.FromSeconds(1)), "nothing is said on the character screen");
        }

        [TestMethod]
        public async Task AWhisperToNobodyAppearsBeforeTheNotPlayingNotice()
        {
            await using var alice = await Harness.EnterAsync("Alice");

            await alice.SendAsync(new WhisperPacket { Message = "Nobody are you there" });

            await alice.ExpectAsync<SpeakPacket>(p => p.VisualId == alice.CharacterId && p.Message == "are you there", "her own whisper");
            await alice.ExpectAsync<Infoi2Packet>(p => p.Message == Game18NConstString.IsNotPlaying && p.Game18NArguments.Contains("Nobody"),
                "the not-playing notice");
        }

        [TestMethod]
        public async Task AMutedAccountsWordsReachNobody()
        {
            var player = await Harness.AddPlayerAsync("Alice", x: 80, y: 116);
            await MuteAsync(player.CharacterId, 30);

            await using var alice = Harness.Client(player);
            await alice.EnterWorldAsync(player.Slot);
            await using var bob = await Harness.EnterAsync("Bob", x: 82, y: 116);

            var said = bob.Mark();
            await alice.SendAsync(new ClientSayPacket { Message = "hello" });

            PacketAssert.AreEqual(new SayiPacket
            {
                VisualType = VisualType.Player,
                VisualId = alice.CharacterId,
                Type = SayColorType.BubbleOnly,
                Message = Game18NConstString.IAmUnderPenalty,
            }, await bob.ExpectAsync<SayiPacket>(p => p.Message == Game18NConstString.IAmUnderPenalty, "the penalty bubble"));
            PacketAssert.AreEqual(new SayiPacket
            {
                VisualType = VisualType.Player,
                VisualId = alice.CharacterId,
                Type = SayColorType.Red,
                Message = Game18NConstString.RemainingPunishment,
                ArgumentType = 4,
                Game18NArguments = { 30 },
            }, await alice.ExpectAsync<SayiPacket>(p => p.Message == Game18NConstString.RemainingPunishment, "the minutes left"));
            Assert.IsTrue(await bob.NoneSinceAsync<SayPacket>(said, null, TimeSpan.FromSeconds(1)),
                "the words themselves are sent to nobody");
        }

        [TestMethod]
        public async Task AMutedAccountsWhisperReachesNobody()
        {
            var player = await Harness.AddPlayerAsync("Alice", x: 80, y: 116);
            await MuteAsync(player.CharacterId, 30);
            var bobPlayer = await Harness.AddPlayerAsync("Bob", x: 82, y: 116);
            await using var bob = Harness.Client(bobPlayer);
            await bob.EnterWorldAsync(bobPlayer.Slot);
            await using var alice = Harness.Client(player);
            await alice.EnterWorldAsync(player.Slot);

            var whispered = bob.Mark();
            await alice.SendAsync(new WhisperPacket { Message = $"{bobPlayer.Name} hello" });

            PacketAssert.AreEqual(new SayiPacket
            {
                VisualType = VisualType.Player,
                VisualId = alice.CharacterId,
                Type = SayColorType.Red,
                Message = Game18NConstString.RemainingPunishment,
                ArgumentType = 4,
                Game18NArguments = { 30 },
            }, await alice.ExpectAsync<SayiPacket>(p => p.Message == Game18NConstString.RemainingPunishment, "the minutes left"));
            Assert.IsTrue(await bob.NoneSinceAsync<SpeakPacket>(whispered, null, TimeSpan.FromSeconds(1)),
                "the whisper is sent to nobody");
        }

        internal static async Task MuteAsync(long characterId, int minutes)
        {
            await using var context = Harness.Database.CreateContext();
            var account = await Harness.StoredAsync(characterId);
            var now = SystemClock.Instance.GetCurrentInstant();
            context.Add(new PenaltyLog
            {
                AccountId = account.AccountId, Penalty = PenaltyType.Muted, AdminName = "admin", Reason = "test",
                DateStart = now, DateEnd = now.Plus(Duration.FromMinutes(minutes))
            });
            await context.SaveChangesAsync();
        }

        [TestMethod]
        public async Task AGameMastersShoutReachesEveryPlayerAsAServerLine()
        {
            var master = await Harness.AddPlayerAsync("Gm");
            await using (var context = Harness.Database.CreateContext())
            {
                var account = await context.Set<Account>().SingleAsync(a => a.Name == master.Account);
                account.Authority = AuthorityType.GameMaster;
                await context.SaveChangesAsync();
            }

            await using var gm = Harness.Client(master);
            await gm.EnterWorldAsync(master.Slot);
            await using var alice = await Harness.EnterAsync("Alice");
            var mark = alice.Mark();

            await gm.SendAsync(new ShoutPacket { Message = "The arena opens in five minutes" });

            const string text = "The arena opens in five minutes";
            var line = await alice.ExpectSinceAsync<Sayi2Packet>(mark, p => p.Game18NArguments.Contains(text), "the shout line");
            PacketAssert.AreEqual(new Sayi2Packet
            {
                VisualType = VisualType.Player,
                VisualId = null,
                Type = SayColorType.Yellow,
                Message = Game18NConstString.Administrator,
                ArgumentType = 999,
                Game18NArguments = { text },
            }, line);
#pragma warning disable CS0618 // The shout's notice has no client text, so it goes out as msg.
            await alice.ExpectSinceAsync<MsgPacket>(mark, p => p is { Type: MessageType.Shout, Message: "(Administrator) " + text }, "the shout notice");
#pragma warning restore CS0618
        }

        [TestMethod]
        public async Task AWhisperIsShownToWhoSentIt()
        {
            var bobPlayer = await Harness.AddPlayerAsync("Bob", WorldData.Meadow, 22, 20);
            await using var bob = Harness.Client(bobPlayer);
            await bob.EnterWorldAsync(bobPlayer.Slot);
            var alicePlayer = await Harness.AddPlayerAsync("Alice", WorldData.Meadow, 20, 20);
            await using var alice = Harness.Client(alicePlayer);
            await alice.EnterWorldAsync(alicePlayer.Slot);
            var sent = alice.Mark();

            await alice.SendAsync(new WhisperPacket { Message = $"{bobPlayer.Name} meet me at the gate" });

            PacketAssert.AreEqual(new SpeakPacket
            {
                VisualType = VisualType.Player,
                VisualId = alice.CharacterId,
                SpeakType = SpeakType.Player,
                EntityName = alicePlayer.Name,
                Message = "meet me at the gate",
            }, await alice.ExpectSinceAsync<SpeakPacket>(sent, null, "her own whisper"));
            await bob.ExpectAsync<SpeakPacket>(p => p.VisualId == alice.CharacterId, "the whisper");
        }

        [TestMethod]
        public async Task AWhisperToSomeoneWhoRefusesWhispersSaysSoAndReachesNobody()
        {
            var bobPlayer = await Harness.AddPlayerAsync("Bob", WorldData.Meadow, 22, 22, c => c.WhisperBlocked = true);
            await using var bob = Harness.Client(bobPlayer);
            await bob.EnterWorldAsync(bobPlayer.Slot);
            await using var alice = await Harness.EnterAsync("Alice", WorldData.Meadow, 20, 22);
            var sent = alice.Mark();
            var heard = bob.Mark();

            await alice.SendAsync(new WhisperPacket { Message = $"{bobPlayer.Name} are you busy" });

            PacketAssert.AreEqual(new MsgiPacket { Type = MessageType.Default, Message = Game18NConstString.ThisPersonRefuseWhisper },
                await alice.ExpectSinceAsync<MsgiPacket>(sent, p => p.Message == Game18NConstString.ThisPersonRefuseWhisper, "the refusal"));
            Assert.IsTrue(await alice.NoneSinceAsync<SpeakPacket>(sent, p => p.VisualId == alice.CharacterId, TimeSpan.FromSeconds(1)),
                "she sees no copy of the refused whisper");
            Assert.IsTrue(await bob.NoneSinceAsync<SpeakPacket>(heard, p => p.VisualId == alice.CharacterId, TimeSpan.FromSeconds(1)),
                "he hears nothing");
        }

        [TestMethod]
        public async Task AWhisperIsCutAtSixtyCharacters()
        {
            var bobPlayer = await Harness.AddPlayerAsync("Bob", WorldData.Meadow, 22, 24);
            await using var bob = Harness.Client(bobPlayer);
            await bob.EnterWorldAsync(bobPlayer.Slot);
            await using var alice = await Harness.EnterAsync("Alice", WorldData.Meadow, 20, 24);
            var kept = new string('a', 59);

            await alice.SendAsync(new WhisperPacket { Message = $"{bobPlayer.Name} {kept} beyond" });

            var heard = await bob.ExpectAsync<SpeakPacket>(p => p.VisualId == alice.CharacterId, "the whisper");
            Assert.AreEqual(kept + " ", heard.Message);
        }

        [TestMethod]
        public async Task AGameMastersWhisperIsMarkedAsAGameMasters()
        {
            var bobPlayer = await Harness.AddPlayerAsync("Bob", WorldData.Meadow, 22, 26);
            await using var bob = Harness.Client(bobPlayer);
            await bob.EnterWorldAsync(bobPlayer.Slot);
            var master = await Harness.AddPlayerAsync("Gm", WorldData.Meadow, 20, 26, authority: AuthorityType.GameMaster);
            await using var gm = Harness.Client(master);
            await gm.EnterWorldAsync(master.Slot);

            await gm.SendAsync(new WhisperPacket { Message = $"{bobPlayer.Name} welcome aboard" });

            PacketAssert.AreEqual(new SpeakPacket
            {
                VisualType = VisualType.Player,
                VisualId = gm.CharacterId,
                SpeakType = SpeakType.GameMaster,
                EntityName = master.Name,
                Message = "welcome aboard",
            }, await bob.ExpectAsync<SpeakPacket>(p => p.VisualId == gm.CharacterId, "the whisper"));
        }

        [TestMethod]
        public async Task APlayersShoutReachesNobody()
        {
            await using var alice = await Harness.EnterAsync("Alice", x: 80, y: 118);
            await using var bob = await Harness.EnterAsync("Bob", x: 82, y: 118);
            var mark = bob.Mark();
            const string text = "Free gold at the fountain";

            await alice.SendAsync(new ShoutPacket { Message = text });

            Assert.IsTrue(await bob.NoneSinceAsync<Sayi2Packet>(mark, p => p.Game18NArguments.Contains(text), TimeSpan.FromSeconds(1)),
                "only a moderator can shout");
        }

        // The channel whose clock this scenario moves on, so that it reads the ranking stored for it.
        private const int RankedClock = 1;

        // The master builds the rankings once a day by its own clock.
        private static async Task RankFirstAsync(Player player)
        {
            var character = await Harness.StoredAsync(player.CharacterId);
            await using var context = Harness.Database.CreateContext();
            context.Add(new CharacterRanking
            {
                BuiltAt = SystemClock.Instance.GetCurrentInstant(),
                Places =
                {
                    new CharacterRankingPlace
                    {
                        ServerId = character.ServerId, RankingType = CharacterRankingType.Reputation, Place = 1,
                        CharacterId = character.CharacterId, Name = character.Name, Level = character.Level, Score = 1
                    }
                }
            });
            await context.SaveChangesAsync();
        }

        [TestMethod]
        public async Task AHerosLineReachesEveryoneButWhoTurnedHeroChatOff()
        {
            var hero = await Harness.AddPlayerAsync("Hero", x: 80, y: 120);
            await using var listener = await Harness.EnterAsync("Alice", x: 82, y: 120);
            await using var deaf = await Harness.EnterAsync("Bob", x: 84, y: 120, configure: c => c.HeroChatBlocked = true);
            await using var speaker = Harness.Client(hero, channel: RankedClock);
            await speaker.EnterWorldAsync(hero.Slot);
            var ranked = speaker.Mark();
            await RankFirstAsync(hero);
            await Harness.Stack.AdvanceClockAsync(RankedClock, TimeSpan.FromMinutes(1));
            await speaker.ExpectSinceAsync<FlinitPacket>(ranked, p => p.SubPackets?.Any(c => c?.CharacterId == hero.CharacterId) == true,
                "the new reputation ranking");
            var heard = listener.Mark();
            var unheard = deaf.Mark();

            await speaker.SendAsync(new HeroPacket { Message = "Follow me to the arena " });

#pragma warning disable CS0618 // A hero's line is the player's own text, which no client text carries.
            PacketAssert.AreEqual(new MsgPacket { Type = MessageType.Hero, Message = $"[{hero.Name}]:Follow me to the arena" },
                await listener.ExpectSinceAsync<MsgPacket>(heard, p => p.Type == MessageType.Hero && p.Message?.StartsWith($"[{hero.Name}]", StringComparison.Ordinal) == true,
                    "the hero line"));
            Assert.IsTrue(await deaf.NoneSinceAsync<MsgPacket>(unheard, p => p.Type == MessageType.Hero && p.Message?.StartsWith($"[{hero.Name}]", StringComparison.Ordinal) == true,
                TimeSpan.FromSeconds(1)), "hero chat is off for him");
#pragma warning restore CS0618
        }

        [TestMethod]
        public async Task AGameMasterIsNoHeroAndCannotUseHeroChat()
        {
            var master = await Harness.AddPlayerAsync("Gm", x: 80, y: 122, configure: c => c.Reput = long.MaxValue / 2,
                authority: AuthorityType.GameMaster);
            await using var listener = await Harness.EnterAsync("Alice", x: 82, y: 122);
            await using var gm = Harness.Client(master);
            await gm.EnterWorldAsync(master.Slot);
            var sent = gm.Mark();
            var heard = listener.Mark();

            await gm.SendAsync(new HeroPacket { Message = "Follow me" });

            PacketAssert.AreEqual(new SayiPacket
            {
                VisualType = VisualType.Player,
                VisualId = gm.CharacterId,
                Type = SayColorType.Red,
                Message = Game18NConstString.OnlyTheTopThreePlayers,
            }, await gm.ExpectSinceAsync<SayiPacket>(sent, p => p.Message == Game18NConstString.OnlyTheTopThreePlayers, "the refusal"));
#pragma warning disable CS0618
            Assert.IsTrue(await listener.NoneSinceAsync<MsgPacket>(heard, p => p.Type == MessageType.Hero && p.Message?.StartsWith($"[{master.Name}]", StringComparison.Ordinal) == true,
                TimeSpan.FromSeconds(1)), "nobody hears it");
#pragma warning restore CS0618
        }
    }
}
