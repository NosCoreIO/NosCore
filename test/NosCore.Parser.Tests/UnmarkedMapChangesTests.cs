//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Packets.ClientPackets.CharacterSelectionScreen;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.MiniMap;
using NosCore.Packets.ServerPackets.Portals;
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.Parser.Parsers;

namespace NosCore.Parser.Tests
{
    [TestClass]
    public class UnmarkedMapChangesTests
    {
        private static readonly Dictionary<short, (short Width, short Height)> Grids = new()
        {
            [1] = (160, 180),
            [145] = (130, 180),
            [146] = (67, 175),
        };

        private static List<IPacket> Drop(params IPacket[] packets)
        {
            var list = packets.ToList();
            UnmarkedMapChanges.Drop(list, Grids);
            return list;
        }

        [TestMethod]
        public void WhatFollowsSomethingShownOutsideTheGridIsLeftOutUpToTheNextArrival()
        {
            var townNpc = Captured.Npc(2540, 1857, 81, 117);
            var nextMap = Captured.Monster(24, 30, 20, 20);

            var kept = Drop(Captured.Arrival(1), townNpc, Captured.NpcWalk(8594, 172, 52), Captured.Monster(668, 8497, 142, 32),
                Captured.Monster(668, 8507, 183, 93), Captured.Arrival(2), nextMap);

            CollectionAssert.AreEqual(new IPacket[] { townNpc, nextMap }, kept.Where(p => p is not AtPacket).ToArray());
        }

        [TestMethod]
        public void ALoginWithoutItsArrivalShowsNothingOnTheMapBefore()
        {
            var talk = Captured.Talk(NrunRunnerType.Teleport, 1, 9034);

            var kept = Drop(Captured.Arrival(146), Captured.Npc(521, 8898, 41, 72), new GameStartPacket(),
                Captured.Portal(59, 2, 1, PortalType.MapPortal), Captured.Npc(1351, 9034, 48, 44), talk);

            Assert.AreEqual(1, kept.OfType<InPacket>().Count());
            Assert.IsFalse(kept.OfType<GpPacket>().Any());
            CollectionAssert.Contains(kept, talk);
        }

        [TestMethod]
        public void AMapWithoutAGridFileIsTakenAsItIs()
        {
            var npc = Captured.Npc(1, 5, 500, 500);

            CollectionAssert.Contains(Drop(Captured.Arrival(9999), npc), npc);
        }

        [TestMethod]
        public void TheGridSizeIsReadFromTheMapFile()
        {
            using var folder = new TempFolder();
            File.WriteAllBytes(Path.Combine(folder, "1"), [160, 0, 180, 0, 0, 0]);

            var grids = UnmarkedMapChanges.ReadGrids(folder);

            Assert.AreEqual(((short)160, (short)180), grids[1]);
        }
    }
}
