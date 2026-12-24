//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Tests.Shared;
using System;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Ecs
{
    [TestClass]
    public class DepartedPlayerTests
    {
        [TestMethod]
        public async Task WhoAPlayerWasStaysReadableAfterTheyLeft()
        {
            var world = await TestWorld.CreateAsync();
            var session = await world.CreateSessionAsync();
            var player = session.Character;
            var (characterId, name) = (player.CharacterId, player.Name);

            await session.ClearPlayerEntityAsync();

            Assert.IsTrue(player.HasLeft);
            Assert.AreEqual(characterId, player.CharacterId);
            Assert.AreEqual(characterId, player.VisualId);
            Assert.AreEqual(name, player.Name);
        }

        [TestMethod]
        public async Task WhatAPlayerOwnedIsRefusedAfterTheyLeft()
        {
            var world = await TestWorld.CreateAsync();
            var session = await world.CreateSessionAsync();
            var player = session.Character;

            await session.ClearPlayerEntityAsync();

            Assert.ThrowsExactly<InvalidOperationException>(() => _ = player.Gold);
        }
    }
}
