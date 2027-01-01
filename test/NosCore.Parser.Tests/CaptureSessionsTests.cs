//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Npcs;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.Parser.Parsers;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.Parser.Tests
{
    [TestClass]
    public class CaptureSessionsTests
    {
        private static List<IPacket> Merge(params IPacket[] packets)
        {
            var list = packets.ToList();
            CaptureSessions.MergeRepeatedEntities(list);
            return list;
        }

        [TestMethod]
        public void AnNpcCapturedAgainUnderANewIdKeepsItsFirstId()
        {
            var copy = Captured.Npc(915, 1907, 90, 45);
            var effect = new EffectPacket { EffectType = VisualType.Npc, VisualEntityId = 1907, Id = 3010 };
            var shop = Captured.Shop(1907, 0, 0, "Shop");
            var request = Captured.Shopping(0, 1907);
            var stock = Captured.SkillShop(1907, 0, 220);
            var talk = Captured.Talk(NrunRunnerType.Teleport, 2, 1907);

            Merge(Captured.Arrival(1), Captured.Npc(915, 1903, 90, 45), Captured.Arrival(1), copy, effect, shop, request, stock, talk);

            Assert.AreEqual(1903, copy.VisualId);
            Assert.AreEqual(1903, effect.VisualEntityId);
            Assert.AreEqual(1903, shop.VisualId);
            Assert.AreEqual(1903, request.VisualId);
            Assert.AreEqual(1903, stock.VisualId);
            Assert.AreEqual(1903, talk.VisualId);
        }

        [TestMethod]
        public void AnNpcThatComesBackAnywhereIsOneNpcHoweverFarApartTwoSessionsMetIt()
        {
            var again = Captured.Npc(2674, 15683, 25, 181);
            var death = Captured.NpcDeath(15683);

            Merge(Captured.Arrival(1), Captured.Npc(2674, 17803, 114, 237), Captured.NpcDeath(17803), Captured.Npc(2674, 17803, 213, 235),
                Captured.NpcDeath(17803), Captured.Npc(2674, 17803, 82, 89), Captured.Arrival(1), again, death);

            Assert.AreEqual((17803L, 17803L), (again.VisualId, death.VisualId));
        }

        [TestMethod]
        public void PetsThatReviveFarApartAreNotTakenForNpcsThatComeBackAnywhere()
        {
            InPacket Pet(short x, short y)
            {
                var pet = Captured.Npc(317, 6864982, x, y);
                pet.InNonPlayerSubPacket.NotNull().Owner = 1;
                return pet;
            }

            Assert.AreEqual(0, RoamingNpcs.Find([Captured.Arrival(1), Pet(10, 10), Captured.NpcDeath(6864982), Pet(60, 60),
                Captured.NpcDeath(6864982), Pet(120, 10)]).Count);
        }

        [TestMethod]
        public void TwoVisitsToAMapAreNotTwoReturnsOfOneNpc()
        {
            Assert.AreEqual(0, RoamingNpcs.Find([Captured.Arrival(1), Captured.Npc(2660, 100, 10, 10), Captured.NpcDeath(100), Captured.Npc(2660, 100, 10, 10),
                Captured.Arrival(1), Captured.Npc(2660, 100, 100, 100), Captured.NpcDeath(100), Captured.Npc(2660, 100, 100, 100)]).Count);
        }

        [TestMethod]
        public void AnIdReusedByAnotherKindDoesNotMakeThatKindComeBackAnywhere()
        {
            var other = Captured.Npc(2660, 101, 25, 181);

            Merge(Captured.Arrival(1), Captured.Npc(2674, 100, 114, 237), Captured.NpcDeath(100), Captured.Npc(2674, 100, 213, 235),
                Captured.NpcDeath(100), Captured.Npc(2674, 100, 82, 89), Captured.Arrival(1), Captured.Npc(2660, 100, 50, 50), Captured.Arrival(1), other);

            Assert.AreEqual(101, other.VisualId);
        }

        [TestMethod]
        public void OrdinaryNpcsOfOneKindFarApartStayTwo()
        {
            var other = Captured.Npc(2660, 15683, 25, 181);

            Merge(Captured.Arrival(1), Captured.Npc(2660, 17803, 114, 237), Captured.Arrival(1), other);

            Assert.AreEqual(15683, other.VisualId);
        }

        [TestMethod]
        public void AWalkOfAnNpcCapturedAgainNamesItsFirstId()
        {
            var walk = Captured.NpcWalk(1907, 91, 45);

            Merge(Captured.Arrival(1), Captured.Npc(915, 1903, 90, 45), Captured.Arrival(1), Captured.Npc(915, 1907, 90, 45), walk);

            Assert.AreEqual(1903, walk.VisualEntityId);
        }

        [TestMethod]
        public void AnNpcTalkedToWithoutAnInLineIsTheOneOnTheMapWithTheDialogItOpened()
        {
            var talk = Captured.Talk(NrunRunnerType.Teleport, 0, 4321);

            Merge(Captured.Arrival(30), Captured.Npc(400, 1903, 48, 38, dialog: 77), Captured.Arrival(30), DialogOpened(4321, 77), talk);

            Assert.AreEqual(1903, talk.VisualId);
        }

        [TestMethod]
        public void ADialogOnAnotherMapOrSharedByTwoKindsOfNpcNamesNoNpc()
        {
            var elsewhere = Captured.Talk(NrunRunnerType.Teleport, 0, 4321);
            var shared = Captured.Talk(NrunRunnerType.Teleport, 0, 4322);

            Merge(Captured.Arrival(30), Captured.Npc(400, 1903, 48, 38, dialog: 77),
                Captured.Arrival(31), Captured.Npc(401, 1904, 10, 10, dialog: 78), Captured.Npc(402, 1905, 20, 20, dialog: 78),
                Captured.Arrival(20), DialogOpened(4321, 77), elsewhere,
                Captured.Arrival(31), DialogOpened(4322, 78), shared);

            Assert.AreEqual(-1, elsewhere.VisualId);
            Assert.AreEqual(-1, shared.VisualId);
        }

        [TestMethod]
        public void AnNpcOnAMapTheCaptureMislabelsIsFoundByItsIdAndTheDialogItOpened()
        {
            var stock = Captured.SkillShop(1903, 1, 260);

            Merge(Captured.Arrival(30), Captured.Npc(400, 1903, 48, 38, dialog: 77), Captured.Arrival(1), DialogOpened(1903, 77), stock);

            Assert.AreEqual(1903, stock.VisualId);
        }

        [TestMethod]
        public void AnIdAnotherSessionGaveToADifferentNpcGoesToTheOneWithTheDialogItOpened()
        {
            var stock = Captured.SkillShop(4321, 1, 260);
            var talk = Captured.Talk(NrunRunnerType.Teleport, 0, 4321);

            Merge(Captured.Arrival(30), Captured.Npc(400, 4321, 48, 38, dialog: 77), Captured.Npc(401, 4322, 10, 10, dialog: 78),
                Captured.Arrival(30), DialogOpened(4321, 78), stock, talk);

            Assert.AreEqual(4322, stock.VisualId);
            Assert.AreEqual(4322, talk.VisualId);
        }

        [TestMethod]
        public void AnNpcOpeningADialogNoOtherNpcOfItsMapHasStaysItself()
        {
            var talk = Captured.Talk(NrunRunnerType.Teleport, 0, 1903);

            Merge(Captured.Arrival(30), Captured.Npc(400, 1903, 48, 38, dialog: 77), DialogOpened(1903, 99), talk);

            Assert.AreEqual(1903, talk.VisualId);
        }

        [TestMethod]
        public void ADialogOpenedOnAnotherNpcNamesNoNpc()
        {
            var talk = Captured.Talk(NrunRunnerType.Teleport, 0, 4321);

            Merge(Captured.Arrival(30), Captured.Npc(400, 1903, 48, 38, dialog: 77), Captured.Arrival(30), DialogOpened(5000, 77), talk);

            Assert.AreEqual(-1, talk.VisualId);
        }

        private static NpcReqPacket DialogOpened(long npcId, long dialog) =>
            new() { Type = VisualType.Npc, TargetId = npcId, Data = dialog };

        [TestMethod]
        public void AnIdAnotherNpcAlreadyHoldsIsNotReused()
        {
            var first = Captured.Npc(915, 1903, 90, 45);
            var other = Captured.Npc(1082, 1903, 97, 10);
            var otherAgain = Captured.Npc(1082, 2001, 97, 10);
            var shop = Captured.Shop(1903, 0, 0, "Shop");

            Merge(Captured.Arrival(1), first, Captured.Arrival(2), other, Captured.Arrival(2), otherAgain, shop);

            Assert.AreEqual(1903, first.VisualId);
            Assert.AreEqual(2001, other.VisualId);
            Assert.AreEqual(2001, otherAgain.VisualId);
            Assert.AreEqual(2001, shop.VisualId);
        }

        [TestMethod]
        public void AStoneBarCapturedAgainUnderANewIdNamesTheStoneOfItsOwnMap()
        {
            var stone = new GuriMapTeleporterPacket { DestinationX = 12, DestinationY = 28, NpcId = 1907 };
            var bar = new DelayPacket { Delay = 5000, Type = DelayPacketType.Button, Packet = stone };

            Merge(Captured.Arrival(2), Captured.Npc(928, 1907, 77, 89),
                Captured.Arrival(1), Captured.Npc(856, 1903, 20, 8),
                Captured.Arrival(1), Captured.Npc(856, 1907, 20, 8), bar);

            Assert.AreEqual(1903, stone.NpcId);
        }

        [TestMethod]
        public void AStoneBarOfAStoneTheSessionNeverShowedNamesNoStone()
        {
            var stone = new GuriMapTeleporterPacket { DestinationX = 12, DestinationY = 28, NpcId = 4321 };
            var bar = new DelayPacket { Delay = 5000, Type = DelayPacketType.Button, Packet = stone };

            Merge(Captured.Arrival(1), Captured.Npc(856, 1903, 20, 8, dialog: 1), Captured.Npc(856, 1904, 60, 40, dialog: 1),
                Captured.Arrival(1), DialogOpened(4321, 1), bar);

            Assert.AreEqual(-1, stone.NpcId);
        }

        [TestMethod]
        public void AMonsterWalkingOntoAnotherOnesCellStaysItself()
        {
            var walked = Captured.Monster(24, 501, 10, 10);

            Merge(Captured.Arrival(1), Captured.Monster(24, 500, 10, 10), Captured.Monster(24, 501, 12, 12), walked);

            Assert.AreEqual(501, walked.VisualId);
        }

        [TestMethod]
        public void AShopCapturedBeforeItsNpcFollowsTheNpc()
        {
            var stock = Captured.SkillShop(1907, 1, 220, 221);

            Merge(Captured.Arrival(1), stock, Captured.Npc(915, 1903, 90, 45), Captured.Npc(915, 1907, 90, 45));

            Assert.AreEqual(1903, stock.VisualId);
        }

        [TestMethod]
        public void TheSameNpcOnAnotherCellKeepsItsId()
        {
            var next = Captured.Npc(915, 1904, 91, 45);

            Merge(Captured.Arrival(1), Captured.Npc(915, 1903, 90, 45), next);

            Assert.AreEqual(1904, next.VisualId);
        }

        [TestMethod]
        public void TheSameCellOnAnotherMapKeepsItsId()
        {
            var elsewhere = Captured.Npc(915, 1907, 90, 45);

            Merge(Captured.Arrival(1), Captured.Npc(915, 1903, 90, 45), Captured.Arrival(2), elsewhere);

            Assert.AreEqual(1907, elsewhere.VisualId);
        }

        [TestMethod]
        public void AMonsterIdIsNotTakenForAnNpcId()
        {
            var copy = Captured.Monster(24, 1950, 10, 10);
            var shop = Captured.Shop(1950, 0, 0, "Shop");

            Merge(Captured.Arrival(1), Captured.Monster(24, 1903, 10, 10), copy, shop);

            Assert.AreEqual(1903, copy.VisualId);
            Assert.AreNotEqual(1903, shop.VisualId);
        }

        [TestMethod]
        public void AnNpcWithAnotherIdLeavesTheContestedOneToTheNpcThatHasNoOther()
        {
            var first = Captured.Npc(915, 1903, 90, 45);
            var other = Captured.Npc(1082, 1903, 97, 10);

            Merge(Captured.Arrival(1), first, Captured.Npc(915, 1907, 90, 45), Captured.Arrival(2), other);

            Assert.AreEqual(1907, first.VisualId);
            Assert.AreEqual(1903, other.VisualId);
        }

        [TestMethod]
        public void AnNpcWhoseOnlyIdIsHeldGetsAFreeOne()
        {
            var first = Captured.Npc(915, 1, 90, 45);
            var other = Captured.Npc(1082, 1, 97, 10);
            var shop = Captured.Shop(1, 0, 0, "Shop");

            Merge(Captured.Arrival(1), first, Captured.Arrival(2), other, shop);

            Assert.AreEqual(1, first.VisualId);
            Assert.AreEqual(2, other.VisualId);
            Assert.AreEqual(2, shop.VisualId);
        }

        [TestMethod]
        public void AMonsterWhoseOnlyIdIsHeldNearAKeptOneOfItsKindIsThatMonster()
        {
            var again = Captured.Monster(24, 501, 13, 12);

            Merge(Captured.Arrival(1), Captured.Monster(24, 500, 10, 10), Captured.Arrival(2), Captured.Monster(30, 501, 50, 50),
                Captured.Arrival(1), again);

            Assert.AreEqual(500, again.VisualId);
        }

        [TestMethod]
        public void AnNpcMetAgainNearbyInAnotherSessionKeepsItsFirstId()
        {
            var again = Captured.Npc(2540, 1963, 81, 116);
            var talk = Captured.Talk(NrunRunnerType.Teleport, 2, 1963);

            Merge(Captured.Arrival(1), Captured.Npc(2540, 1857, 81, 117), Captured.Arrival(1), again, talk);

            Assert.AreEqual(1857, again.VisualId);
            Assert.AreEqual(1857, talk.VisualId);
        }

        [TestMethod]
        public void TwoNpcsOfAKindSeenTogetherAreBothKept()
        {
            var first = Captured.Npc(334, 1863, 30, 109);
            var other = Captured.Npc(334, 1864, 29, 114);

            Merge(Captured.Arrival(1), first, other, Captured.Arrival(1), Captured.Npc(334, 1974, 31, 116), Captured.Npc(334, 1975, 28, 112));

            Assert.AreEqual(1863, first.VisualId);
            Assert.AreEqual(1864, other.VisualId);
        }

        [TestMethod]
        public void EachNpcOfAKindMetAgainIsMatchedToOneKeptNpc()
        {
            var again = Captured.Npc(334, 1974, 31, 116);
            var second = Captured.Npc(334, 1975, 28, 112);

            Merge(Captured.Arrival(1), Captured.Npc(334, 1863, 30, 109), Captured.Npc(334, 1864, 29, 114),
                Captured.Arrival(1), again, second);

            CollectionAssert.AreEquivalent(new long[] { 1863, 1864 }, new[] { again.VisualId, second.VisualId });
        }

        [TestMethod]
        public void TwoMonstersOfAKindSeenTogetherAreBothKept()
        {
            var first = Captured.Monster(24, 500, 10, 10);
            var other = Captured.Monster(30, 501, 50, 50);
            var neighbour = Captured.Monster(24, 501, 13, 12);

            var merged = Merge(Captured.Arrival(1), first, Captured.Arrival(2), other, Captured.Arrival(1), Captured.Monster(24, 500, 10, 10), neighbour);

            CollectionAssert.Contains(merged, neighbour);
            Assert.AreEqual(1, neighbour.VisualId);
        }

        [TestMethod]
        public void AMonsterWhoseOnlyIdIsHeldFarFromItsKindGetsAFreeOne()
        {
            var other = Captured.Monster(25, 500, 30, 30);

            Merge(Captured.Arrival(1), Captured.Monster(24, 500, 10, 10), Captured.Arrival(2), other);

            Assert.AreEqual(1, other.VisualId);
        }

        [TestMethod]
        public void AShopBeforeItsNpcFollowsAnNpcOfItsOwnMap()
        {
            var shop = Captured.Shop(1903, 0, 0, "Shop");
            var npc = Captured.Npc(915, 1903, 90, 45);

            Merge(Captured.Arrival(2), Captured.Npc(1082, 1903, 97, 10), Captured.Npc(1082, 2001, 97, 10),
                Captured.Arrival(1), shop, npc);

            Assert.AreEqual(npc.VisualId, shop.VisualId);
        }

        [TestMethod]
        public void AShopOfAnNpcTheMapNeverShowsIsNotTiedToAnother()
        {
            var stock = Captured.SkillShop(1903, 0, 20, 24, 28);
            var talk = Captured.Talk(NrunRunnerType.OpenProduction, 17, 1903);

            Merge(Captured.Arrival(1), Captured.Npc(915, 1903, 90, 45), Captured.Arrival(2), stock, talk);

            Assert.AreEqual(-1, stock.VisualId);
            Assert.AreEqual(-1, talk.VisualId);
        }
    }
}
