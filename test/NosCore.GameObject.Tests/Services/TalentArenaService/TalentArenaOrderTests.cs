//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.TalentArenaService;
using NosCore.Instances.Abstractions;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Map;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.TalentArenaService
{
    [TestClass]
    public class TalentArenaOrderTests
    {
        private const ushort TileOne = 4433;
        private const ushort TileTwo = 4434;
        private const ushort Taken = 4436;

        private static readonly Spot Anywhere = new(0, 0);
        private static readonly BoutSide Zenas = new(Anywhere, Anywhere, Anywhere, [new Spot(3, 1), new Spot(3, 3), new Spot(3, 5)]);
        private static readonly BoutSide Erenia = new(Anywhere, Anywhere, Anywhere, [new Spot(8, 5), new Spot(8, 3), new Spot(8, 1)]);

        private readonly List<TalentArenaFighter> _fighters = Enumerable.Range(0, 6)
            .Select(i => new TalentArenaFighter(new TalentArenaSeat(i, Guid.Empty, 0, 0), i < 3 ? ArenaTeamType.Zenas : ArenaTeamType.Erenia)).ToList();
        private readonly Dictionary<TalentArenaFighter, (short X, short Y)> _standing = [];
        private TalentArenaOrder _order;

        [TestInitialize]
        public void Setup() => _order = new TalentArenaOrder(_fighters, team => team == ArenaTeamType.Zenas ? Zenas : Erenia);

        private IReadOnlyList<GroundEffectPacket> Moves(int fighter, short x, short y)
        {
            _standing[_fighters[fighter]] = (x, y);
            return _order.Update(f => _standing.TryGetValue(f, out var at) ? at : null);
        }

        private static GroundEffectPacket Tile(ushort effect, ushort x, ushort y, bool isRemoval = false) => new()
        {
            Effect = effect, XYCoordinates = $"{x}{y:00}", MapX = x, MapY = y, IsRemoval = isRemoval
        };

        [TestMethod]
        public void StandingOnATileTakesItsPlace()
        {
            var changed = Moves(2, 3, 1);

            Assert.AreEqual((byte?)0, _fighters[2].Order);
            PacketAssert.AreEqual(Tile(Taken, 3, 1), changed.Single());
        }

        [TestMethod]
        public void SteppingOffGivesThePlaceUp()
        {
            Moves(2, 3, 1);

            var changed = Moves(2, 4, 1);

            Assert.IsNull(_fighters[2].Order);
            PacketAssert.AreEqual(Tile(TileOne, 3, 1), changed.Single());
        }

        [TestMethod]
        public void GoingFromOneTileToAnotherFreesTheFirst()
        {
            Moves(0, 3, 3);

            var changed = Moves(0, 3, 1);

            Assert.AreEqual((byte?)0, _fighters[0].Order);
            Assert.HasCount(2, changed);
            PacketAssert.AreEqual(Tile(Taken, 3, 1), changed[0]);
            PacketAssert.AreEqual(Tile(TileTwo, 3, 3), changed[1]);
        }

        [TestMethod]
        public void ATakenTileStaysWithTheOneWhoCameFirst()
        {
            Moves(1, 3, 1);

            var changed = Moves(0, 3, 1);

            Assert.IsEmpty(changed);
            Assert.AreEqual((byte?)0, _fighters[1].Order);
            Assert.IsNull(_fighters[0].Order);
        }

        [TestMethod]
        public void TheNextOneOnATileTakesItWhenItsHolderSteppedOff()
        {
            Moves(1, 3, 1);
            Moves(0, 3, 1);

            var changed = Moves(1, 4, 4);

            Assert.AreEqual((byte?)0, _fighters[0].Order);
            Assert.IsNull(_fighters[1].Order);
            PacketAssert.AreEqual(Tile(Taken, 3, 1), changed.Single());
        }

        [TestMethod]
        public void TheOpponentsTilesGiveNoPlace()
        {
            Assert.IsEmpty(Moves(0, 8, 5));
            Assert.IsNull(_fighters[0].Order);
        }

        [TestMethod]
        public void ThoseWithoutAPlaceAreDrawnTheFreeOnes()
        {
            Moves(2, 3, 1);
            Moves(4, 8, 1);

            _order.Settle(new RandomProvider());

            Assert.AreEqual((byte?)0, _fighters[2].Order);
            Assert.AreEqual((byte?)2, _fighters[4].Order);
            foreach (var team in _fighters.GroupBy(f => f.Team))
            {
                CollectionAssert.AreEquivalent(new byte?[] { 0, 1, 2 }, team.Select(f => f.Order).ToArray());
            }
        }

        [TestMethod]
        public void SettlingTakesTheTilesOffTheFloor()
        {
            Moves(0, 3, 1);

            var removed = _order.Settle(new RandomProvider());

            Assert.HasCount(6, removed);
            PacketAssert.AreEqual(Tile(Taken, 3, 1, isRemoval: true), removed[0]);
            PacketAssert.AreEqual(Tile(TileTwo, 3, 3, isRemoval: true), removed[1]);
            Assert.IsEmpty(_order.Tiles());
        }
    }
}
