//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Packets.ClientPackets.Mates;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Mates;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    [TestClass]
    public class MateControlTests
    {
        private static async Task<(TestClient Owner, InPacket Pet)> WithAPetAsync()
        {
            var player = await Harness.AddPlayerAsync("Alice");
            await Harness.GivePetAsync(player);
            var client = Harness.Client(player);
            try
            {
                await client.EnterWorldAsync(player.Slot);
                var transportId = (await client.ExpectSinceAsync<ScpPacket>(0, p => p.NpcMonsterVNum == WorldData.PetVNum, "her pet in the pet list"))
                    .TransportId;
                var pet = await client.ExpectSinceAsync<InPacket>(0, p => p.VisualType == VisualType.Npc && p.VisualId == transportId,
                    "her pet beside her");
                return (client, pet);
            }
            catch
            {
                await client.DisposeAsync();
                throw;
            }
        }

        private static PtctlPacket Order(InPacket pet, short x, short y) => new()
        {
            MapType = 1,
            Amount = 1,
            Mates = [new PtctlSubPacket { VisualId = pet.VisualId, PositionX = x, PositionY = y }],
            VisualId = pet.VisualId,
            Speed = 0,
        };

        [TestMethod]
        public async Task WhatAPetIsMadeToSayIsHeardOnTheMap()
        {
            var (owner, pet) = await WithAPetAsync();
            await using var alice = owner;
            await using var bob = await Harness.EnterAsync("Bob", x: 81);
            var said = bob.Mark();

            await alice.SendAsync(new SayPPacket { PetId = pet.VisualId, Message = "woof" });

            PacketAssert.AreEqual(new SayPacket { VisualType = VisualType.Npc, VisualId = pet.VisualId, Type = SayColorType.Default, Message = "woof" },
                await bob.ExpectSinceAsync<SayPacket>(said, p => p.VisualId == pet.VisualId));
        }

        [TestMethod]
        public async Task APetMovedOneStepIsSeenThereByOthers()
        {
            var (owner, pet) = await WithAPetAsync();
            await using var alice = owner;
            await using var bob = await Harness.EnterAsync("Bob", x: 81);
            var moved = bob.Mark();
            var (x, y) = ((short)(pet.PositionX + 1), pet.PositionY);

            await alice.SendAsync(Order(pet, x, y));

            var move = await bob.ExpectSinceAsync<MovePacket>(moved, p => p.VisualType == VisualType.Npc && p.VisualEntityId == pet.VisualId,
                "the pet's step");
            Assert.AreEqual((x, y), (move.MapX, move.MapY));
        }

        [TestMethod]
        public async Task APetCannotBeMovedFurtherThanAStep()
        {
            var (owner, pet) = await WithAPetAsync();
            await using var alice = owner;
            await using var bob = await Harness.EnterAsync("Bob", x: 81);
            var moved = bob.Mark();

            await alice.SendAsync(Order(pet, (short)(pet.PositionX + 20), pet.PositionY));

            Assert.IsTrue(await bob.NoneSinceAsync<MovePacket>(moved, p => p.VisualEntityId == pet.VisualId, TimeSpan.FromSeconds(1)),
                "the pet stays where it was");

            var stepped = bob.Mark();
            await alice.SendAsync(Order(pet, (short)(pet.PositionX + 1), pet.PositionY));
            var move = await bob.ExpectSinceAsync<MovePacket>(stepped, p => p.VisualType == VisualType.Npc && p.VisualEntityId == pet.VisualId,
                "a step from where it stood");
            Assert.AreEqual(((short)(pet.PositionX + 1), pet.PositionY), (move.MapX, move.MapY));
        }
    }
}
