//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Packets.ClientPackets.Mates;
using NosCore.Packets.ClientPackets.Npcs;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Packets.ServerPackets.Mates;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    [TestClass]
    public class MateTeamTests
    {
        private const short JoinTeam = 2;
        private const short Summon = 7;
        private const short Summoned = 9;
        private const short SummonBar = 3000;
        private const short SecondPetVNum = WorldData.PetVNum;

        private static async Task<TestClient> EnterAsync(Player player)
        {
            var client = Harness.Client(player);
            try
            {
                await client.EnterWorldAsync(player.Slot);
            }
            catch
            {
                await client.DisposeAsync();
                throw;
            }

            return client;
        }

        private static async Task<ScpPacket> PetInSlotAsync(TestClient owner, byte slot) =>
            await owner.ExpectSinceAsync<ScpPacket>(0, p => p.PetId == slot, $"the pet in slot {slot}");

        private static Task ManageAsync(TestClient owner, short step, long pet) =>
            owner.SendAsync(new NrunPacket { Runner = NrunRunnerType.PetManagement, Type = step, VisualType = VisualType.Monster, VisualId = pet });

        private static Func<MsgiPacket, bool> Told(Game18NConstString message) => p => p.Message == message;

        private static Func<InPacket, bool> Appearing(long pet) => p => p.VisualType == VisualType.Npc && p.VisualId == pet;

        private static Func<OutPacket, bool> Leaving(long pet) => p => p.VisualType == VisualType.Npc && p.VisualId == pet;

        [TestMethod]
        public async Task APetLeftAtHomeIsSummonedToItsOwnersSideAfterTheBar()
        {
            var player = await Harness.AddPlayerAsync("Alice", WorldData.Meadow, 59, 59);
            await Harness.GivePetAsync(player, inTeam: false);
            await using var alice = await EnterAsync(player);
            var pet = (await PetInSlotAsync(alice, 0)).TransportId;
            Assert.IsFalse(alice.Received.OfType<InPacket>().Any(Appearing(pet)), "a pet left at home does not come into the world");
            var summoning = alice.Mark();

            await ManageAsync(alice, Summon, pet);
            await alice.ExpectSinceAsync<DelayPacket>(summoning, p => p.Delay == SummonBar, "the summoning bar");
            await Task.Delay(SummonBar + 200);
            await ManageAsync(alice, Summoned, pet);

            await alice.ExpectSinceAsync(summoning, Appearing(pet), "the pet at her side");
            PacketAssert.AreEqual(new MsgiPacket { Type = MessageType.Default, Message = Game18NConstString.MateSummoned },
                await alice.ExpectSinceAsync(summoning, Told(Game18NConstString.MateSummoned), "the summoning message"));
        }

        [TestMethod]
        public async Task ASummonCutShortOfItsBarBringsNoPet()
        {
            var player = await Harness.AddPlayerAsync("Alice", WorldData.Meadow, 59, 59);
            await Harness.GivePetAsync(player, inTeam: false);
            await using var alice = await EnterAsync(player);
            var pet = (await PetInSlotAsync(alice, 0)).TransportId;
            var summoning = alice.Mark();

            await ManageAsync(alice, Summon, pet);
            await alice.ExpectSinceAsync<DelayPacket>(summoning, p => p.Delay == SummonBar, "the summoning bar");
            await ManageAsync(alice, Summoned, pet);

            Assert.IsTrue(await alice.NoneSinceAsync(summoning, Appearing(pet), TimeSpan.FromSeconds(1)), "no pet before the bar is full");
        }

        [TestMethod]
        public async Task ASecondPetIsNotSummonedWhileOneAlreadyFollows()
        {
            var player = await Harness.AddPlayerAsync("Alice", WorldData.Meadow, 59, 59);
            await Harness.GivePetAsync(player);
            await Harness.GivePetAsync(player, SecondPetVNum, inTeam: false);
            await using var alice = await EnterAsync(player);
            var second = (await PetInSlotAsync(alice, 1)).TransportId;
            var summoning = alice.Mark();

            await ManageAsync(alice, Summon, second);

            PacketAssert.AreEqual(new MsgiPacket { Type = MessageType.Default, Message = Game18NConstString.PetAlreadyAccompanying },
                await alice.ExpectSinceAsync(summoning, Told(Game18NConstString.PetAlreadyAccompanying), "the refusal"));
            Assert.IsTrue(await alice.NoneSinceAsync<DelayPacket>(summoning, null, TimeSpan.FromSeconds(1)), "no summoning bar");
        }

        [TestMethod]
        public async Task APetAboveItsOwnersLevelIsNotSummoned()
        {
            var player = await Harness.AddPlayerAsync("Alice", WorldData.Meadow, 59, 59);
            await Harness.GivePetAsync(player, inTeam: false, level: 90);
            await using var alice = await EnterAsync(player);
            var pet = (await PetInSlotAsync(alice, 0)).TransportId;
            var summoning = alice.Mark();

            await ManageAsync(alice, Summon, pet);

            PacketAssert.AreEqual(new MsgiPacket { Type = MessageType.Default, Message = Game18NConstString.CantSetNosmateWithHigherLevel },
                await alice.ExpectSinceAsync(summoning, Told(Game18NConstString.CantSetNosmateWithHigherLevel), "the refusal"));
            Assert.IsTrue(await alice.NoneSinceAsync<DelayPacket>(summoning, null, TimeSpan.FromSeconds(1)), "no summoning bar");
        }

        [TestMethod]
        public async Task APetJoiningTheTeamTakesThePlaceOfTheOneFollowing()
        {
            var player = await Harness.AddPlayerAsync("Alice", WorldData.Meadow, 59, 59);
            await Harness.GivePetAsync(player);
            await Harness.GivePetAsync(player, SecondPetVNum, inTeam: false);
            await using var alice = await EnterAsync(player);
            var first = (await PetInSlotAsync(alice, 0)).TransportId;
            var second = (await PetInSlotAsync(alice, 1)).TransportId;
            await alice.ExpectSinceAsync(0, Appearing(first), "the first pet at her side");
            var swapped = alice.Mark();

            await ManageAsync(alice, JoinTeam, second);

            await alice.ExpectSinceAsync(swapped, Leaving(first), "the first pet staying behind");
            await alice.ExpectSinceAsync(swapped, Appearing(second), "the second pet following her");
        }

        [TestMethod]
        public async Task APetWithNoLoyaltyLeftDoesNotAttack()
        {
            var player = await Harness.AddPlayerAsync("Alice", WorldData.Meadow, 59, 59);
            await Harness.GivePetAsync(player, loyalty: 0);
            await using var alice = await EnterAsync(player);
            var pet = (await PetInSlotAsync(alice, 0)).TransportId;
            var sent = alice.Mark();

            await alice.SendAsync(Attack(pet, WorldData.SturdyMonster));

            Assert.IsTrue(await alice.NoneSinceAsync<SuPacket>(sent, p => p.VisualType == VisualType.Npc && p.VisualId == pet,
                TimeSpan.FromSeconds(2)), "the pet ignores the order");
        }

        private static SuCtlPacket Attack(long pet, int monster) => new()
        {
            MapId = WorldData.Meadow, Amount = 1,
            Mates = [new SuCtlSubPacket { MateTransportId = pet, TargetType = VisualType.Monster, TargetId = monster }]
        };
    }
}
