//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using NosCore.Database.Entities;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Data.Enumerations;
using NosCore.Packets.ClientPackets.Battle;
using NosCore.Packets.ClientPackets.Groups;
using NosCore.Packets.ClientPackets.Event;
using NosCore.Packets.ClientPackets.Mates;
using NosCore.Packets.ClientPackets.Npcs;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Groups;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.Mates;
using NosCore.Packets.ServerPackets.MiniMap;
using NosCore.Packets.ServerPackets.Npcs;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    [TestClass]
    public class ArenaTests
    {
        private const long Fee = 500;
        private const long FamilyFee = 1000;
        private const short Individual = 0;
        private const short Family = 1;
        private const byte FighterLevel = 60;

        // Entering the world counts as arriving through a portal, and the arena master sends nobody who
        // arrived in the last few seconds, so these scenarios move their channel's clock past that.
        internal const int OwnClock = 1;
        private static readonly TimeSpan JustArrived = TimeSpan.FromSeconds(5);
        private static readonly TimeSpan BetweenInvitations = TimeSpan.FromSeconds(6);

        private static readonly RequestNpcPacket TalkToTheArenaMaster = new() { Type = VisualType.Npc, TargetId = WorldData.ArenaMaster };

        private static NrunPacket GoToTheArena(short arena) => new()
        {
            Runner = NrunRunnerType.GoToArena, Type = arena, VisualType = VisualType.Npc, VisualId = WorldData.ArenaMaster
        };

        private static async Task<TestClient> ByTheArenaMasterAsync(string name, long gold)
        {
            var client = await Harness.EnterAsync(name, WorldData.Town, WorldData.ArenaMasterX, (short)(WorldData.ArenaMasterY + 1),
                c => c.Gold = gold, OwnClock);
            await Harness.Stack.AdvanceClockAsync(OwnClock, JustArrived);
            return client;
        }

        private static async Task<QnaiPacket> AskToGoAsync(TestClient client, short arena = Individual)
        {
            var talking = client.Mark();
            await client.SendAsync(TalkToTheArenaMaster);
            await client.ExpectSinceAsync<NpcReqPacket>(talking, p => p.TargetId == WorldData.ArenaMaster, "the arena master's dialog");
            var asking = client.Mark();
            await client.SendAsync(GoToTheArena(arena));
            return await client.ExpectSinceAsync<QnaiPacket>(asking, null, "the entry fee question");
        }

        // A character of its own, already through the arena master into the individual arena.
        internal static async Task<TestClient> InTheArenaAsync(string name, AuthorityType authority = AuthorityType.User,
            Action<Character>? configure = null, Func<Player, Task>? prepare = null)
        {
            var player = await Harness.AddPlayerAsync(name, WorldData.Town, WorldData.ArenaMasterX, (short)(WorldData.ArenaMasterY + 1),
                c =>
                {
                    c.Gold = Fee;
                    configure?.Invoke(c);
                }, authority);
            if (prepare != null)
            {
                await prepare(player);
            }

            var client = Harness.Client(player, channel: OwnClock);
            try
            {
                await client.EnterWorldAsync(player.Slot);
                await Harness.Stack.AdvanceClockAsync(OwnClock, JustArrived);
                var question = await AskToGoAsync(client);
                var answered = client.Mark();
                await client.SendAsync(question.YesPacket ?? throw new AssertFailedException("the question carries no answer"));
                await client.ExpectSinceAsync<CMapPacket>(answered, p => p.Id == WorldData.IndividualArena, "the arena");
                return client;
            }
            catch
            {
                await client.DisposeAsync();
                throw;
            }
        }

        // Puts the others into the leader's group, one invitation at a time; a player waits a few seconds
        // between two invitations.
        internal static async Task GroupAsync(TestClient leader, params TestClient[] others)
        {
            var size = 1;
            foreach (var other in others)
            {
                if (size++ > 1)
                {
                    await Harness.Stack.AdvanceClockAsync(OwnClock, BetweenInvitations);
                }

                var invited = other.Mark();
                await leader.SendAsync(new PjoinPacket { RequestType = GroupRequestType.Invited, CharacterId = other.CharacterId });
                await other.ExpectSinceAsync<Dlgi2Packet>(invited, p => p.YesPacket is PjoinPacket { RequestType: GroupRequestType.Accepted } yes
                    && yes.CharacterId == leader.CharacterId, "the group invitation");
                var joined = leader.Mark();
                await other.SendAsync(new PjoinPacket { RequestType = GroupRequestType.Accepted, CharacterId = leader.CharacterId });
                var groupSize = size;
                await leader.ExpectSinceAsync<PinitPacket>(joined, p => p.GroupSize == groupSize, $"the group of {groupSize}");
            }
        }

        // Talks to the registrar in the arena and picks one of its registrations.
        internal static async Task RegisterAsync(TestClient client, NrunRunnerType registration)
        {
            var talking = client.Mark();
            await client.SendAsync(new RequestNpcPacket { Type = VisualType.Npc, TargetId = WorldData.ArenaRegistrar });
            await client.ExpectSinceAsync<NpcReqPacket>(talking, p => p.TargetId == WorldData.ArenaRegistrar, "the registrar's dialog");
            await client.SendAsync(new NrunPacket
            {
                Runner = registration, Type = 0, VisualType = VisualType.Npc, VisualId = WorldData.ArenaRegistrar
            });
        }

        [TestMethod]
        public async Task TheArenaMasterAsksBeforeTakingTheFee()
        {
            await using var alice = await ByTheArenaMasterAsync("Alice", 10_000);
            var asking = alice.Mark();

            var question = await AskToGoAsync(alice);

            PacketAssert.AreEqual(new QnaiPacket
            {
                YesPacket = new ArenaPacket { Type = 0, Confirmed = true },
                Question = Game18NConstString.GoldRequiredToEnterQuestion,
                ArgumentType = 4,
                Game18NArguments = { Fee },
            }, question);
            Assert.IsTrue(await alice.NoneSinceAsync<GoldPacket>(asking, null, TimeSpan.FromSeconds(1)), "gold was taken before the answer");
            Assert.IsTrue(await alice.NoneSinceAsync<CMapPacket>(asking, null, TimeSpan.Zero), "the character left before the answer");
        }

        [TestMethod]
        public async Task SayingYesTakesTheFeeAndEntersTheArena()
        {
            const long gold = 10_000;
            await using var bob = await ByTheArenaMasterAsync("Bob", gold);
            var question = await AskToGoAsync(bob);
            var answered = bob.Mark();

            await bob.SendAsync(question.YesPacket ?? throw new AssertFailedException("the question carries no answer"));

            PacketAssert.AreEqual(new GoldPacket { Gold = gold - Fee },
                await bob.ExpectSinceAsync<GoldPacket>(answered, null, "the fee taken"));
            await bob.ExpectSinceAsync<CMapPacket>(answered, p => p.Id == WorldData.IndividualArena, "the arena");
            await bob.HandledAsync();
            await Harness.Stack.AdvanceClockAsync(OwnClock, TimeSpan.FromSeconds(3.5));
            PacketAssert.AreEqual(new SayiPacket
            {
                VisualType = VisualType.Player, VisualId = bob.CharacterId, Type = SayColorType.Yellow,
                Message = Game18NConstString.PvpAvailable
            }, await bob.ExpectSinceAsync<SayiPacket>(answered, p => p.Message == Game18NConstString.PvpAvailable, "the PvP notice"));
        }

        [TestMethod]
        public async Task TheFamilyArenaCostsTwiceTheFeeAndTakesTheCharacterThere()
        {
            const long gold = 10_000;
            await using var dave = await ByTheArenaMasterAsync("Dave", gold);

            var question = await AskToGoAsync(dave, Family);
            PacketAssert.AreEqual(new QnaiPacket
            {
                YesPacket = new ArenaPacket { Type = Family, Confirmed = true },
                Question = Game18NConstString.GoldRequiredToEnterQuestion,
                ArgumentType = 4,
                Game18NArguments = { FamilyFee },
            }, question);
            var answered = dave.Mark();
            await dave.SendAsync(question.YesPacket ?? throw new AssertFailedException("the question carries no answer"));

            PacketAssert.AreEqual(new GoldPacket { Gold = gold - FamilyFee },
                await dave.ExpectSinceAsync<GoldPacket>(answered, null, "the fee taken"));
            await dave.ExpectSinceAsync<CMapPacket>(answered, p => p.Id == WorldData.FamilyArena, "the family arena");
        }

        [TestMethod]
        public async Task SayingYesWithoutTheFeeIsRefusedAndKeepsTheCharacterInTown()
        {
            await using var carol = await ByTheArenaMasterAsync("Carol", Fee - 1);
            var question = await AskToGoAsync(carol);
            var answered = carol.Mark();

            await carol.SendAsync(question.YesPacket ?? throw new AssertFailedException("the question carries no answer"));

            await carol.ExpectSinceAsync<SayiPacket>(answered, p => p.VisualId == carol.CharacterId
                && p.Message == Game18NConstString.NotEnoughGoldForReward, "the refusal");
            Assert.IsTrue(await carol.NoneSinceAsync<CMapPacket>(answered, null, TimeSpan.FromSeconds(1)), "the character left town");
            Assert.IsTrue(await carol.NoneSinceAsync<GoldPacket>(answered, null, TimeSpan.Zero), "gold was taken");
        }

        [TestMethod]
        public async Task APetSentAtAnotherPlayerInTheArenaStrikesThem()
        {
            await using var erin = await InTheArenaAsync("Erin", prepare: p => Harness.GivePetAsync(p));
            await using var frank = await InTheArenaAsync("Frank");
            var pet = (await erin.ExpectSinceAsync<ScpPacket>(0, p => p.PetId == 0 && p.NpcMonsterVNum == WorldData.PetVNum, "her pet in the pet list"))
                .TransportId;
            var seen = await frank.ExpectSinceAsync<InPacket>(0, p => p.VisualType == VisualType.Npc && p.VisualId == pet, "the pet beside Erin");
            var at = await frank.ExpectSinceAsync<AtPacket>(0, p => p.MapId == WorldData.IndividualArena, "the cell the arena put Frank on");
            await WalkPetAsync(erin, pet, (seen.PositionX, seen.PositionY), (at.PositionX, at.PositionY));
            // Erin watches: a blow can land before Frank, who is still arriving, hears the map.
            var sent = erin.Mark();

            await erin.SendAsync(new SuCtlPacket
            {
                MapId = WorldData.IndividualArena, Amount = 1,
                Mates = [new SuCtlSubPacket { MateTransportId = pet, TargetType = VisualType.Player, TargetId = frank.CharacterId }]
            });

            await erin.ExpectSinceAsync<SuPacket>(sent, p => p.VisualType == VisualType.Npc && p.VisualId == pet
                && p.TargetVisualType == VisualType.Player && p.TargetId == frank.CharacterId, "the pet's blow");
        }

        // The arena puts everyone on a random cell, and a pet only strikes who is next to it.
        private static async Task WalkPetAsync(TestClient owner, long pet, (short X, short Y) from, (short X, short Y) to)
        {
            while (from != to)
            {
                from = ((short)(from.X + Math.Sign(to.X - from.X)), (short)(from.Y + Math.Sign(to.Y - from.Y)));
                await owner.SendAsync(new PtctlPacket
                {
                    MapType = 1, Amount = 1, VisualId = pet, Speed = 0,
                    Mates = [new PtctlSubPacket { VisualId = pet, PositionX = from.X, PositionY = from.Y }]
                });
            }
        }

        [TestMethod]
        public async Task ACardAgainstElementsTakesTheFairysShareOffABlowBetweenPlayers()
        {
            await using var erin = await InTheArenaAsync("Erin", configure: c => c.Level = FighterLevel, prepare: async p =>
            {
                await Harness.TeachAsync(p, WorldData.FireSkill);
                await Harness.GiveAsync(p, new WearableInstance
                {
                    ItemVNum = WorldData.Blade, Amount = 1, DamageMinimum = 400, DamageMaximum = 400, HitRate = 30000
                }, NoscorePocketType.Wear, (short)EquipmentType.MainWeapon);
                await Harness.GiveAsync(p, new WearableInstance
                {
                    ItemVNum = WorldData.Fairy, Amount = 1, ElementRate = WorldData.FairyMaxElementRate
                }, NoscorePocketType.Wear, (short)EquipmentType.Fairy);
            });
            await using var frank = await InTheArenaAsync("Frank", configure: c => (c.Level, c.Hp) = (FighterLevel, 99999),
                prepare: p => Harness.TeachAsync(p, WorldData.ElementWardSkill));

            var bare = await PlainBlowAsync(erin, frank);
            var warding = frank.Mark();
            await frank.SendAsync(new UseSkillPacket
            {
                CastId = WorldData.ElementWardSkillCastId, TargetVisualType = VisualType.Player, TargetId = frank.CharacterId
            });
            await frank.ExpectSinceAsync<BfPacket>(warding, p => p.VisualId == frank.CharacterId && p.Buff?.BuffId == WorldData.ElementWardCard,
                "the card on Frank");
            var warded = await PlainBlowAsync(erin, frank);

            Assert.IsTrue(warded < bare * 0.9, $"the fairy's share is gone: {bare} without the card, {warded} with it");
        }

        // The damage of a fire blow that is neither missed nor critical.
        private static async Task<int> PlainBlowAsync(TestClient attacker, TestClient target)
        {
            for (var tries = 0; tries < 10; tries++)
            {
                var cast = attacker.Mark();
                await attacker.SendAsync(new UseSkillPacket
                {
                    CastId = WorldData.FireSkillCastId, TargetVisualType = VisualType.Player, TargetId = target.CharacterId
                });
                var blow = await attacker.ExpectSinceAsync<SuPacket>(cast, p => p.VisualId == attacker.CharacterId
                    && p.TargetVisualType == VisualType.Player && p.TargetId == target.CharacterId, "the blow");
                await attacker.ExpectSinceAsync<SkillResetPacket>(cast, p => p.CastId == WorldData.FireSkillCastId, "the skill ready again");
                if (blow.HitMode == SuPacketHitMode.SuccessAttack)
                {
                    return (int)blow.Damage;
                }
            }

            throw new AssertFailedException("no plain blow in ten tries");
        }
    }
}
