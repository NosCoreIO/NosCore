//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Database.Entities;
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Packets.ClientPackets.Battle;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    [TestClass]
    public class BuffLifetimeTests
    {
        private const int MostHp = 221;

        [TestMethod]
        public async Task ACardItsBearerCarriesIsShownWithTheTimeItHasLeft()
        {
            var player = await Harness.AddPlayerAsync("Alice", WorldData.Meadow, 40, 76);
            await Harness.GiveBuffAsync(player, WorldData.VigourCard, 600);
            await using var alice = Harness.Client(player);

            await alice.EnterWorldAsync(player.Slot);

            var shown = await alice.ExpectAsync<VbPacket>(p => p.CardId == WorldData.VigourCard, "the card on entering");
            Assert.IsTrue(shown.IsActivated, "it is on");
            Assert.IsTrue(shown.RemainingTime is > 5900 and <= 6000, $"about ten minutes left, not {shown.RemainingTime} tenths");
        }

        [TestMethod]
        public async Task ACardThatRunsOutIsTakenOffAndItsBearerIsTold()
        {
            var player = await Harness.AddPlayerAsync("Alice", WorldData.Meadow, 41, 76);
            await Harness.GiveBuffAsync(player, WorldData.FleetingCard, 2);
            await using var alice = Harness.Client(player);
            await alice.EnterWorldAsync(player.Slot);

            PacketAssert.AreEqual(new VbPacket { CardId = WorldData.FleetingCard, IsActivated = false, RemainingTime = 0 },
                await alice.ExpectSinceAsync<VbPacket>(0, p => p.CardId == WorldData.FleetingCard && !p.IsActivated, "the card taken off",
                    TimeSpan.FromSeconds(10)));
            PacketAssert.AreEqual(new SayiPacket
            {
                VisualType = VisualType.Player,
                VisualId = alice.CharacterId,
                Type = SayColorType.Red,
                Message = Game18NConstString.EffectTimedOut,
            }, alice.Received.OfType<SayiPacket>().Single(p => p.Message == Game18NConstString.EffectTimedOut));
        }

        [TestMethod]
        public async Task ACardOutlastsALogoutAndComesBackWithTheTimeItHadLeft()
        {
            var player = await Harness.AddPlayerAsync("Alice", WorldData.Meadow, 42, 76);
            await Harness.GiveBuffAsync(player, WorldData.VigourCard, 600);
            await using (var alice = Harness.Client(player))
            {
                await alice.EnterWorldAsync(player.Slot);
                await alice.ExpectAsync<VbPacket>(p => p.CardId == WorldData.VigourCard, "the card on entering");
            }

            await using var back = await Harness.ComeBackAsync(player);

            var shown = await back.ExpectAsync<VbPacket>(p => p.CardId == WorldData.VigourCard, "the card on coming back");
            Assert.IsTrue(shown.IsActivated, "it is still on");
            Assert.IsTrue(shown.RemainingTime is > 5000 and < 6000, $"less than it had, not {shown.RemainingTime} tenths");
            await using var context = Harness.Database.CreateContext();
            Assert.AreEqual(1, await context.Set<StaticBuff>().CountAsync(b => b.CharacterId == player.CharacterId && b.CardId == WorldData.VigourCard),
                "it is stored once");
        }

        [TestMethod]
        public async Task ACardThatRaisesTheMostHpRaisesTheBar()
        {
            var player = await Harness.AddPlayerAsync("Alice", WorldData.Meadow, 43, 76);
            await Harness.GiveBuffAsync(player, WorldData.VigourCard, 600);
            await using var alice = Harness.Client(player);

            await alice.EnterWorldAsync(player.Slot);

            var bars = await alice.ExpectAsync<StatPacket>(p => p.HpMaximum > MostHp, "the bar raised by the card");
            Assert.AreEqual(MostHp + WorldData.VigourHp, bars.HpMaximum);
        }

        [TestMethod]
        public async Task DyingTakesOffTheCardsASkillGave()
        {
            var player = await Harness.AddPlayerAsync("Alice", WorldData.Meadow, 80, 21, c => c.Hp = 1);
            await Harness.TeachAsync(player, WorldData.WingsSkill);
            await using var alice = Harness.Client(player);
            await alice.EnterWorldAsync(player.Slot);
            var cast = alice.Mark();
            await alice.SendAsync(new UseSkillPacket
            {
                CastId = WorldData.WingsSkillCastId, TargetVisualType = VisualType.Player, TargetId = alice.CharacterId
            });
            await alice.ExpectSinceAsync<BfPacket>(cast, p => p.VisualId == alice.CharacterId && p.Buff is { Duration: > 0 } buff
                && buff.BuffId == WorldData.WingsCard, "the wings");
            var provoked = alice.Mark();

            await Steps.HitUntilAsync(alice, alice, WorldData.Biter, hit => hit.Damage != 0);

            await alice.ExpectSinceAsync<SuPacket>(provoked, p => p.TargetVisualType == VisualType.Player && p.TargetId == alice.CharacterId
                && !p.TargetIsAlive, "her death", TimeSpan.FromSeconds(20));
            await alice.ExpectSinceAsync<BfPacket>(provoked, p => p.VisualId == alice.CharacterId && p.Buff is { Duration: 0 } buff
                && buff.BuffId == WorldData.WingsCard, "the wings taken off");
        }

        [TestMethod]
        public async Task ACardThatRunsOutLeavesTheCardItIsFollowedBy()
        {
            var player = await Harness.AddPlayerAsync("Alice", WorldData.Meadow, 44, 76);
            await Harness.GiveBuffAsync(player, WorldData.FadingCard, 2);
            await using var alice = Harness.Client(player);
            await alice.EnterWorldAsync(player.Slot);

            await alice.ExpectSinceAsync<VbPacket>(0, p => p.CardId == WorldData.FadingCard && !p.IsActivated, "the card running out",
                TimeSpan.FromSeconds(10));

            await alice.ExpectSinceAsync<BfPacket>(0, p => p.VisualType == VisualType.Player && p.VisualId == alice.CharacterId
                && p.Buff is { Duration: > 0 } buff && buff.BuffId == WorldData.AftermathCard, "the card that follows");
        }

        [TestMethod]
        public async Task ACardThatLengthensAttacksTellsItsBearersClientHowFarTheyReach()
        {
            var player = await Harness.AddPlayerAsync("Alice", WorldData.Meadow, 43, 76);
            await Harness.TeachAsync(player, WorldData.RangeSkill);
            await using var alice = await Harness.EnterAsync(player);
            var cast = alice.Mark();

            await alice.SendAsync(new UseSkillPacket
            {
                CastId = WorldData.RangeSkillCastId, TargetVisualType = VisualType.Player, TargetId = alice.CharacterId
            });

            PacketAssert.AreEqual(new BfdPacket { RangeBonus = WorldData.RangeCardCells, IsActive = true },
                await alice.ExpectSinceAsync<BfdPacket>(cast, p => p.IsActive, "the longer reach"));
            PacketAssert.AreEqual(new BfdPacket { RangeBonus = 0, IsActive = false },
                await alice.ExpectSinceAsync<BfdPacket>(cast, p => !p.IsActive, "the usual reach once the card runs out", TimeSpan.FromSeconds(10)));
        }

        [TestMethod]
        public async Task ACardIsAnnouncedToItsBearerAndItsCasterButNotToThoseAround()
        {
            var caster = await Harness.AddPlayerAsync("Alice", WorldData.Meadow, 41, 80);
            await Harness.TeachAsync(caster, WorldData.LongReachSkill);
            await using var bob = await Harness.EnterAsync("Bob", WorldData.Meadow, 42, 80);
            await using var carol = await Harness.EnterAsync("Carol", WorldData.Meadow, 43, 80);
            await using var alice = await Harness.EnterAsync(caster);
            var (cast, borne, watched) = (alice.Mark(), bob.Mark(), carol.Mark());

            await alice.SendAsync(new UseSkillPacket
            {
                CastId = WorldData.LongReachSkillCastId, TargetVisualType = VisualType.Player, TargetId = bob.CharacterId
            });

            await alice.ExpectSinceAsync(cast, CardOn(bob, on: true), "the card she gave");
            await bob.ExpectSinceAsync(borne, CardOn(bob, on: true), "the card he got");
            await bob.ExpectSinceAsync(borne, CardOn(bob, on: false), "his card taken down", TimeSpan.FromSeconds(10));
            Assert.IsTrue(await carol.NoneSinceAsync<BfPacket>(watched, p => p.VisualId == bob.CharacterId, TimeSpan.FromMilliseconds(500)),
                "a bystander is told nothing");
            Assert.IsFalse(alice.Since<BfPacket>(cast).Any(CardOn(bob, on: false)), "the caster is not told of its end");
        }

        private static Func<BfPacket, bool> CardOn(TestClient bearer, bool on) => p => p.VisualType == VisualType.Player
            && p.VisualId == bearer.CharacterId && p.Buff is { } buff && buff.BuffId == WorldData.RangeCard && buff.Duration > 0 == on;
    }
}
