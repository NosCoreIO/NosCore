//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Packets.ClientPackets.Battle;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Shared.Enumerations;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    [TestClass]
    public class DefensiveCardTests
    {
        private const int MostHp = 221;
        private const int MostMp = 60;

        [TestMethod]
        public async Task AManaShieldTakesPartOfABlowFromTheMp()
        {
            var player = await Harness.AddPlayerAsync("Alice", WorldData.Meadow, 80, 21);
            await Harness.GiveBuffAsync(player, WorldData.ManaShieldCard, 600);
            await using var alice = Harness.Client(player);
            await alice.EnterWorldAsync(player.Slot);
            var provoked = alice.Mark();
            await Steps.HitUntilAsync(alice, alice, WorldData.Biter, hit => hit.Damage != 0);

            var blow = await alice.ExpectSinceAsync<SuPacket>(provoked, p => p.VisualType == VisualType.Monster && p.VisualId == WorldData.Biter
                && p.TargetId == alice.CharacterId && p.Damage != 0, "the biter hitting back", TimeSpan.FromSeconds(20));

            var shielded = await alice.ExpectSinceAsync<StatPacket>(provoked, p => p.Mp < MostMp, "the MP the shield spent");
            Assert.AreEqual(Math.Max(0, MostMp - (int)blow.Damage * WorldData.ManaShieldPercent / 100), shielded.Mp);
            var after = await alice.ExpectSinceAsync<StatPacket>(provoked, p => p.Hp < MostHp, "the HP the blow took");
            Assert.AreEqual(MostHp - ((int)blow.Damage - (MostMp - shielded.Mp)), after.Hp, $"the rest of a blow of {blow.Damage}");
        }

        [TestMethod]
        public async Task AWardKeepsBadCardsUpToItsLevelOff()
        {
            var player = await Harness.AddPlayerAsync("Alice", WorldData.Meadow, 41, 77);
            await Harness.TeachAsync(player, WorldData.WoundSkill);
            await Harness.GiveBuffAsync(player, WorldData.WardCard, 600);
            await using var alice = Harness.Client(player);
            await alice.EnterWorldAsync(player.Slot);
            var wounded = alice.Mark();

            await alice.SendAsync(new UseSkillPacket
            {
                CastId = WorldData.WoundSkillCastId, TargetVisualType = VisualType.Player, TargetId = alice.CharacterId
            });

            Assert.IsTrue(await alice.NoneSinceAsync<BfPacket>(wounded, p => p.VisualId == alice.CharacterId && p.Buff is { } buff
                && (buff.BuffId == WorldData.LightBleeding || buff.BuffId == WorldData.HeavyBleeding), TimeSpan.FromSeconds(2)),
                "neither bleeding takes");
        }
    }
}
